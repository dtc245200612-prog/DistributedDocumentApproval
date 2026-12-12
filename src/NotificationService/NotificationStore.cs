using Microsoft.Data.Sqlite;
using Shared;
public record Notification(string EventId,string Recipient,string DocumentId,string Message,string Status,string OccurredAt);
public sealed class NotificationStore(IConfiguration config)
{
    private SqliteConnection Open()
    {
        var path=Path.GetFullPath(config["Database:Path"]??"data/notifications.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var c=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=path }.ToString()); c.Open();
        return c;
    }
    public void Initialize()
    {
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="CREATE TABLE IF NOT EXISTS Notifications(EventId TEXT NOT NULL,Recipient TEXT NOT NULL,DocumentId TEXT NOT NULL,Message TEXT NOT NULL,Status TEXT NOT NULL,OccurredAt TEXT NOT NULL,PRIMARY KEY(EventId,Recipient))";
        cmd.ExecuteNonQuery();
    }
    public void Save(DocumentEvent evt)
    {
        using var c=Open(); using var t=c.BeginTransaction();
        foreach(var recipient in new[]{evt.Creator,evt.Approver}.Distinct())
        {
            using var cmd=c.CreateCommand(); cmd.Transaction=t;
            cmd.CommandText="INSERT OR IGNORE INTO Notifications VALUES ($event,$user,$doc,$msg,$status,$time)";
            cmd.Parameters.AddWithValue("$event",evt.EventId); cmd.Parameters.AddWithValue("$user",recipient);
            cmd.Parameters.AddWithValue("$doc",evt.DocumentId); cmd.Parameters.AddWithValue("$msg",$"{evt.Actor}: {evt.Title} → {evt.Status}. {evt.Note}");
            cmd.Parameters.AddWithValue("$status",evt.Status); cmd.Parameters.AddWithValue("$time",evt.OccurredAt); cmd.ExecuteNonQuery();
        }
        t.Commit();
    }
    public List<Notification> List(string? user)
    {
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT * FROM Notifications WHERE ($user IS NULL OR Recipient=$user) ORDER BY OccurredAt DESC LIMIT 200";
        cmd.Parameters.AddWithValue("$user",(object?)user??DBNull.Value);
        using var r=cmd.ExecuteReader(); var items=new List<Notification>();
        while(r.Read()) items.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5)));
        return items;
    }
}
