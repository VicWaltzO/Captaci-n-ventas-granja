using System.IO;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using VentasGranja.Core;

namespace VentasGranja.Desktop.Persistence;

public sealed class LocalDatabase
{
    private readonly string _connectionString;
    private readonly string _databasePath;

    public LocalDatabase()
    {
        var appFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VentasGranja");
        Directory.CreateDirectory(appFolder);

        _databasePath = Path.Combine(appFolder, "ventas.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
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

    public BackupImportResult ImportConfirmedGuides(string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath))
            throw new ArgumentException("Selecciona un archivo de respaldo.", nameof(sourcePath));

        var fullSourcePath = Path.GetFullPath(sourcePath);
        if (string.Equals(fullSourcePath, Path.GetFullPath(_databasePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Selecciona un respaldo distinto de la base de datos que usa esta app.");

        var sourceConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullSourcePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        var importedGuides = new List<ImportedGuide>();
        using (var sourceConnection = new SqliteConnection(sourceConnectionString))
        {
            sourceConnection.Open();
            ValidateGuidesTable(sourceConnection);

            using var sourceCommand = sourceConnection.CreateCommand();
            sourceCommand.CommandText = """
                SELECT id, guide_number, status, payload_json, updated_utc
                FROM guides
                WHERE status = 'confirmed';
                """;

            using var reader = sourceCommand.ExecuteReader();
            while (reader.Read())
            {
                var idText = reader.GetString(0);
                if (!Guid.TryParse(idText, out var id))
                    throw new InvalidDataException("El respaldo contiene una guía con un identificador inválido.");

                var guideNumber = reader.IsDBNull(1) ? null : reader.GetString(1);
                var status = reader.GetString(2);
                var payload = reader.GetString(3);
                var updatedUtc = reader.GetString(4);
                var guide = JsonSerializer.Deserialize<GuideDraft>(payload);

                if (status != "confirmed" || guide is null || !guide.IsConfirmed || guide.Id != id)
                    throw new InvalidDataException("El respaldo contiene una guía confirmada con datos inconsistentes.");

                importedGuides.Add(new ImportedGuide(idText, guideNumber, status, payload, updatedUtc));
            }
        }

        var importedCount = 0;
        var skippedDuplicateCount = 0;
        using var connection = OpenConnection();
        using var transaction = connection.BeginTransaction();
        foreach (var guide in importedGuides)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT OR IGNORE INTO guides (id, guide_number, status, payload_json, updated_utc)
                VALUES ($id, $number, $status, $payload, $updated);
                """;
            command.Parameters.AddWithValue("$id", guide.Id);
            command.Parameters.AddWithValue("$number", guide.GuideNumber is null ? DBNull.Value : guide.GuideNumber);
            command.Parameters.AddWithValue("$status", guide.Status);
            command.Parameters.AddWithValue("$payload", guide.Payload);
            command.Parameters.AddWithValue("$updated", guide.UpdatedUtc);

            if (command.ExecuteNonQuery() == 1) importedCount++;
            else skippedDuplicateCount++;
        }

        transaction.Commit();
        return new BackupImportResult(importedCount, skippedDuplicateCount);
    }

    public void ExportBackup(string destinationPath)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("Selecciona dónde guardar el respaldo.", nameof(destinationPath));

        var fullDestinationPath = Path.GetFullPath(destinationPath);
        if (string.Equals(fullDestinationPath, Path.GetFullPath(_databasePath), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Elige otro archivo; ese es el que usa la app actualmente.");

        var destinationFolder = Path.GetDirectoryName(fullDestinationPath);
        if (string.IsNullOrWhiteSpace(destinationFolder))
            throw new InvalidDataException("No se pudo determinar la carpeta de destino.");
        Directory.CreateDirectory(destinationFolder);

        var destinationConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullDestinationPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

        using var sourceConnection = OpenConnection();
        using var destinationConnection = new SqliteConnection(destinationConnectionString);
        destinationConnection.Open();
        sourceConnection.BackupDatabase(destinationConnection);
    }

    private static void ValidateGuidesTable(SqliteConnection connection)
    {
        using var tableCommand = connection.CreateCommand();
        tableCommand.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'guides';";
        if (Convert.ToInt32(tableCommand.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) != 1)
            throw new InvalidDataException("El archivo no contiene una base de datos de Ventas Granja.");

        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var columnCommand = connection.CreateCommand();
        columnCommand.CommandText = "PRAGMA table_info(guides);";
        using var reader = columnCommand.ExecuteReader();
        while (reader.Read()) columns.Add(reader.GetString(1));

        var requiredColumns = new[] { "id", "guide_number", "status", "payload_json", "updated_utc" };
        if (requiredColumns.Any(column => !columns.Contains(column)))
            throw new InvalidDataException("El respaldo usa una estructura incompatible con esta versión de Ventas Granja.");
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

    private sealed record ImportedGuide(string Id, string? GuideNumber, string Status, string Payload, string UpdatedUtc);
}

public sealed record BackupImportResult(int ImportedCount, int SkippedDuplicateCount);
