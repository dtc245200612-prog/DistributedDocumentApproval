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
}
