using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using VentasGranja.Core;

namespace VentasGranja.Desktop.Persistence;

public sealed class LocalDatabase
{
    private readonly string _connectionString;

    public LocalDatabase()
    {
        var appFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VentasGranja");
        Directory.CreateDirectory(appFolder);

        var databasePath = Path.Combine(appFolder, "ventas.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS guides (
                id TEXT PRIMARY KEY,
                guide_number TEXT NULL UNIQUE,
                status TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS app_settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """;
        command.ExecuteNonQuery();
    }

    public bool LoadDarkMode()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM app_settings WHERE key = 'dark_mode' LIMIT 1;";
        return string.Equals(command.ExecuteScalar() as string, "true", StringComparison.OrdinalIgnoreCase);
    }

    public void SaveDarkMode(bool enabled)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_settings (key, value) VALUES ('dark_mode', $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$value", enabled ? "true" : "false");
        command.ExecuteNonQuery();
    }

    public GuideDraft? LoadLatestDraft()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT payload_json
            FROM guides
            WHERE status = 'draft'
            ORDER BY updated_utc DESC
            LIMIT 1;
            """;

        var json = command.ExecuteScalar() as string;
        return json is null ? null : JsonSerializer.Deserialize<GuideDraft>(json);
    }

    public IReadOnlyList<GuideDraft> LoadConfirmedGuides()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload_json FROM guides WHERE status = 'confirmed';";

        using var reader = command.ExecuteReader();
        var guides = new List<GuideDraft>();
        while (reader.Read())
        {
            if (JsonSerializer.Deserialize<GuideDraft>(reader.GetString(0)) is { } guide)
                guides.Add(guide);
        }

        return guides;
    }

    public GuideDraft? LoadConfirmedGuide(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT payload_json FROM guides WHERE id = $id AND status = 'confirmed' LIMIT 1;";
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteScalar() is string json ? JsonSerializer.Deserialize<GuideDraft>(json) : null;
    }

    public bool DeleteConfirmedGuide(Guid id)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM guides WHERE id = $id AND status = 'confirmed';";
        command.Parameters.AddWithValue("$id", id.ToString());
        return command.ExecuteNonQuery() == 1;
    }

    public void SaveDraft(GuideDraft guide)
    {
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO guides (id, guide_number, status, payload_json, updated_utc)
            VALUES ($id, $number, $status, $payload, $updated)
            ON CONFLICT(id) DO UPDATE SET
                guide_number = excluded.guide_number,
                status = excluded.status,
                payload_json = excluded.payload_json,
                updated_utc = excluded.updated_utc;
            """;
        command.Parameters.AddWithValue("$id", guide.Id.ToString());
        command.Parameters.AddWithValue("$number", string.IsNullOrWhiteSpace(guide.GuideNumber)
            ? DBNull.Value
            : guide.GuideNumber.Trim());
        command.Parameters.AddWithValue("$status", guide.IsConfirmed ? "confirmed" : "draft");
        command.Parameters.AddWithValue("$payload", JsonSerializer.Serialize(guide));
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
