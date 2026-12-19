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
    string MusicFolderPath,
    decimal PricePerCredit,
    decimal BarOwnerPercent,
    int IdleRandomMinutes,
    int IdleAlbumShuffleSeconds,
    bool LogPlaybackEvents,
    bool LogQueueEvents,
    bool LogCreditEvents,
    bool LogIdleEvents,
    bool LogErrorEvents);

sealed record ConsumptionReport(int Tracks, int Credits, decimal Equivalent);

sealed record FinanceReport(
    int TopUpCredits,
    decimal MoneyCollected,
    decimal BarShare,
    decimal RockolaShare,
    ConsumptionReport NormalAudio,
    ConsumptionReport NormalVideo,
    ConsumptionReport VipAudio,
    ConsumptionReport VipVideo,
    int ConsumedCredits,
    decimal ConsumedEquivalent,
    int RandomPlays,
    int BalanceAtStart,
    int BalanceAtEnd);

sealed class RockolaDatabase
{
    static string DatabaseFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RockolaNeon");

    public static string SharedDatabasePath => Path.Combine(DatabaseFolder, "rockolaneon.db");
    public string DatabasePath { get; }

    public RockolaDatabase()
    {
        Directory.CreateDirectory(DatabaseFolder);
        DatabasePath = SharedDatabasePath;
        Initialize();
    }

    internal static SqliteConnection OpenSharedConnection()
    {
        Directory.CreateDirectory(DatabaseFolder);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = SharedDatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString());
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    SqliteConnection Open() => OpenSharedConnection();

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

            CREATE TABLE IF NOT EXISTS LedgerEvents (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                OccurredAtUtc TEXT NOT NULL,
                EventType TEXT NOT NULL,
                Category TEXT NOT NULL,
                CreditsDelta INTEGER NOT NULL DEFAULT 0,
                MoneyAmount REAL NOT NULL DEFAULT 0,
                BarAmount REAL NOT NULL DEFAULT 0,
                RockolaAmount REAL NOT NULL DEFAULT 0,
                UnitPrice REAL NOT NULL DEFAULT 0,
                BarPercent REAL NOT NULL DEFAULT 0,
                Description TEXT NOT NULL DEFAULT ''
            );
            CREATE INDEX IF NOT EXISTS IX_LedgerEvents_OccurredAtUtc
                ON LedgerEvents(OccurredAtUtc);

