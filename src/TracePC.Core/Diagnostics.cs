namespace TracePC.Core;

public static class Diagnostics
{
    public static IReadOnlyList<Finding> Evaluate(Snapshot s, IReadOnlyList<Snapshot> recent)
    {
        var f = new List<Finding>();
        bool Sustained(Func<Snapshot,bool> condition) => recent.Count >= 4 &&
            recent[^1].Time - recent[0].Time >= TimeSpan.FromSeconds(15) && recent.All(condition);
        if (s.Memory is { } m && m.Total > 0 && m.Percent is >= 90)
            f.Add(new("Warning","Low available physical memory",$"{Format.Bytes(m.Available)} available out of {Format.Bytes(m.Total)} ({m.Percent:0}% in use).",
                "Inspect private bytes and working sets; close unused applications normally. Cached and standby memory may be reclaimable.","High"));
        if(s.Memory is {Commit:long c,CommitLimit:long l} && l>0 && c/(double)l>=.9)
            f.Add(new("Warning","Commit limit pressure",$"{Format.Bytes(c)} committed of {Format.Bytes(l)} limit.","Review high private-memory processes; avoid disabling the page file.","High"));
        if(Sustained(x=>x.Cpu is >= 90))
            f.Add(new("Warning","Sustained CPU utilization","CPU remained at or above 90% across the recent window.","Inspect CPU-heavy processes. High load may be normal during compiling or gaming.","High"));
        if(Sustained(x=>x.DiskBusy is >= 95))
            f.Add(new("Warning","Sustained disk activity","Disk active time remained above 95%.","Check file copies, updates and indexing; review disk health separately.","Medium"));
        if(Sustained(x=>x.Gpu is >= 95))
            f.Add(new("Info","GPU heavily utilized","The busiest observed GPU engine remained above 95%.","A GPU-limited workload may benefit from lower rendering settings; confirm using frame-time measurements.","Medium"));
        if(s.ThermalCelsius is >= 85)
            f.Add(new("Warning","High reported ACPI zone temperature",$"Firmware zone reports {s.ThermalCelsius:0} °C; this is NOT necessarily CPU or GPU temperature.","Verify with vendor sensor tools and check cooling. Temperature alone does not establish throttling.","Low"));
        if(recent.Count>=4 && recent[^1].Time-recent[0].Time>=TimeSpan.FromMinutes(2))
        {
            foreach(var p in s.Processes.Where(p=>p.Started!=null))
            {
                var series=recent.Select(x=>x.Processes.FirstOrDefault(y=>y.Pid==p.Pid && y.Started==p.Started)?.PrivateBytes).ToArray();
                if(series.Any(x=>x is null)) continue;
                var vals=series.Select(x=>x!.Value).ToArray();
                if(vals[^1]-vals[0]>=128L*1024*1024 && vals.Zip(vals.Skip(1),(a,b)=>b>=a).All(x=>x))
                    f.Add(new("Info","Potential sustained memory growth",$"{p.Name} (PID {p.Pid}) private bytes increased {Format.Bytes(vals[^1]-vals[0])} without falling.",
                        "Observe the process for longer, preferably during a stable workload. Growth is not proof of a leak.","Low"));
            }
        }
        foreach(var p in s.Processes.Where(x=>x.Path!=null && x.Cpu is >= 15 && IsTemporaryPath(x.Path)))
            f.Add(new("Info","Elevated activity from a temporary location",$"{p.Name} (PID {p.Pid}) is using {p.Cpu:0}% CPU and runs from a temporary folder.",
                "Inspect its signature and origin; if unexpected, use Windows Security. Installers often behave this way.","Low"));
        if(f.Count==0) f.Add(new("Info","No active threshold findings","Available measurements did not trigger a rule. Missing signals were not evaluated.","Continue monitoring; this is not a security scan or a guarantee of system health.","Limited"));
        return f;
    }
    private static bool IsTemporaryPath(string p) => p.Contains(@"\AppData\Local\Temp\",StringComparison.OrdinalIgnoreCase) || p.Contains(@"\Windows\Temp\",StringComparison.OrdinalIgnoreCase);
}
