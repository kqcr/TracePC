using System.Diagnostics;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using TracePC.Core;

namespace TracePC.Windows;
public sealed class Collector
{
    private readonly Dictionary<int,(DateTimeOffset Start,TimeSpan Cpu)> previous = new();
    private DateTimeOffset? last;
    private long? previousNetwork;
    private (ulong Idle,ulong Kernel,ulong User)? previousCpu;
    private long? installedMemory;
    public Snapshot Sample()
    {
        var time=DateTimeOffset.UtcNow;
        var errors=new List<string>();
        double? cpu=null, gpu=null,disk=null,diskRate=null,net=null,temp=null;
        long? vram=null;
        MemoryInfo? mem=null;
        double elapsed=last is null ? 0 : (time-last.Value).TotalSeconds;
        if(GetSystemTimes(out var i,out var k,out var u))
        {
            var cur=(Idle:i.Value,Kernel:k.Value,User:u.Value);
            if(previousCpu is {} old && cur.Kernel>=old.Kernel && cur.User>=old.User && cur.Idle>=old.Idle)
            { double total=(cur.Kernel-old.Kernel)+(double)(cur.User-old.User); if(total>0) cpu=Math.Clamp(100*(1-(cur.Idle-old.Idle)/total),0,100); }
            previousCpu=cur;
        }
        else errors.Add("CPU times unavailable");
        try
        {
            var status=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};
            if(!GlobalMemoryStatusEx(ref status)) throw new InvalidOperationException();
            Dictionary<string,object?>? perf=null;
            try { perf=Wmi.Query("SELECT * FROM Win32_PerfFormattedData_PerfOS_Memory").FirstOrDefault(); } catch { errors.Add("Advanced memory counters unavailable"); }
            if(installedMemory==null && GetPhysicallyInstalledSystemMemory(out ulong kb) && kb<=long.MaxValue/1024UL) installedMemory=(long)kb*1024;
            long? Sum(params string[] fields) { var values=fields.Select(f=>Wmi.Long(perf,f)).ToArray(); return values.All(x=>x!=null)?values.Sum():null; }
            mem=new((long)status.TotalPhys,(long)status.AvailPhys,Wmi.Long(perf,"CommittedBytes"),Wmi.Long(perf,"CommitLimit"),Wmi.Long(perf,"CacheBytes"),Sum("StandbyCacheCoreBytes","StandbyCacheNormalPriorityBytes","StandbyCacheReserveBytes"),Wmi.Long(perf,"CompressedPageSize"),installedMemory is long n?Math.Max(0,n-(long)status.TotalPhys):null);
        } catch { errors.Add("Physical memory details unavailable"); }
        try
        {
            var engines=Wmi.Query("SELECT Name,UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine");
            var vals=engines.Select(x=>Wmi.Double(x,"UtilizationPercentage")).OfType<double>().ToArray();
            if(vals.Length>0) gpu=Math.Clamp(vals.Max(),0,100); else errors.Add("GPU engine counters unavailable");
            var adapters=Wmi.Query("SELECT DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory");
            var usages=adapters.Select(x=>Wmi.Long(x,"DedicatedUsage")).OfType<long>().ToArray();
            if(usages.Length>0) vram=usages.Sum(); else errors.Add("Dedicated GPU memory unavailable");
        } catch { errors.Add("GPU counters unavailable"); }
        try
        {
            var d=Wmi.Query("SELECT Name,PercentIdleTime,DiskBytesPersec FROM Win32_PerfFormattedData_PerfDisk_PhysicalDisk").Where(x=>Wmi.Str(x,"Name")!="_Total").ToArray();
            var idle=d.Select(x=>Wmi.Double(x,"PercentIdleTime")).OfType<double>().ToArray();
            var rates=d.Select(x=>Wmi.Double(x,"DiskBytesPersec")).OfType<double>().ToArray();
            if(idle.Length>0) disk=Math.Clamp(100-idle.Min(),0,100);
            if(rates.Length>0) diskRate=rates.Sum();
        } catch { errors.Add("Disk counters unavailable"); }
        try
        {
            long now=0; int count=0;
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up && x.NetworkInterfaceType!=NetworkInterfaceType.Loopback && x.NetworkInterfaceType!=NetworkInterfaceType.Tunnel))
            { try { var stats=nic.GetIPStatistics(); now+=stats.BytesReceived+stats.BytesSent; count++; } catch { } }
            if(count>0 && previousNetwork is long before && elapsed>0 && now>=before) net=(now-before)/elapsed;
            previousNetwork=count>0?now:null;
        } catch { errors.Add("Network interface counters unavailable"); }
        try
        {
            var temps=Wmi.Query("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature",@"root\wmi").Select(x=>Wmi.Double(x,"CurrentTemperature")).OfType<double>().Select(x=>x/10-273.15).Where(x=>x>=0 && x<=150).ToArray();
            if(temps.Length>0) temp=temps.Max(); else errors.Add("ACPI thermal zones unavailable");
        } catch { errors.Add("ACPI thermal zones unavailable"); }
        var processes=new List<ProcessInfo>(); var next=new Dictionary<int,(DateTimeOffset,TimeSpan)>();
        foreach(var p in Process.GetProcesses())
        using(p)
        {
            try
            {
                int pid=p.Id; string name=p.ProcessName; long ws=p.WorkingSet64, priv=p.PrivateMemorySize64; DateTimeOffset? start=null; double? pcpu=null; string? path=null,desc=null;
                try { start=p.StartTime; var ct=p.TotalProcessorTime; if(previous.TryGetValue(pid,out var old) && old.Start==start && elapsed>0) pcpu=Math.Clamp((ct-old.Cpu).TotalSeconds/elapsed/Environment.ProcessorCount*100,0,100); next[pid]=(start.Value,ct); } catch {}
                try { var module=p.MainModule; path=module?.FileName; desc=module?.FileVersionInfo.FileDescription; } catch {}
                processes.Add(new(pid,name,pcpu,ws,priv,path,desc,start));
            } catch {}
        }
        previous.Clear(); foreach(var entry in next) previous[entry.Key]=entry.Value; last=time;
        if(disk==null) errors.Add("Disk busy time unavailable"); if(net==null) errors.Add("Network rate warming up or unavailable");
        return new(time,cpu,mem,gpu,vram,disk,diskRate,net,temp,processes,errors.Distinct().ToArray());
    }
    [StructLayout(LayoutKind.Sequential)] private struct FileTime { public uint Low,High; public ulong Value => ((ulong)High<<32)|Low; }
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus { public uint Length,Load; public ulong TotalPhys,AvailPhys,TotalPage,AvailPage,TotalVirtual,AvailVirtual,AvailExtendedVirtual; }
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetPhysicallyInstalledSystemMemory(out ulong kb);
}
internal static class Wmi
{
    public static List<Dictionary<string,object?>> Query(string query,string scope=@"root\cimv2")
    {
        using var searcher=new ManagementObjectSearcher(new ManagementScope(scope),new ObjectQuery(query),new System.Management.EnumerationOptions{Timeout=TimeSpan.FromSeconds(4),ReturnImmediately=true});
        using var results=searcher.Get(); var rows=new List<Dictionary<string,object?>>();
        foreach(ManagementObject row in results) using(row) { var d=new Dictionary<string,object?>(StringComparer.OrdinalIgnoreCase); foreach(PropertyData p in row.Properties) d[p.Name]=p.Value; rows.Add(d); }
        return rows;
    }
    public static string? Str(Dictionary<string,object?>? r,string k)=>r!=null && r.TryGetValue(k,out var x)?Convert.ToString(x):null;
    public static long? Long(Dictionary<string,object?>? r,string k)=>long.TryParse(Str(r,k),out long n)?n:null;
    public static double? Double(Dictionary<string,object?>? r,string k)=>double.TryParse(Str(r,k),out double n)?n:null;
}
