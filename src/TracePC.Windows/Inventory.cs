using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using TracePC.Core;
namespace TracePC.Windows;
public static class Inventory
{
    public static IReadOnlyList<DetailRow> Hardware()
    {
        var rows=new List<DetailRow>();
        void Add(string q,string kind,Func<Dictionary<string,object?>,string> format) { try { foreach(var d in Wmi.Query(q)) rows.Add(new(kind,format(d),"Reported by Windows")); } catch { rows.Add(new(kind,"Unavailable","Restricted or unsupported")); } }
        string V(Dictionary<string,object?> r,string k)=>Wmi.Str(r,k)??"Unknown";
        Add("SELECT Caption,Version,BuildNumber FROM Win32_OperatingSystem","OS",r=>$"{V(r,"Caption")} • build {V(r,"BuildNumber")}");
        Add("SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor","CPU",r=>$"{V(r,"Name")} • {V(r,"NumberOfCores")} cores / {V(r,"NumberOfLogicalProcessors")} threads");
        Add("SELECT Name,DriverVersion FROM Win32_VideoController","Graphics",r=>$"{V(r,"Name")} • driver {V(r,"DriverVersion")}");
        Add("SELECT Model,Size,MediaType FROM Win32_DiskDrive","Disk",r=>$"{V(r,"Model")} • {Format.Bytes(Wmi.Long(r,"Size"))} • {V(r,"MediaType")}");
        Add("SELECT Manufacturer,Capacity,Speed FROM Win32_PhysicalMemory","Memory module",r=>$"{V(r,"Manufacturer")} • {Format.Bytes(Wmi.Long(r,"Capacity"))} • {V(r,"Speed")} speed reported");
        Add("SELECT DeviceName,DriverVersion,DriverProviderName,IsSigned FROM Win32_PnPSignedDriver","Driver",r=>$"{V(r,"DeviceName")} — {V(r,"DriverVersion")} • {V(r,"DriverProviderName")} • signed: {V(r,"IsSigned")}");
        return rows;
    }
    public static IReadOnlyList<DetailRow> Startup()
    {
        var rows=new List<DetailRow>();
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        foreach(var sub in new[]{@"Software\Microsoft\Windows\CurrentVersion\Run",@"Software\Microsoft\Windows\CurrentVersion\RunOnce"})
        try { using var root=RegistryKey.OpenBaseKey(hive,view); using var k=root.OpenSubKey(sub); if(k==null) continue; foreach(var name in k.GetValueNames()) rows.Add(new(name,Convert.ToString(k.GetValue(name))??"", $"{hive} • {sub.Split('\\').Last()}")); } catch {}
        foreach(var folder in new[]{Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup})
        try { foreach(var f in Directory.EnumerateFiles(Environment.GetFolderPath(folder))) rows.Add(new(Path.GetFileName(f),f,"Startup folder")); } catch {}
        try { foreach(var r in Wmi.Query("SELECT Name,DisplayName,StartMode,State,PathName FROM Win32_Service")) rows.Add(new(Wmi.Str(r,"DisplayName")??Wmi.Str(r,"Name")??"Service",Wmi.Str(r,"PathName")??"", $"Service • {Wmi.Str(r,"StartMode")} • {Wmi.Str(r,"State")}")); } catch { rows.Add(new("Services","Unavailable","Restricted")); }
        try
        {
            var type=Type.GetTypeFromProgID("Schedule.Service")??throw new InvalidOperationException();
            dynamic service=Activator.CreateInstance(type)!; service.Connect();
            void Walk(dynamic folder,int depth)
            {
                if(depth>20) return;
                try { foreach(dynamic task in folder.GetTasks(1)) { try { var triggers=new List<string>(); foreach(dynamic trigger in task.Definition.Triggers) if((int)trigger.Type is 8 or 9) triggers.Add((int)trigger.Type==8?"Boot":"Logon"); if(triggers.Count>0) rows.Add(new((string)task.Name,(string)task.Path,"Task • "+string.Join("/",triggers)+((bool)task.Enabled?" • enabled":" • disabled"))); } catch {} } } catch {}
                try { foreach(dynamic child in folder.GetFolders(0)) Walk(child,depth+1); } catch {}
            }
            Walk(service.GetFolder("\\"),0);
        } catch { rows.Add(new("Scheduled tasks","Unavailable","Restricted")); }
        return rows.Distinct().ToArray();
    }
    public static int? ParentPid(int pid)
    {
        try { return Wmi.Long(Wmi.Query($"SELECT ParentProcessId FROM Win32_Process WHERE ProcessId={pid}").FirstOrDefault(),"ParentProcessId") is long n && n>=0 && n<=int.MaxValue?(int)n:null; } catch { return null; }
    }
    public static SignatureInfo Signature(string? path)
    {
        if(string.IsNullOrWhiteSpace(path) || path.StartsWith(@"\\") || !File.Exists(path)) return new("Unavailable",null);
        IntPtr filePath=Marshal.StringToCoTaskMemUni(path); IntPtr file=IntPtr.Zero;
        try
        {
            var fi=new TrustFile{Size=(uint)Marshal.SizeOf<TrustFile>(),Path=filePath}; file=Marshal.AllocHGlobal(Marshal.SizeOf<TrustFile>()); Marshal.StructureToPtr(fi,file,false);
            var data=new TrustData{Size=(uint)Marshal.SizeOf<TrustData>(),UiChoice=2,UnionChoice=1,File=file,Flags=0x1000}; // cache-only URL retrieval
            var policy=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            int result=WinVerifyTrust(new IntPtr(-1),ref policy,ref data);
            string? publisher=null;
            try { using var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path)); publisher=cert.GetNameInfo(X509NameType.SimpleName,false); } catch {}
            return new(result==0?"Embedded signature trusted (offline policy)":unchecked((uint)result)==0x800B0100?"No embedded signature / catalog not checked":$"Trust not established (0x{result:X8})",publisher);
        }
        catch { return new("Signature check unavailable",null); }
        finally { if(file!=IntPtr.Zero) Marshal.FreeHGlobal(file); Marshal.FreeCoTaskMem(filePath); }
    }
    [StructLayout(LayoutKind.Sequential)] struct TrustFile { public uint Size; public IntPtr Path,Handle,Subject; }
    [StructLayout(LayoutKind.Sequential)] struct TrustData { public uint Size; public IntPtr Policy, Sip; public uint UiChoice,RevocationChecks,UnionChoice; public IntPtr File; public uint StateAction; public IntPtr StateData,Url; public uint Flags,UiContext; public IntPtr SignatureSettings; }
    [DllImport("wintrust.dll",ExactSpelling=true)] static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
}
