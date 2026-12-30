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

