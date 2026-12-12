using Microsoft.Data.Sqlite;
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
    public List<Document> List()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Documents ORDER BY CreatedAt DESC";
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
        transaction.Commit();
        return (200, null, doc with { Status=next, UpdatedAt=now });
    }
}
