using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

sealed class SoundIntelligenceService
{
    static readonly string[] AudioExtensions = [".mp3", ".wav", ".flac", ".wma", ".aac", ".m4a", ".ogg", ".opus", ".aiff", ".aif", ".ape", ".ac3", ".dts", ".amr"];
    static readonly string[] VideoExtensions = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mpeg", ".mpg", ".ts", ".3gp", ".ogv", ".flv", ".vob", ".m2ts"];
    static readonly float[] Frequencies = [60f, 170f, 310f, 600f, 1000f, 3000f, 6000f, 12000f, 14000f, 16000f];
    static readonly ConcurrentDictionary<string, SoundIntelligenceProfile> Cache = new(StringComparer.OrdinalIgnoreCase);
    static readonly object InitGate = new();
    static bool _initialized;

    public SoundIntelligenceService() => EnsureInitialized();

    static void EnsureInitialized()
    {
        if (_initialized) return;
        lock (InitGate)
        {
            if (_initialized) return;
            _ = new RockolaDatabase();
            using var connection = Open();
            MigrateLegacyProfiles(connection);
            _initialized = true;
        }
    }

    static SqliteConnection Open() => RockolaDatabase.OpenSharedConnection();

    static void MigrateLegacyProfiles(SqliteConnection connection)
    {
        var legacyPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeon", "sound-intelligence.db");
        if (!File.Exists(legacyPath)) return;

        using (var marker = connection.CreateCommand())
        {
            marker.CommandText = "SELECT Value FROM Settings WHERE Key = 'SoundProfilesLegacyImported';";
            if (string.Equals(marker.ExecuteScalar() as string, "1", StringComparison.Ordinal))
                return;
        }

        var attached = false;
        var migrationCompleted = false;
        try
        {
            using (var attach = connection.CreateCommand())
            {
                attach.CommandText = "ATTACH DATABASE $legacy AS legacy_profiles;";
                attach.Parameters.AddWithValue("$legacy", legacyPath);
                attach.ExecuteNonQuery();
                attached = true;
            }

            using (var exists = connection.CreateCommand())
            {
                exists.CommandText = "SELECT COUNT(*) FROM legacy_profiles.sqlite_master WHERE type='table' AND name='SoundProfiles';";
                if (Convert.ToInt32(exists.ExecuteScalar()) > 0)
                {
                    using var copy = connection.CreateCommand();
                    copy.CommandText = """
                        INSERT OR IGNORE INTO main.SoundProfiles
                        (FilePath, FileLength, LastWriteUtcTicks, DurationMs, RmsDbfs, PeakDbfs,
                         GainDb, EqualizerJson, NormalizeEnabled, EqualizerEnabled, AnalyzedAtUtc, AlgorithmVersion)
                        SELECT FilePath, FileLength, LastWriteUtcTicks, DurationMs, RmsDbfs, PeakDbfs,
                               GainDb, EqualizerJson, NormalizeEnabled, EqualizerEnabled, AnalyzedAtUtc, AlgorithmVersion
                        FROM legacy_profiles.SoundProfiles;
                        """;
                    copy.ExecuteNonQuery();
                }
            }

            using (var mark = connection.CreateCommand())
            {
                mark.CommandText = """
                    INSERT INTO Settings(Key, Value) VALUES ('SoundProfilesLegacyImported', '1')
                    ON CONFLICT(Key) DO UPDATE SET Value = '1';
                    """;
                mark.ExecuteNonQuery();
                migrationCompleted = true;
            }
        }
        catch
        {
            // La base principal sigue disponible; el archivo legado se conserva para reintentar.
        }
        finally
        {
            if (attached)
            {
                try
                {
                    using var detach = connection.CreateCommand();
                    detach.CommandText = "DETACH DATABASE legacy_profiles;";
                    detach.ExecuteNonQuery();
                }
                catch { /* La conexión se cerrará al salir. */ }
            }
            if (migrationCompleted)
            {
                try
                {
                    var archivePath = legacyPath + ".migrated.bak";
                    if (File.Exists(archivePath))
                        archivePath = legacyPath + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".migrated.bak";
                    File.Move(legacyPath, archivePath);
                }
                catch { /* Si no puede archivarse, la base antigua queda intacta y ya no se utiliza. */ }
            }
        }
    }

