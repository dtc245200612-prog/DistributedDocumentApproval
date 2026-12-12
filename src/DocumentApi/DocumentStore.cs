using Microsoft.Data.Sqlite;
using Shared;
using System.Text.Json;
public sealed class DocumentStore(IConfiguration config)
{
    private readonly string path = config["Database:Path"] ?? "data/documents.db";
    public SqliteConnection Open()
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = full }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        command.ExecuteNonQuery();
        return connection;
    }
    public void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Documents (
              Id TEXT PRIMARY KEY, Title TEXT NOT NULL, Content TEXT NOT NULL,
              Creator TEXT NOT NULL, Approver TEXT NOT NULL,
              Status TEXT NOT NULL CHECK(Status IN ('Draft','Submitted','Approved','Rejected')),
              CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS History (
              Id TEXT PRIMARY KEY, DocumentId TEXT NOT NULL REFERENCES Documents(Id),
              Action TEXT NOT NULL, FromStatus TEXT, ToStatus TEXT NOT NULL,
              Actor TEXT NOT NULL, Note TEXT NOT NULL, OccurredAt TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS IX_History_Document ON History(DocumentId, OccurredAt);
            CREATE TABLE IF NOT EXISTS Outbox (Id TEXT PRIMARY KEY, Payload TEXT NOT NULL, Published INTEGER NOT NULL DEFAULT 0);
            """;
        command.ExecuteNonQuery();
    }
    public static string Now() => DateTime.UtcNow.ToString("O");
    private static Document Read(SqliteDataReader r) => new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7));
    public Document Create(CreateDocument input)
    {
        var now = Now();
        var d = new Document(Guid.NewGuid().ToString(), input.Title!.Trim(), input.Content ?? "", input.Creator!.Trim(), input.Approver!.Trim(), "Draft", now, now);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO Documents VALUES ($id,$title,$content,$creator,$approver,$status,$created,$updated)";
        command.Parameters.AddWithValue("$id",d.Id); command.Parameters.AddWithValue("$title",d.Title);
        command.Parameters.AddWithValue("$content",d.Content); command.Parameters.AddWithValue("$creator",d.Creator);
        command.Parameters.AddWithValue("$approver",d.Approver); command.Parameters.AddWithValue("$status",d.Status);
        command.Parameters.AddWithValue("$created",d.CreatedAt); command.Parameters.AddWithValue("$updated",d.UpdatedAt);
        command.ExecuteNonQuery();
        AddHistory(connection, transaction, d.Id, "create", null, "Draft", d.Creator, "", now);
        transaction.Commit();
        return d;
    }
    public Document? Get(string id)
    {
        using var connection = Open();
        return Get(connection, null, id);
    }
    private static Document? Get(SqliteConnection connection, SqliteTransaction? transaction, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT * FROM Documents WHERE Id=$id";
        command.Parameters.AddWithValue("$id",id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : null;
    }
    public List<Document> List(string? status, string? handler)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Documents WHERE ($status IS NULL OR Status=$status) AND ($handler IS NULL OR Approver=$handler) ORDER BY CreatedAt DESC";
        command.Parameters.AddWithValue("$status", (object?)status ?? DBNull.Value);
        command.Parameters.AddWithValue("$handler", (object?)handler ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var result = new List<Document>();
        while (reader.Read()) result.Add(Read(reader));
        return result;
    }
    public (int Code, string? Error, Document? Doc) Transition(string id, string action, ProcessDocument input)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        var doc = Get(connection, transaction, id);
        if (doc is null) return (404, "Không tìm thấy tài liệu.", null);
        var actor = input.Actor?.Trim();
        var expected = action == "submit" ? "Draft" : "Submitted";
        var authorized = action == "submit" ? doc.Creator : doc.Approver;
        var next = action switch { "submit" => "Submitted", "approve" => "Approved", "reject" => "Rejected", _ => throw new ArgumentException("Invalid action") };
        if (string.IsNullOrWhiteSpace(actor)) return (400, "Thiếu người xử lý.", null);
        if (actor != authorized) return (403, "Người xử lý không phù hợp.", null);
        if (doc.Status != expected) return (409, "Trạng thái không cho phép thao tác.", null);
        if (action == "reject" && string.IsNullOrWhiteSpace(input.Note)) return (400, "Cần nhập lý do từ chối.", null);
        var now = Now();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE Documents SET Status=$next,UpdatedAt=$now WHERE Id=$id AND Status=$expected";
        command.Parameters.AddWithValue("$next",next); command.Parameters.AddWithValue("$now",now);
        command.Parameters.AddWithValue("$id",id); command.Parameters.AddWithValue("$expected",expected);
        if (command.ExecuteNonQuery() != 1) return (409, "Tài liệu đã thay đổi.", null);
        AddHistory(connection, transaction, id, action, expected, next, actor, input.Note ?? "", now);
        var evt = new DocumentEvent(Guid.NewGuid().ToString(), id, doc.Title, doc.Creator, doc.Approver, next, actor, input.Note ?? "", now);
        using (var outbox = connection.CreateCommand())
        {
            outbox.Transaction=transaction;
            outbox.CommandText="INSERT INTO Outbox(Id,Payload) VALUES ($id,$payload)";
            outbox.Parameters.AddWithValue("$id",evt.EventId);
            outbox.Parameters.AddWithValue("$payload",JsonSerializer.Serialize(evt));
            outbox.ExecuteNonQuery();
        }
        transaction.Commit();
        return (200, null, doc with { Status=next, UpdatedAt=now });
    }
    private static void AddHistory(SqliteConnection c, SqliteTransaction t, string id, string action, string? from, string to, string actor, string note, string now)
    {
        using var cmd = c.CreateCommand(); cmd.Transaction=t;
        cmd.CommandText="INSERT INTO History VALUES ($key,$id,$action,$from,$to,$actor,$note,$now)";
        cmd.Parameters.AddWithValue("$key",Guid.NewGuid().ToString()); cmd.Parameters.AddWithValue("$id",id);
        cmd.Parameters.AddWithValue("$action",action); cmd.Parameters.AddWithValue("$from",(object?)from ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$to",to); cmd.Parameters.AddWithValue("$actor",actor);
        cmd.Parameters.AddWithValue("$note",note); cmd.Parameters.AddWithValue("$now",now); cmd.ExecuteNonQuery();
    }
    public List<HistoryEntry> History(string id)
    {
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT * FROM History WHERE DocumentId=$id ORDER BY OccurredAt, rowid";
        cmd.Parameters.AddWithValue("$id",id); using var r=cmd.ExecuteReader();
        var items=new List<HistoryEntry>();
        while(r.Read()) items.Add(new(r.GetString(0),r.GetString(1),r.GetString(2),r.IsDBNull(3)?null:r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetString(7)));
        return items;
    }
    public List<(string Id,string Payload)> PendingEvents()
    {
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="SELECT Id,Payload FROM Outbox WHERE Published=0 ORDER BY rowid LIMIT 50";
        using var r=cmd.ExecuteReader(); var result=new List<(string,string)>();
        while(r.Read()) result.Add((r.GetString(0),r.GetString(1)));
        return result;
    }
    public void MarkPublished(string id)
    {
        using var c=Open(); using var cmd=c.CreateCommand();
        cmd.CommandText="UPDATE Outbox SET Published=1 WHERE Id=$id";
        cmd.Parameters.AddWithValue("$id",id); cmd.ExecuteNonQuery();
    }
}