            CREATE TABLE IF NOT EXISTS SoundProfiles (
                FilePath TEXT PRIMARY KEY COLLATE NOCASE,
                FileLength INTEGER NOT NULL,
                LastWriteUtcTicks INTEGER NOT NULL,
                DurationMs INTEGER NOT NULL,
                RmsDbfs REAL NOT NULL,
                PeakDbfs REAL NOT NULL,
                GainDb REAL NOT NULL,
                EqualizerJson TEXT NOT NULL,
                NormalizeEnabled INTEGER NOT NULL,
                EqualizerEnabled INTEGER NOT NULL,
                AnalyzedAtUtc TEXT NOT NULL,
                AlgorithmVersion INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_SoundProfiles_AnalyzedAtUtc
                ON SoundProfiles(AnalyzedAtUtc);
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
        SetDefault(connection, "PricePerCredit", "5.00");
        SetDefault(connection, "BarOwnerPercent", "50");
        SetDefault(connection, "IdleRandomMinutes", "5");
        SetDefault(connection, "IdleAlbumShuffleSeconds", "3");
        SetDefault(connection, "LogPlaybackEvents", "1");
        SetDefault(connection, "LogQueueEvents", "1");
        SetDefault(connection, "LogCreditEvents", "1");
        SetDefault(connection, "LogIdleEvents", "1");
        SetDefault(connection, "LogErrorEvents", "1");

        if (ReadSetting(connection, "LedgerInitialized", "0") != "1")
        {
            var openingCredits = ReadInt(connection, "Credits", 0);
            using var transaction = connection.BeginTransaction();
            InsertLedgerEvent(connection, transaction, "OpeningBalance", "Opening",
                openingCredits, 0m, 0m, 0m, 0m, 0m, "Saldo existente al activar el registro contable");
            WriteSetting(connection, "LedgerInitialized", "1", transaction);
            transaction.Commit();
        }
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
            ReadSetting(connection, "MusicFolderPath", ""),
            ReadDecimal(connection, "PricePerCredit", 5m),
            ReadDecimal(connection, "BarOwnerPercent", 50m),
            Math.Clamp(ReadInt(connection, "IdleRandomMinutes", 5), 1, 180),
            Math.Clamp(ReadInt(connection, "IdleAlbumShuffleSeconds", 3), 1, 60),
            ReadBool(connection, "LogPlaybackEvents", true),
            ReadBool(connection, "LogQueueEvents", true),
            ReadBool(connection, "LogCreditEvents", true),
            ReadBool(connection, "LogIdleEvents", true),
            ReadBool(connection, "LogErrorEvents", true));
    }

    int ReadInt(SqliteConnection connection, string key, int fallback)
    {
        var raw = ReadSetting(connection, key, fallback.ToString());
        return int.TryParse(raw, out var value) ? Math.Max(0, value) : fallback;
    }

    bool ReadBool(SqliteConnection connection, string key, bool fallback) =>
        ReadSetting(connection, key, fallback ? "1" : "0") == "1";

    decimal ReadDecimal(SqliteConnection connection, string key, decimal fallback)
    {
        var raw = ReadSetting(connection, key, fallback.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }

    public void SaveMusicFolderPath(string path)
    {
        using var connection = Open();
        WriteSetting(connection, "MusicFolderPath", Path.GetFullPath(path));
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
        WriteSetting(connection, "PricePerCredit", Math.Max(0.01m, settings.PricePerCredit).ToString(System.Globalization.CultureInfo.InvariantCulture), transaction);
        WriteSetting(connection, "BarOwnerPercent", Math.Clamp(settings.BarOwnerPercent, 0m, 100m).ToString(System.Globalization.CultureInfo.InvariantCulture), transaction);
        WriteSetting(connection, "IdleRandomMinutes", Math.Clamp(settings.IdleRandomMinutes, 1, 180).ToString(), transaction);
        WriteSetting(connection, "IdleAlbumShuffleSeconds", Math.Clamp(settings.IdleAlbumShuffleSeconds, 1, 60).ToString(), transaction);
        WriteSetting(connection, "LogPlaybackEvents", settings.LogPlaybackEvents ? "1" : "0", transaction);
        WriteSetting(connection, "LogQueueEvents", settings.LogQueueEvents ? "1" : "0", transaction);
        WriteSetting(connection, "LogCreditEvents", settings.LogCreditEvents ? "1" : "0", transaction);
        WriteSetting(connection, "LogIdleEvents", settings.LogIdleEvents ? "1" : "0", transaction);
        WriteSetting(connection, "LogErrorEvents", settings.LogErrorEvents ? "1" : "0", transaction);
        transaction.Commit();
    }

    public void RegisterCreditTopUp(int newBalance, decimal unitPrice, decimal barPercent)
    {
        var amount = decimal.Round(unitPrice, 2, MidpointRounding.AwayFromZero);
        var bar = decimal.Round(amount * barPercent / 100m, 2, MidpointRounding.AwayFromZero);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        WriteSetting(connection, "Credits", Math.Max(0, newBalance).ToString(), transaction);
        InsertLedgerEvent(connection, transaction, "CreditTopUp", "TopUp", 1,
            amount, bar, amount - bar, unitPrice, barPercent, "Crédito recibido por impulso +");
        transaction.Commit();
    }

    public void RegisterConsumption(int newBalance, string category, int credits,
        decimal unitPrice, decimal barPercent, string description) =>
        RegisterConsumptionAndSavePlayback(newBalance, category, credits, unitPrice,
            barPercent, description, LoadPlaybackSession() ?? "");

    // El débito y la instantánea que marca la pista como cobrada quedan en una sola
    // transacción: un apagón no puede provocar un segundo cobro al recuperar.
    public void RegisterConsumptionAndSavePlayback(int newBalance, string category, int credits,
        decimal unitPrice, decimal barPercent, string description, string playbackSession)
    {
        var amount = decimal.Round(unitPrice * credits, 2, MidpointRounding.AwayFromZero);
        var bar = decimal.Round(amount * barPercent / 100m, 2, MidpointRounding.AwayFromZero);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        WriteSetting(connection, "Credits", Math.Max(0, newBalance).ToString(), transaction);
        WriteSetting(connection, "PlaybackSession", playbackSession, transaction);
        InsertLedgerEvent(connection, transaction, "Consumption", category, -credits,
            amount, bar, amount - bar, unitPrice, barPercent, description);
        transaction.Commit();
    }

    public string? LoadPlaybackSession()
    {
        using var connection = Open();
        var value = ReadSetting(connection, "PlaybackSession", "");
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public void SavePlaybackSession(string session)
    {
        using var connection = Open();
        WriteSetting(connection, "PlaybackSession", session);
    }

    public void ClearPlaybackSession()
    {
        using var connection = Open();
        WriteSetting(connection, "PlaybackSession", "");
    }

    public void RecordRandomPlayback(bool isVideo, string description)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        InsertLedgerEvent(connection, transaction, "RandomPlayback",
            isVideo ? "Video" : "Audio", 0, 0m, 0m, 0m, 0m, 0m, description);
        transaction.Commit();
    }

    static void InsertLedgerEvent(SqliteConnection connection, SqliteTransaction transaction,
        string eventType, string category, int creditsDelta, decimal money,
        decimal barAmount, decimal rockolaAmount, decimal unitPrice, decimal barPercent,
        string description)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO LedgerEvents
                (OccurredAtUtc, EventType, Category, CreditsDelta, MoneyAmount,
                 BarAmount, RockolaAmount, UnitPrice, BarPercent, Description)
            VALUES ($date, $type, $category, $credits, $money, $bar, $rockola,
                    $price, $percent, $description);
            """;
        command.Parameters.AddWithValue("$date", DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$type", eventType);
        command.Parameters.AddWithValue("$category", category);
        command.Parameters.AddWithValue("$credits", creditsDelta);
        command.Parameters.AddWithValue("$money", (double)money);
        command.Parameters.AddWithValue("$bar", (double)barAmount);
        command.Parameters.AddWithValue("$rockola", (double)rockolaAmount);
        command.Parameters.AddWithValue("$price", (double)unitPrice);
        command.Parameters.AddWithValue("$percent", (double)barPercent);
        command.Parameters.AddWithValue("$description", description ?? "");
        command.ExecuteNonQuery();
    }

    public FinanceReport GetFinanceReport(DateTime fromLocal, DateTime toLocal)
    {
        if (toLocal.Date < fromLocal.Date)
            throw new ArgumentException("La fecha final no puede ser anterior a la fecha inicial.");

        var startUtc = DateTime.SpecifyKind(fromLocal.Date, DateTimeKind.Local).ToUniversalTime()
            .ToString("O", System.Globalization.CultureInfo.InvariantCulture);
        var endUtc = DateTime.SpecifyKind(toLocal.Date.AddDays(1), DateTimeKind.Local).ToUniversalTime()
            .ToString("O", System.Globalization.CultureInfo.InvariantCulture);

        var topUpCredits = 0;
        var money = 0m;
        var barShare = 0m;
        var rockolaShare = 0m;
        var randomPlays = 0;
        var consumedCredits = 0;
        var consumedEquivalent = 0m;
        var categories = new Dictionary<string, (int Tracks, int Credits, decimal Equivalent)>
        {
            ["NormalAudio"] = (0, 0, 0m),
            ["NormalVideo"] = (0, 0, 0m),
            ["VipAudio"] = (0, 0, 0m),
            ["VipVideo"] = (0, 0, 0m)
        };

        using var connection = Open();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT EventType, Category, CreditsDelta, MoneyAmount
                FROM LedgerEvents
                WHERE OccurredAtUtc >= $start AND OccurredAtUtc < $end;
                """;
            command.Parameters.AddWithValue("$start", startUtc);
            command.Parameters.AddWithValue("$end", endUtc);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var eventType = reader.GetString(0);
                var category = reader.GetString(1);
                var delta = reader.GetInt32(2);
                var amount = Convert.ToDecimal(reader.GetDouble(3));

                if (eventType == "CreditTopUp")
                {
                    topUpCredits += delta;
                    money += amount;
                }
                else if (eventType == "Consumption" && categories.ContainsKey(category))
                {
                    var entry = categories[category];
                    categories[category] = (entry.Tracks + 1, entry.Credits - delta, entry.Equivalent + amount);
                    consumedCredits -= delta;
                    consumedEquivalent += amount;
                }
                else if (eventType == "RandomPlayback")
                {
                    randomPlays++;
                }
            }
        }

        // La distribución del período siempre usa el porcentaje vigente en CONFIGURACIÓN,
        // también para ingresos históricos incluidos en este reporte.
        var configuredBarPercent = Math.Clamp(ReadDecimal(connection, "BarOwnerPercent", 50m), 0m, 100m);
        barShare = decimal.Round(money * configuredBarPercent / 100m, 2, MidpointRounding.AwayFromZero);
        rockolaShare = money - barShare;

        int BalanceBefore(string boundary)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COALESCE(SUM(CreditsDelta), 0) FROM LedgerEvents WHERE OccurredAtUtc < $boundary;";
            command.Parameters.AddWithValue("$boundary", boundary);
            return Convert.ToInt32(command.ExecuteScalar() ?? 0);
        }

        int BalanceThrough(string boundary)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COALESCE(SUM(CreditsDelta), 0) FROM LedgerEvents WHERE OccurredAtUtc < $boundary;";
            command.Parameters.AddWithValue("$boundary", boundary);
            return Convert.ToInt32(command.ExecuteScalar() ?? 0);
        }

        ConsumptionReport GetCategory(string key)
        {
            var item = categories[key];
            return new ConsumptionReport(item.Tracks, item.Credits, item.Equivalent);
        }

        return new FinanceReport(
            topUpCredits, money, barShare, rockolaShare,
            GetCategory("NormalAudio"), GetCategory("NormalVideo"),
            GetCategory("VipAudio"), GetCategory("VipVideo"),
            consumedCredits, consumedEquivalent, randomPlays,
            BalanceBefore(startUtc), BalanceThrough(endUtc));
    }

    // Reinicia las estadísticas financieras y deja el saldo de créditos en cero.
    // La configuración, el catálogo y las sesiones de reproducción no se modifican.
    public void ResetStatisticsAndCredits()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        WriteSetting(connection, "Credits", "0", transaction);

        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "DELETE FROM LedgerEvents;";
            clear.ExecuteNonQuery();
        }

        InsertLedgerEvent(connection, transaction, "OpeningBalance", "Opening",
            0, 0m, 0m, 0m, 0m, 0m,
            "Saldo inicial en cero después del reinicio de estadísticas y créditos");
        transaction.Commit();

        // Verificación de escritura: el reset no se considera correcto hasta que
        // una conexión nueva lea saldo cero desde la misma base compartida.
        var verifiedBalance = LoadSettings().Credits;
        if (verifiedBalance != 0)
            throw new InvalidOperationException($"El saldo no quedó en cero en SQLite (saldo leído: {verifiedBalance}).");
    }

    public void SaveCredits(int credits)
    {
        using var connection = Open();
        WriteSetting(connection, "Credits", Math.Max(0, credits).ToString());
    }

    // La limpieza del catálogo se persiste explícitamente para distinguirla
    // de una base nueva que todavía necesita su primera importación.
    public bool WasCatalogExplicitlyCleared()
    {
        using var connection = Open();
        return ReadSetting(connection, "CatalogExplicitlyCleared", "0") == "1";
    }

    public void ClearCatalog()
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var clear = connection.CreateCommand();
        clear.Transaction = transaction;
        clear.CommandText = "DELETE FROM Tracks; DELETE FROM Albums;";
        clear.ExecuteNonQuery();
        WriteSetting(connection, "CatalogExplicitlyCleared", "1", transaction);
        transaction.Commit();
    }

    static string CatalogUpper(string? value) => (value ?? "").Trim().ToUpperInvariant();


    // Recupera el catálogo persistido sin enumerar carpetas ni abrir archivos multimedia.
    // La base SQLite es la fuente principal durante los arranques posteriores.
    public List<Album> LoadCatalog()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.Id, a.Title, a.Artist, a.Year, a.IsDemo,
                   t.Title, t.Artist, t.AlbumTitle, t.TrackNumber,
                   t.DurationMs, t.FilePath, t.IsVideo
            FROM Albums a
            LEFT JOIN Tracks t ON t.AlbumId = a.Id
            ORDER BY a.Artist COLLATE NOCASE, a.Title COLLATE NOCASE,
                     t.TrackNumber, t.Id;
            """;

        var albums = new List<Album>();
        var byId = new Dictionary<int, Album>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var albumId = reader.GetInt32(0);
            if (!byId.TryGetValue(albumId, out var album))
            {
                album = new Album
                {
                    Id = albumId,
                    Title = reader.GetString(1),
                    Artist = reader.GetString(2),
                    Year = reader.GetInt32(3),
                    IsDemo = reader.GetInt32(4) != 0
                };
                byId.Add(albumId, album);
                albums.Add(album);
            }

            if (reader.IsDBNull(5))
                continue;

            album.Tracks.Add(new Track
            {
                Title = reader.GetString(5),
                Artist = reader.GetString(6),
                AlbumTitle = reader.GetString(7),
                Number = reader.GetInt32(8),
                Duration = TimeSpan.FromMilliseconds(reader.GetInt64(9)),
                FilePath = reader.IsDBNull(10) ? null : reader.GetString(10),
                IsVideo = reader.GetInt32(11) != 0
            });
        }

        return albums.Where(a => a.Tracks.Count > 0).ToList();
    }

    // Persiste únicamente duraciones recuperadas, sin reemplazar catálogo,
    // créditos, sesiones ni datos de reproducción.
    public int UpdateMissingTrackDurations(IReadOnlyList<Album> albums)
    {
        var updated = 0;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE Tracks
            SET DurationMs = $duration
            WHERE FilePath = $path AND DurationMs = 0;
            """;
        var durationParameter = command.Parameters.Add("$duration", SqliteType.Integer);
        var pathParameter = command.Parameters.Add("$path", SqliteType.Text);
        command.Prepare();

        foreach (var album in albums)
        {
            foreach (var track in album.Tracks)
            {
                if (track.Duration <= TimeSpan.Zero || string.IsNullOrWhiteSpace(track.FilePath))
                    continue;
                durationParameter.Value = (long)track.Duration.TotalMilliseconds;
                pathParameter.Value = track.FilePath;
                updated += command.ExecuteNonQuery();
            }
        }

        transaction.Commit();
        return updated;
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

        using var insertAlbum = connection.CreateCommand();
        insertAlbum.Transaction = transaction;
        insertAlbum.CommandText = """
            INSERT INTO Albums(Id, Title, Artist, Year, IsDemo)
            VALUES ($id, $title, $artist, $year, $demo);
            """;
        insertAlbum.Parameters.Add("$id", SqliteType.Integer);
        insertAlbum.Parameters.Add("$title", SqliteType.Text);
        insertAlbum.Parameters.Add("$artist", SqliteType.Text);
        insertAlbum.Parameters.Add("$year", SqliteType.Integer);
        insertAlbum.Parameters.Add("$demo", SqliteType.Integer);
        insertAlbum.Prepare();

        using var insertTrack = connection.CreateCommand();
        insertTrack.Transaction = transaction;
        insertTrack.CommandText = """
            INSERT INTO Tracks(AlbumId, Title, Artist, AlbumTitle, TrackNumber, DurationMs, FilePath, IsVideo)
            VALUES ($albumId, $title, $artist, $albumTitle, $number, $duration, $path, $video);
            """;
        insertTrack.Parameters.Add("$albumId", SqliteType.Integer);
        insertTrack.Parameters.Add("$title", SqliteType.Text);
        insertTrack.Parameters.Add("$artist", SqliteType.Text);
        insertTrack.Parameters.Add("$albumTitle", SqliteType.Text);
        insertTrack.Parameters.Add("$number", SqliteType.Integer);
        insertTrack.Parameters.Add("$duration", SqliteType.Integer);
        insertTrack.Parameters.Add("$path", SqliteType.Text);
        insertTrack.Parameters.Add("$video", SqliteType.Integer);
        insertTrack.Prepare();

        foreach (var album in albums)
        {
            insertAlbum.Parameters["$id"].Value = album.Id;
            insertAlbum.Parameters["$title"].Value = CatalogUpper(album.Title);
            insertAlbum.Parameters["$artist"].Value = CatalogUpper(album.Artist);
            insertAlbum.Parameters["$year"].Value = album.Year;
            insertAlbum.Parameters["$demo"].Value = album.IsDemo ? 1 : 0;
            insertAlbum.ExecuteNonQuery();

            foreach (var track in album.Tracks)
            {
                insertTrack.Parameters["$albumId"].Value = album.Id;
                insertTrack.Parameters["$title"].Value = CatalogUpper(track.Title);
                insertTrack.Parameters["$artist"].Value = CatalogUpper(track.Artist);
                insertTrack.Parameters["$albumTitle"].Value = CatalogUpper(track.AlbumTitle);
                insertTrack.Parameters["$number"].Value = track.Number;
                insertTrack.Parameters["$duration"].Value = (long)track.Duration.TotalMilliseconds;
                insertTrack.Parameters["$path"].Value = (object?)track.FilePath ?? DBNull.Value;
                insertTrack.Parameters["$video"].Value = track.IsVideo ? 1 : 0;
                insertTrack.ExecuteNonQuery();
            }
        }

        WriteSetting(connection, "CatalogExplicitlyCleared", albums.Count == 0 ? "1" : "0", transaction);
        transaction.Commit();
    }
}
