using TracePC.Core;
using TracePC.Windows;
int checks=0;
void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS: "+label);checks++;}
string tmp=Path.Combine(Path.GetTempPath(),"TracePC-test-"+Guid.NewGuid());
try
{
    var db=new History(tmp);
    var point=new Snapshot(DateTimeOffset.UtcNow,23,null,null,null,42,null,100,null,[],[]);
    db.Save(point);db.Save(point with {Cpu=31});db.Save(point with {Time=point.Time.AddDays(-8)});
    var items=db.Read(TimeSpan.FromDays(10));
    Check(items.Count==1,"Retention and timestamp replacement");
    Check(items[0].Cpu==31 && items[0].Ram==null && items[0].Disk==42,"Stored metrics and null values");
    db.Clear();Check(db.Read(TimeSpan.FromHours(1)).Count==0,"Clear history");
}
finally{Directory.Delete(tmp,true);}
if(OperatingSystem.IsWindows())
{
    var collector=new Collector();var first=collector.Sample();await Task.Delay(1500);var second=collector.Sample();
    Check(second.Memory is {Total:>0},"Windows native physical memory");
    Check(second.Processes.Any(p=>p.Pid==Environment.ProcessId),"Live process enumeration");
    Check(second.Cpu is >=0 and <=100,"Native CPU delta");
    var endpoints=Connections.Capture();Console.WriteLine($"Connection table returned {endpoints.Count} entries (zero is valid).");
    var signature=Inventory.Signature(Environment.ProcessPath);Console.WriteLine("Trust probe: "+signature.Status);
}
else Console.WriteLine("Windows collector and trust smoke tests skipped: not Windows.");
Console.WriteLine($"{checks} checks passed.");
