using Microsoft.Data.Sqlite;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

sealed record RockolaSettings(
    string CompanyName,
    string VenueName,
    int NormalAudioCreditCost,
    int NormalVideoCreditCost,
    int VipAudioCreditCost,
    int VipVideoCreditCost,
    int Credits,
    string MusicFolderPath);

sealed class RockolaDatabase
{
    readonly string _connectionString;
    public string DatabasePath { get; }

    public RockolaDatabase()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeon");
        Directory.CreateDirectory(folder);
        DatabasePath = Path.Combine(folder, "rockolaneon.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        Initialize();
    }

    SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    void Initialize()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS Settings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS Albums (
                Id INTEGER PRIMARY KEY,
                Title TEXT NOT NULL,
                Artist TEXT NOT NULL,
                Year INTEGER NOT NULL DEFAULT 0,
                IsDemo INTEGER NOT NULL DEFAULT 0
            );

            CREATE TABLE IF NOT EXISTS Tracks (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                AlbumId INTEGER NOT NULL REFERENCES Albums(Id) ON DELETE CASCADE,
                Title TEXT NOT NULL,
                Artist TEXT NOT NULL,
                AlbumTitle TEXT NOT NULL,
                TrackNumber INTEGER NOT NULL DEFAULT 0,
                DurationMs INTEGER NOT NULL DEFAULT 0,
                FilePath TEXT,
                IsVideo INTEGER NOT NULL DEFAULT 0
            );
            """;
        command.ExecuteNonQuery();

        SetDefault(connection, "CompanyName", "ROCKONOLAS UMAÑA");
        SetDefault(connection, "VenueName", "BAR: EL MARTIRIO");
        SetDefault(connection, "NormalAudioCreditCost", "1");
        SetDefault(connection, "NormalVideoCreditCost", "2");
        SetDefault(connection, "VipAudioCreditCost", "2");
        SetDefault(connection, "VipVideoCreditCost", "3");
        SetDefault(connection, "Credits", "0");
        SetDefault(connection, "MusicFolderPath", "");
    }

    static void SetDefault(SqliteConnection connection, string key, string value)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT OR IGNORE INTO Settings(Key, Value) VALUES ($key, $value);";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    string ReadSetting(SqliteConnection connection, string key, string fallback)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM Settings WHERE Key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string ?? fallback;
    }

    void WriteSetting(SqliteConnection connection, string key, string value, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO Settings(Key, Value) VALUES ($key, $value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    public RockolaSettings LoadSettings()
    {
        using var connection = Open();
        return new RockolaSettings(
            ReadSetting(connection, "CompanyName", "ROCKONOLAS UMAÑA"),
            ReadSetting(connection, "VenueName", "BAR: EL MARTIRIO"),
            ReadInt(connection, "NormalAudioCreditCost", 1),
            ReadInt(connection, "NormalVideoCreditCost", 2),
            ReadInt(connection, "VipAudioCreditCost", 2),
            ReadInt(connection, "VipVideoCreditCost", 3),
            ReadInt(connection, "Credits", 0),
            ReadSetting(connection, "MusicFolderPath", ""));
    }

    int ReadInt(SqliteConnection connection, string key, int fallback)
    {
        var raw = ReadSetting(connection, key, fallback.ToString());
        return int.TryParse(raw, out var value) ? Math.Max(0, value) : fallback;
    }

    public void SaveSettings(RockolaSettings settings)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        WriteSetting(connection, "CompanyName", settings.CompanyName.Trim(), transaction);
        WriteSetting(connection, "VenueName", settings.VenueName.Trim(), transaction);
        WriteSetting(connection, "NormalAudioCreditCost", Math.Max(1, settings.NormalAudioCreditCost).ToString(), transaction);
        WriteSetting(connection, "NormalVideoCreditCost", Math.Max(1, settings.NormalVideoCreditCost).ToString(), transaction);
        WriteSetting(connection, "VipAudioCreditCost", Math.Max(1, settings.VipAudioCreditCost).ToString(), transaction);
        WriteSetting(connection, "VipVideoCreditCost", Math.Max(1, settings.VipVideoCreditCost).ToString(), transaction);
        WriteSetting(connection, "Credits", Math.Max(0, settings.Credits).ToString(), transaction);
        WriteSetting(connection, "MusicFolderPath", settings.MusicFolderPath?.Trim() ?? "", transaction);
        transaction.Commit();
    }

    public void SaveCredits(int credits)
    {
        using var connection = Open();
        WriteSetting(connection, "Credits", Math.Max(0, credits).ToString());
    }

    public void SyncCatalog(IReadOnlyList<Album> albums)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();

        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM Tracks; DELETE FROM Albums;";
            clear.ExecuteNonQuery();
        }

        foreach (var album in albums)
        {
            using (var insertAlbum = connection.CreateCommand())
            {
                insertAlbum.Transaction = transaction;
                insertAlbum.CommandText = """
                    INSERT INTO Albums(Id, Title, Artist, Year, IsDemo)
                    VALUES ($id, $title, $artist, $year, $demo);
                    """;
                insertAlbum.Parameters.AddWithValue("$id", album.Id);
                insertAlbum.Parameters.AddWithValue("$title", album.Title);
                insertAlbum.Parameters.AddWithValue("$artist", album.Artist);
                insertAlbum.Parameters.AddWithValue("$year", album.Year);
                insertAlbum.Parameters.AddWithValue("$demo", album.IsDemo ? 1 : 0);
                insertAlbum.ExecuteNonQuery();
            }

            foreach (var track in album.Tracks)
            {
                using var insertTrack = connection.CreateCommand();
                insertTrack.Transaction = transaction;
                insertTrack.CommandText = """
                    INSERT INTO Tracks(AlbumId, Title, Artist, AlbumTitle, TrackNumber, DurationMs, FilePath, IsVideo)
                    VALUES ($albumId, $title, $artist, $albumTitle, $number, $duration, $path, $video);
                    """;
                insertTrack.Parameters.AddWithValue("$albumId", album.Id);
                insertTrack.Parameters.AddWithValue("$title", track.Title);
                insertTrack.Parameters.AddWithValue("$artist", track.Artist);
                insertTrack.Parameters.AddWithValue("$albumTitle", track.AlbumTitle);
                insertTrack.Parameters.AddWithValue("$number", track.Number);
                insertTrack.Parameters.AddWithValue("$duration", (long)track.Duration.TotalMilliseconds);
                insertTrack.Parameters.AddWithValue("$path", (object?)track.FilePath ?? DBNull.Value);
                insertTrack.Parameters.AddWithValue("$video", track.IsVideo ? 1 : 0);
                insertTrack.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }
}
