using System.Net;
using System.Text;
using System.Text.Json;
namespace TracePC.Core;
public static class Reports
{
    // Deliberate allowlist: no process names, paths, PIDs, endpoints, machine/user names or raw errors.
    public static (string Json,string Html) Create(Snapshot s, IReadOnlyList<Finding> findings)
    {
        var summaries= findings.GroupBy(x=>x.Title).Select(g=>new {Title=g.Key,Severity=g.First().Severity,Count=g.Count(),Recommendation=g.First().Recommendation}).ToArray();
        var report = new { Version=1, TimestampUtc=s.Time.UtcDateTime, s.Cpu, s.Memory, s.Gpu, s.Vram, s.DiskBusy, s.DiskBytesPerSecond,s.NetworkBytesPerSecond,s.ThermalCelsius, ProcessCount=s.Processes.Count, Findings=summaries };
        var json=JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true});
        return (json,"<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>TracePC redacted report</title><style>body{font:16px system-ui;background:#10141c;color:#e8eff9;max-width:900px;margin:3rem auto;padding:1rem}pre{white-space:pre-wrap;background:#1b2331;padding:1rem;border-radius:8px}</style><h1>TracePC diagnostic report</h1><p>Allowlisted system metrics; process identities and network endpoints omitted.</p><pre>"+WebUtility.HtmlEncode(json)+"</pre></html>");
    }
}
