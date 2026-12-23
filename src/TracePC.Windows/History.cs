using Microsoft.Data.Sqlite;
using TracePC.Core;
namespace TracePC.Windows;
public sealed class History
{
    public static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TracePC");
    private readonly string connection;
    public History(string? directory=null)
    {
        directory??=DataDirectory;
        Directory.CreateDirectory(directory);
        connection=new SqliteConnectionStringBuilder{DataSource=Path.Combine(directory,"history.db"),Pooling=false}.ToString();
        using var db=Open(); using var cmd=db.CreateCommand();
        cmd.CommandText="PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS samples (ts INTEGER PRIMARY KEY,cpu REAL,ram REAL,gpu REAL,disk REAL,network REAL,thermal REAL);"; cmd.ExecuteNonQuery();
    }
    private SqliteConnection Open(){var db=new SqliteConnection(connection);db.Open();return db;}
    public void Save(Snapshot s)
    {
        using var db=Open(); using var cmd=db.CreateCommand();
        cmd.CommandText="INSERT OR REPLACE INTO samples VALUES ($ts,$cpu,$ram,$gpu,$disk,$net,$thermal); DELETE FROM samples WHERE ts < $cut;";
        cmd.Parameters.AddWithValue("$ts",s.Time.ToUnixTimeSeconds()); cmd.Parameters.AddWithValue("$cut",DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds());
        void Add(string k,double? v)=>cmd.Parameters.AddWithValue(k,(object?)v??DBNull.Value);
        Add("$cpu",s.Cpu);Add("$ram",s.Memory?.Percent);Add("$gpu",s.Gpu);Add("$disk",s.DiskBusy);Add("$net",s.NetworkBytesPerSecond);Add("$thermal",s.ThermalCelsius);
        cmd.ExecuteNonQuery();
    }
    public List<HistoryPoint> Read(TimeSpan window)
    {
        using var db=Open(); using var cmd=db.CreateCommand(); cmd.CommandText="SELECT * FROM samples WHERE ts >= $cut ORDER BY ts";cmd.Parameters.AddWithValue("$cut",DateTimeOffset.UtcNow.Subtract(window).ToUnixTimeSeconds());
        using var r=cmd.ExecuteReader();var points=new List<HistoryPoint>();
        double? V(int n)=>r.IsDBNull(n)?null:r.GetDouble(n);
        while(r.Read())points.Add(new(DateTimeOffset.FromUnixTimeSeconds(r.GetInt64(0)),V(1),V(2),V(3),V(4),V(5),V(6)));
        return points;
    }
    public void Clear(){using var db=Open();using var cmd=db.CreateCommand();cmd.CommandText="DELETE FROM samples;";cmd.ExecuteNonQuery();}
}