    public static void Preload()
    {
        EnsureInitialized();
        lock (InitGate)
        {
            if (Cache.Count > 0) return;
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT FilePath, FileLength, LastWriteUtcTicks, DurationMs, RmsDbfs,
                       PeakDbfs, GainDb, EqualizerJson, NormalizeEnabled, EqualizerEnabled,
                       AnalyzedAtUtc, AlgorithmVersion
                FROM SoundProfiles;
                """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                try
                {
                    var bands = JsonSerializer.Deserialize<float[]>(reader.GetString(7)) ?? [];
                    if (bands.Length != Frequencies.Length) continue;
                    var profile = new SoundIntelligenceProfile(
                        reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2),
                        reader.GetInt64(3), reader.GetDouble(4), reader.GetDouble(5),
                        reader.GetDouble(6), bands, reader.GetInt32(8) != 0,
                        reader.GetInt32(9) != 0, reader.GetString(10), reader.GetInt32(11));
                    Cache[profile.FilePath] = profile;
                }
                catch { /* Un perfil dañado nunca debe impedir reproducir. */ }
            }
        }
    }

    public static SoundIntelligenceProfile? GetCachedProfile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Cache.TryGetValue(Path.GetFullPath(path), out var profile))
            return null;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length != profile.FileLength ||
                info.LastWriteTimeUtc.Ticks != profile.LastWriteUtcTicks)
                return null;
            return profile;
        }
        catch { return null; }
    }

    public async Task<SoundAnalysisSummary> AnalyzeFolderAsync(
        string folder, bool normalize, bool equalize,
        IProgress<SoundAnalysisProgress>? progress, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("Selecciona una carpeta existente.");
        if (!normalize && !equalize)
            throw new InvalidOperationException("Activa al menos una opción de análisis.");

        var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
            .Where(path => AudioExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase) ||
                           VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var totalBytes = files.Sum(path => { try { return new FileInfo(path).Length; } catch { return 0L; } });
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var analyzed = 0;
        var skipped = 0;
        var failed = 0;
        var updated = 0;
        var processedBytes = 0L;

        foreach (var path in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            long fileBytes = 0;
            try
            {
                var info = new FileInfo(path);
                fileBytes = info.Length;
                var cached = GetCachedProfile(path);
                if (cached != null && cached.NormalizeEnabled == normalize &&
                    cached.EqualizerEnabled == equalize && cached.AlgorithmVersion == 1)
                {
                    skipped++;
                }
                else
                {
                    var profile = await Task.Run(() => AnalyzeFile(path, normalize, equalize, cancellationToken), cancellationToken);
                    SaveProfile(profile);
                    analyzed++;
                    updated++;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (NotSupportedException) { skipped++; }
            catch (Exception) { failed++; }
            processedBytes += fileBytes;
            var remaining = files.Length - analyzed - skipped - failed;
            var estimate = stopwatch.Elapsed;
            if (processedBytes > 0 && totalBytes > processedBytes)
                estimate = TimeSpan.FromSeconds(stopwatch.Elapsed.TotalSeconds * totalBytes / processedBytes);
            progress?.Report(new SoundAnalysisProgress(files.Length, analyzed, skipped, failed,
                Path.GetFileName(path), estimate, stopwatch.Elapsed, remaining));
        }

        return new SoundAnalysisSummary(files.Length, analyzed, skipped, failed,
            stopwatch.Elapsed, totalBytes);
    }

    static SoundIntelligenceProfile AnalyzeFile(
        string path, bool normalize, bool equalize, CancellationToken cancellationToken)
    {
        var info = new FileInfo(path);
        using var reader = new MediaFoundationReader(path);
        var samples = reader.ToSampleProvider();
        var channels = Math.Max(1, reader.WaveFormat.Channels);
        const int frameSize = 2048;
        const int readSize = 8192;
        var input = new float[readSize];
        var mono = new float[frameSize];
        var frameFill = 0;
        double sumSquares = 0;
        double peak = 0;
        long sampleCount = 0;
        var bandPower = new double[Frequencies.Length];
        var bandHits = new long[Frequencies.Length];
        var frames = 0;
        var totalRead = 0L;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var read = samples.Read(input, 0, input.Length - input.Length % channels);
            if (read <= 0) break;
            totalRead += read;
            for (var i = 0; i + channels <= read; i += channels)
            {
                double mixed = 0;
                for (var channel = 0; channel < channels; channel++)
                    mixed += input[i + channel];
                var value = (float)(mixed / channels);
                var absolute = Math.Abs(value);
                if (absolute > peak) peak = absolute;
                sumSquares += value * value;
                sampleCount++;
                mono[frameFill++] = value;
                if (frameFill == frameSize)
                {
                    if (equalize)
                    {
                        AccumulateSpectrum(mono, reader.WaveFormat.SampleRate, bandPower, bandHits);
                        frames++;
                    }
                    frameFill = 0;
                }
            }
        }

        if (sampleCount == 0 || peak < 0.000001)
            throw new InvalidDataException("El archivo no contiene audio decodificable.");
        var rms = Math.Sqrt(sumSquares / sampleCount);
        var rmsDb = 20 * Math.Log10(Math.Max(rms, 1e-9));
        var peakDb = 20 * Math.Log10(Math.Max(peak, 1e-9));
        var gain = normalize ? Math.Clamp(-18.0 - rmsDb, -12.0, 6.0) : 0.0;
        if (normalize)
        {
            var peakSafeGain = 20.0 * Math.Log10(0.98 / peak);
            gain = Math.Min(gain, peakSafeGain);
        }

        var bands = new float[Frequencies.Length];
        if (equalize && frames > 0)
        {
            var levels = new double[Frequencies.Length];
            var valid = new List<double>();
            for (var i = 0; i < levels.Length; i++)
            {
                levels[i] = bandHits[i] == 0 ? double.NaN :
                    10.0 * Math.Log10(Math.Max(1e-18, bandPower[i] / bandHits[i]));
                if (!double.IsNaN(levels[i])) valid.Add(levels[i]);
            }
            var reference = valid.Count == 0 ? 0 : valid.Average();
            for (var i = 0; i < bands.Length; i++)
                bands[i] = double.IsNaN(levels[i]) ? 0f :
                    (float)Math.Clamp((reference - levels[i]) * 0.30, -3.0, 3.0);
        }

        return new SoundIntelligenceProfile(
            Path.GetFullPath(path), info.Length, info.LastWriteTimeUtc.Ticks,
            reader.TotalTime.Ticks / TimeSpan.TicksPerMillisecond,
            rmsDb, peakDb, gain, bands, normalize, equalize,
            DateTime.UtcNow.ToString("O"), 1);
    }

    static void AccumulateSpectrum(float[] frame, int sampleRate, double[] power, long[] hits)
    {
        var data = new Complex[frame.Length];
        for (var i = 0; i < frame.Length; i++)
        {
            var window = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (frame.Length - 1));
            data[i] = new Complex(frame[i] * window, 0);
        }
        Fft(data);
        var nyquist = sampleRate / 2.0;
        for (var band = 0; band < Frequencies.Length; band++)
        {
            var lower = band == 0 ? 20.0 : Math.Sqrt(Frequencies[band - 1] * Frequencies[band]);
            var upper = band == Frequencies.Length - 1 ? nyquist :
                Math.Sqrt(Frequencies[band] * Frequencies[band + 1]);
            var first = Math.Max(1, (int)Math.Ceiling(lower * frame.Length / sampleRate));
            var last = Math.Min(frame.Length / 2, (int)Math.Floor(Math.Min(upper, nyquist) * frame.Length / sampleRate));
            if (last < first) continue;
            double sum = 0;
            for (var bin = first; bin <= last; bin++)
                sum += data[bin].Magnitude * data[bin].Magnitude;
            if (sum <= 0) continue;
            power[band] += sum / (last - first + 1);
            hits[band]++;
        }
    }

    static void Fft(Complex[] data)
    {
        var n = data.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (data[i], data[j]) = (data[j], data[i]);
        }
        for (var length = 2; length <= n; length <<= 1)
        {
            var angle = -2.0 * Math.PI / length;
            var root = new Complex(Math.Cos(angle), Math.Sin(angle));
            for (var start = 0; start < n; start += length)
            {
                var factor = Complex.One;
                var half = length >> 1;
                for (var offset = 0; offset < half; offset++)
                {
                    var even = data[start + offset];
                    var odd = data[start + offset + half] * factor;
                    data[start + offset] = even + odd;
                    data[start + offset + half] = even - odd;
                    factor *= root;
                }
            }
        }
    }

    static void SaveProfile(SoundIntelligenceProfile profile)
    {
        EnsureInitialized();
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO SoundProfiles
            (FilePath, FileLength, LastWriteUtcTicks, DurationMs, RmsDbfs, PeakDbfs,
             GainDb, EqualizerJson, NormalizeEnabled, EqualizerEnabled, AnalyzedAtUtc, AlgorithmVersion)
            VALUES ($path, $length, $write, $duration, $rms, $peak, $gain, $eq, $normalize, $equalize, $at, $version)
            ON CONFLICT(FilePath) DO UPDATE SET
                FileLength=excluded.FileLength, LastWriteUtcTicks=excluded.LastWriteUtcTicks,
                DurationMs=excluded.DurationMs, RmsDbfs=excluded.RmsDbfs, PeakDbfs=excluded.PeakDbfs,
                GainDb=excluded.GainDb, EqualizerJson=excluded.EqualizerJson,
                NormalizeEnabled=excluded.NormalizeEnabled, EqualizerEnabled=excluded.EqualizerEnabled,
                AnalyzedAtUtc=excluded.AnalyzedAtUtc, AlgorithmVersion=excluded.AlgorithmVersion;
            """;
        command.Parameters.AddWithValue("$path", profile.FilePath);
        command.Parameters.AddWithValue("$length", profile.FileLength);
        command.Parameters.AddWithValue("$write", profile.LastWriteUtcTicks);
        command.Parameters.AddWithValue("$duration", profile.DurationMs);
        command.Parameters.AddWithValue("$rms", profile.RmsDbfs);
        command.Parameters.AddWithValue("$peak", profile.PeakDbfs);
        command.Parameters.AddWithValue("$gain", profile.GainDb);
        command.Parameters.AddWithValue("$eq", JsonSerializer.Serialize(profile.EqualizerBands));
        command.Parameters.AddWithValue("$normalize", profile.NormalizeEnabled ? 1 : 0);
        command.Parameters.AddWithValue("$equalize", profile.EqualizerEnabled ? 1 : 0);
        command.Parameters.AddWithValue("$at", profile.AnalyzedAtUtc);
        command.Parameters.AddWithValue("$version", profile.AlgorithmVersion);
        command.ExecuteNonQuery();
        Cache[profile.FilePath] = profile;
    }
}
