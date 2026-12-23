namespace TracePC.Core;

public record MemoryInfo(long Total, long Available, long? Commit, long? CommitLimit, long? Cache, long? Standby, long? Compressed, long? HardwareReserved)
{
    public long Used => Math.Max(0, Total - Available);
    public double? Percent => Total > 0 ? 100d * Used / Total : null;
}
public record ProcessInfo(int Pid, string Name, double? Cpu, long WorkingSet, long PrivateBytes, string? Path, string? Description, DateTimeOffset? Started);
public record Snapshot(DateTimeOffset Time, double? Cpu, MemoryInfo? Memory, double? Gpu, long? Vram, double? DiskBusy, double? DiskBytesPerSecond, double? NetworkBytesPerSecond, double? ThermalCelsius, IReadOnlyList<ProcessInfo> Processes, IReadOnlyList<string> Unavailable);
public record HistoryPoint(DateTimeOffset Time, double? Cpu, double? Ram, double? Gpu, double? Disk, double? Network, double? Thermal);
public record Finding(string Severity, string Title, string Evidence, string Recommendation, string Confidence);
public record DetailRow(string Name, string Detail, string Status);
public record Connection(int Pid, string Protocol, string Local, string Remote, string State);
public record SignatureInfo(string Status, string? Publisher);
public static class Format
{
    public static string Bytes(long bytes) => Bytes((double)bytes);
    public static string Bytes(long? bytes) => bytes is null ? "Unavailable" : Bytes((double)bytes.Value);
    public static string Bytes(double bytes) { string[] units = ["B","KB","MB","GB","TB"]; int i=0; while (Math.Abs(bytes)>=1024 && i<units.Length-1) { bytes/=1024; i++; } return $"{bytes:0.0} {units[i]}"; }
    public static string Percent(double? value) => value is null ? "—" : $"{value:0.0}%";
    public static string Rate(double? value) => value is null ? "—" : Bytes(value.Value)+"/s";
}
