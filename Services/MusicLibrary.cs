using System.Diagnostics;
using RockolaNeon.Models;

namespace RockolaNeon.Services;

sealed record LibraryScanProgress(int FilesFound, int FilesProcessed, int Skipped, string Phase);

static class MusicLibrary
{
    static readonly string[] AudioExtensions = [".mp3", ".wav", ".flac", ".wma", ".aac", ".m4a", ".ogg", ".opus", ".aiff", ".aif", ".ape", ".ac3", ".dts", ".amr"];
    static readonly string[] VideoExtensions = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mpeg", ".mpg", ".ts", ".3gp", ".ogv", ".flv", ".vob", ".m2ts"];
    static readonly string[] CoverNames = ["folder.jpg", "folder.jpeg", "folder.png", "cover.jpg", "cover.jpeg", "cover.png", "front.jpg", "album.jpg", "artwork.jpg"];
    static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    public static LibraryLoad Load(string? preferredFolder = null)
    {
        var folder = !string.IsNullOrWhiteSpace(preferredFolder) && Directory.Exists(preferredFolder)
            ? Path.GetFullPath(preferredFolder)
            : ResolveFolder();
        var skipped = 0;
        List<Album> albums;
        try
        {
            albums = Scan(folder, ref skipped);
        }
        catch
        {
            albums = [];
        }

        var demo = albums.Count == 0;
        if (demo)
            albums = BuildDemo();

        return new LibraryLoad
        {
            Albums = albums,
            Folder = folder,
            IsDemo = demo,
            Skipped = skipped
        };
    }

    public static string ResolveFolder()
    {
        var candidates = new List<string>
        {
            Path.Combine(Directory.GetCurrentDirectory(), "Musica")
        };

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
            candidates.Add(Path.Combine(dir.FullName, "Musica"));

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (Directory.Exists(candidate))
                return candidate;
        }

        var created = Path.Combine(Directory.GetCurrentDirectory(), "Musica");
        Directory.CreateDirectory(created);
        return created;
    }

    public static LibraryLoad ScanFolder(string folder, IProgress<LibraryScanProgress>? progress = null)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new DirectoryNotFoundException("La carpeta seleccionada no existe o no está disponible.");
        var root = Path.GetFullPath(folder);
        var skipped = 0;
        var albums = Scan(root, ref skipped, progress);
        if (albums.Count == 0 || albums.Sum(album => album.Tracks.Count) == 0)
            throw new InvalidOperationException("No se encontraron archivos de audio o video compatibles. El catálogo actual se conserva.");
        return new LibraryLoad { Albums = albums, Folder = root, IsDemo = false, Skipped = skipped };
    }

    // Repara duraciones antiguas guardadas como cero en SQLite sin reconstruir el catálogo.
    // Solo abre los archivos que realmente necesitan reparación.
    public static int RefreshMissingDurations(IReadOnlyList<Album> albums)
    {
        var timer = Stopwatch.StartNew();
        var attempted = 0;
        var updated = 0;

        foreach (var album in albums)
        {
            foreach (var track in album.Tracks)
            {
                if (track.Duration > TimeSpan.Zero ||
                    string.IsNullOrWhiteSpace(track.FilePath) ||
                    !File.Exists(track.FilePath))
                    continue;

                attempted++;
                var duration = ReadTrackDurationDeep(track.FilePath);
                if (duration <= TimeSpan.Zero)
                    continue;

                track.Duration = duration;
                updated++;
            }
        }

        timer.Stop();
        LogImportTiming(
            $"DURATION_REPAIR attempted={attempted}; updated={updated}; unresolved={attempted - updated}",
            timer.ElapsedMilliseconds,
            albums.Count,
            albums.Sum(album => album.Tracks.Count));
        return updated;
    }

  public static void LogImportTiming(string stage, long elapsedMs, int albums, int tracks)
    {
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RockolaNeon");
            Directory.CreateDirectory(folder);
            var logPath = Path.Combine(folder, "catalog-import.log");
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {stage}; elapsed_ms={elapsedMs}; albums={albums}; tracks={tracks}{Environment.NewLine}";
            File.AppendAllText(logPath, line);
        }
        catch
        {
            // El diagnóstico nunca debe interrumpir la importación.
        }
    }

    static List<Album> Scan(string root, ref int skipped, IProgress<LibraryScanProgress>? progress = null)
    {
        var totalTimer = Stopwatch.StartNew();
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException("La carpeta musical no está disponible.");

        var groups = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase);
        var mediaFiles = new List<string>();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint
        };

        var enumerationTimer = Stopwatch.StartNew();
        foreach (var file in Directory.EnumerateFiles(root, "*", options))
        {
            var extension = Path.GetExtension(file);
            if (AudioExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                VideoExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                mediaFiles.Add(file);

            if (mediaFiles.Count % 250 == 0 && mediaFiles.Count > 0)
                progress?.Report(new LibraryScanProgress(mediaFiles.Count, 0, skipped, "Buscando archivos"));
        }

        enumerationTimer.Stop();
        progress?.Report(new LibraryScanProgress(mediaFiles.Count, 0, skipped, "Registrando archivos"));

        // Cada archivo se registra secuencialmente; los lectores de duración deben ser ligeros.
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var processed = 0;
        var catalogTimer = Stopwatch.StartNew();
        foreach (var path in mediaFiles)
        {
            try
            {
                var normalizedPath = Path.GetFullPath(path);
                if (!seenPaths.Add(normalizedPath))
                {
                    skipped++;
                    processed++;
                    continue;
                }

                AddFile(root, normalizedPath, groups);
            }
            catch
            {
                skipped++;
            }

            processed++;
            if (processed % 5 == 0 || processed == mediaFiles.Count)
                progress?.Report(new LibraryScanProgress(mediaFiles.Count, processed, skipped, "Registrando archivos"));
        }

        catalogTimer.Stop();

        var aggregationTimer = Stopwatch.StartNew();
        var albums = new List<Album>();
        var id = 1;
        foreach (var group in groups.Values.OrderBy(g => g.Artist, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase))
        {
            group.Tracks.Sort(static (a, b) =>
            {
                var an = a.Number <= 0 ? int.MaxValue : a.Number;
                var bn = b.Number <= 0 ? int.MaxValue : b.Number;
                var byNumber = an.CompareTo(bn);
                if (byNumber != 0)
                    return byNumber;
                return string.Compare(a.FilePath, b.FilePath, StringComparison.CurrentCultureIgnoreCase);
            });

            if (group.Tracks.Any(t => t.Number <= 0))
            {
                for (var i = 0; i < group.Tracks.Count; i++)
                    group.Tracks[i].Number = i + 1;
            }

            albums.Add(new Album
            {
                Id = id++,
                Title = group.Title,
                Artist = group.Artist,
                Year = group.Year,
                Cover = group.Cover,
                Tracks = group.Tracks
            });
        }

        aggregationTimer.Stop();
        totalTimer.Stop();
        LogImportTiming(
            $"SCAN enumeration_ms={enumerationTimer.ElapsedMilliseconds}; catalog_ms={catalogTimer.ElapsedMilliseconds}; aggregation_ms={aggregationTimer.ElapsedMilliseconds}; skipped={skipped}; root={root}",
            totalTimer.ElapsedMilliseconds,
            albums.Count,
            albums.Sum(album => album.Tracks.Count));

        return albums;
    }

    static void AddFile(string root, string path, Dictionary<string, Group> groups)
    {
        // El catálogo se construye exclusivamente con la estructura de carpetas
        // y el nombre del archivo. No se abren archivos multimedia ni se leen tags,
        // cabeceras, duración o imágenes incrustadas.
        var title = Path.GetFileNameWithoutExtension(path).Trim().ToUpperInvariant();
        var extension = Path.GetExtension(path);
        var isVideo = VideoExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        var directory = Path.GetDirectoryName(path) ?? root;
        var hierarchy = ResolveArtistAlbum(root, directory);

        var artist = string.IsNullOrWhiteSpace(hierarchy.Artist)
            ? "ARTISTA DESCONOCIDO"
            : hierarchy.Artist.Trim().ToUpperInvariant();
        var album = string.IsNullOrWhiteSpace(hierarchy.Album)
            ? "SENCILLOS"
            : hierarchy.Album.Trim().ToUpperInvariant();

        var key = artist + "\\u001f" + album;
        if (!groups.TryGetValue(key, out var group))
        {
            group = new Group { Artist = artist, Title = album, Year = 0 };
            groups.Add(key, group);
        }

        if (!group.CoverChecked)
        {
            // Solo se busca una portada externa por álbum; nunca se leen imágenes
            // incrustadas en los archivos de audio o video.
            group.Cover = LoadFolderCover(hierarchy.AlbumDirectory);
            group.CoverChecked = true;
        }

        group.Tracks.Add(new Track
        {
            Title = title,
            Artist = artist,
            AlbumTitle = album,
            Number = 0,
            Duration = ReadTrackDuration(path),
            FilePath = path,
            IsVideo = isVideo,
            DemoSeed = path.GetHashCode()
        });
    }

    // Recupera la duración individual sin leer etiquetas para construir el catálogo.
    // ISO-BMFF usa mvhd para evitar bloqueos de TagLib en contenedores MP4/M4A/MOV.
    // Lectura de duración de bajo costo: solo cabeceras/índices pequeños.
    // No se usa TagLib durante la importación para evitar abrir y analizar cada medio.
    // Recupera duración sin consultar etiquetas para nombres, artista, álbum o pista.
    // Para formatos ISO-BMFF se conserva el lector mvhd seguro; para el resto,
    // se prueban lectores rápidos y TagLib ReadStyle.None como respaldo general.
    static TimeSpan ReadTrackDuration(string path)
    {
        var extension = Path.GetExtension(path);
        var isIsoBmff = extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".m4v", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".m4a", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".mov", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".3gp", StringComparison.OrdinalIgnoreCase);

        if (isIsoBmff)
        {
            try
            {
                var duration = ReadIsoBmffDuration(path) ?? TimeSpan.Zero;
                if (duration > TimeSpan.Zero)
                    return duration;
            }
            catch
            {
                // Si mvhd falta, está fragmentado o no es legible, probar el respaldo general.
            }
        }

        // Los lectores directos son preferidos por velocidad, pero un resultado
        // cero/no reconocido no debe impedir el respaldo general de TagLib.
        try
        {
            TimeSpan duration = TimeSpan.Zero;
            if (extension.Equals(".wav", StringComparison.OrdinalIgnoreCase))
                duration = ReadWaveDuration(path);
            else if (extension.Equals(".flac", StringComparison.OrdinalIgnoreCase))
                duration = ReadFlacDuration(path);

            if (duration > TimeSpan.Zero)
                return duration;
        }
        catch
        {
            // Se intenta el lector general si el lector rápido no reconoce el archivo.
        }

        var durationFromTags = TimeSpan.Zero;
        try
        {
            using var media = TagLib.File.Create(path, TagLib.ReadStyle.None);
            if (media.Properties is { } properties && properties.Duration > TimeSpan.Zero)
                durationFromTags = properties.Duration;
        }
        catch
        {
            // Si el lector ligero no reconoce el códec, probar el respaldo selectivo.
        }

        if (durationFromTags > TimeSpan.Zero)
            return durationFromTags;

        // No ejecutar parsers de promedio ni recorrer todos los frames durante el escaneo.
        // Si ReadStyle.None no obtiene duración, se conserva cero y el catálogo termina
        // sin bloquearse por un medio VBR o un códec problemático.

        return TimeSpan.Zero;
    }

    // Reparación exhaustiva solo fuera del escaneo y del hilo visual.
    // Mantiene los lectores rápidos primero; los lectores de promedio se reservan
    // para pistas que siguen sin duración después del primer intento.
    static TimeSpan ReadTrackDurationDeep(string path)
    {
        var duration = ReadTrackDuration(path);
        if (duration > TimeSpan.Zero)
            return duration;

        var extension = Path.GetExtension(path);
        if (extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var mp3 = new NAudio.Wave.Mp3FileReader(path);
                if (mp3.TotalTime > TimeSpan.Zero)
                    return mp3.TotalTime;
            }
            catch
            {
                // El MP3 puede usar un flujo dañado o un perfil no reconocido por NAudio.
            }
        }

        if (AudioExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                using var media = TagLib.File.Create(path, TagLib.ReadStyle.Average);
                if (media.Properties is { } properties && properties.Duration > TimeSpan.Zero)
                    return properties.Duration;
            }
            catch
            {
                // El archivo permanece en el catálogo si ningún lector obtiene duración.
            }
        }

        return TimeSpan.Zero;
    }

    static TimeSpan ReadWaveDuration(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(stream);
        if (new string(reader.ReadChars(4)) != "RIFF") return TimeSpan.Zero;
        stream.Position = 12;
        uint byteRate = 0;
        uint dataSize = 0;
        while (stream.Position + 8 <= stream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadUInt32();
            var next = stream.Position + size + (size & 1);
            if (id == "fmt " && size >= 16)
            {
                stream.Position += 8;
                byteRate = reader.ReadUInt32();
            }
            else if (id == "data")
                dataSize = size;
            if (byteRate > 0 && dataSize > 0)
                return TimeSpan.FromSeconds(dataSize / (double)byteRate);
            if (next <= stream.Position || next > stream.Length) break;
            stream.Position = next;
        }
        return TimeSpan.Zero;
    }

    static TimeSpan ReadFlacDuration(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        Span<byte> header = stackalloc byte[4];
        if (stream.Read(header) != 4 || !header.SequenceEqual("fLaC"u8)) return TimeSpan.Zero;
        Span<byte> block = stackalloc byte[4];
        if (stream.Read(block) != 4 || (block[0] & 0x7f) != 0 || ((block[1] << 16) | (block[2] << 8) | block[3]) < 34)
            return TimeSpan.Zero;
        Span<byte> info = stackalloc byte[34];
        if (stream.Read(info) != 34) return TimeSpan.Zero;
        var sampleRate = ((uint)info[10] << 12) | ((uint)info[11] << 4) | ((uint)info[12] >> 4);
        var totalSamples = ((ulong)(info[13] & 0x0f) << 32) | ((ulong)info[14] << 24) |
            ((ulong)info[15] << 16) | ((ulong)info[16] << 8) | info[17];
        return sampleRate > 0 && totalSamples > 0
            ? TimeSpan.FromSeconds(totalSamples / (double)sampleRate)
            : TimeSpan.Zero;
    }

    static TimeSpan ReadMp3Duration(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var length = stream.Length;
        if (length < 4) return TimeSpan.Zero;
        Span<byte> header = stackalloc byte[10];
        stream.Read(header[..(int)Math.Min(10, length)]);
        if (length >= 10 && header[..3].SequenceEqual("ID3"u8))
        {
            var tagSize = ((long)(header[6] & 0x7f) << 21) | ((long)(header[7] & 0x7f) << 14) |
                ((long)(header[8] & 0x7f) << 7) | (header[9] & 0x7f);
            stream.Position = Math.Min(length, 10 + tagSize + ((header[5] & 0x10) != 0 ? 10 : 0));
        }
        else stream.Position = 0;

        var scan = new byte[65536];
        var read = stream.Read(scan, 0, scan.Length);
        int[] bitrates = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
        for (var i = 0; i + 4 <= read; i++)
        {
            var h = ((uint)scan[i] << 24) | ((uint)scan[i + 1] << 16) | ((uint)scan[i + 2] << 8) | scan[i + 3];
            if ((h & 0xffe00000) != 0xffe00000) continue;
            var version = (h >> 19) & 3;
            var layer = (h >> 17) & 3;
            var bitrateIndex = (int)((h >> 12) & 0xf);
            var sampleIndex = (int)((h >> 10) & 3);
            if (version != 3 || layer != 1 || bitrateIndex is 0 or 15 || sampleIndex == 3) continue;
            var bitrate = bitrates[bitrateIndex] * 1000.0;
            return TimeSpan.FromSeconds(Math.Max(0, length - stream.Position + read - i) * 8.0 / bitrate);
        }
        return TimeSpan.Zero;
    }

    // Lee solo el átomo mvhd; no carga el archivo completo en memoria.
    static TimeSpan? ReadIsoBmffDuration(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var fileLength = stream.Length;

            while (stream.Position <= fileLength - 8)
            {
                var atomStart = stream.Position;
                var size32 = ReadUInt32BigEndian(stream);
                Span<byte> typeBytes = stackalloc byte[4];
                stream.ReadExactly(typeBytes);
                var atomType = System.Text.Encoding.ASCII.GetString(typeBytes);
                long headerSize = 8;
                ulong atomSize = size32;

                if (size32 == 1)
                {
                    if (fileLength - stream.Position < 8)
                        return null;
                    atomSize = ReadUInt64BigEndian(stream);
                    headerSize = 16;
                }
                else if (size32 == 0)
                {
                    atomSize = (ulong)(fileLength - atomStart);
                }

                var remaining = (ulong)(fileLength - atomStart);
                if (atomSize < (ulong)headerSize || atomSize > remaining)
                    break;

                var atomEnd = atomStart + (long)atomSize;
                if (atomType == "moov")
                {
                    while (stream.Position <= atomEnd - 8)
                    {
                        var childStart = stream.Position;
                        var childSize32 = ReadUInt32BigEndian(stream);
                        Span<byte> childTypeBytes = stackalloc byte[4];
                        stream.ReadExactly(childTypeBytes);
                        var childType = System.Text.Encoding.ASCII.GetString(childTypeBytes);
                        long childHeaderSize = 8;
                        ulong childSize = childSize32;

                        if (childSize32 == 1)
                        {
                            if (atomEnd - stream.Position < 8)
                                return null;
                            childSize = ReadUInt64BigEndian(stream);
                            childHeaderSize = 16;
                        }
                        else if (childSize32 == 0)
                        {
                            childSize = (ulong)(atomEnd - childStart);
                        }

                        var childRemaining = (ulong)(atomEnd - childStart);
                        if (childSize < (ulong)childHeaderSize || childSize > childRemaining)
                            break;

                        var childEnd = childStart + (long)childSize;
                        if (childType == "mvhd")
                        {
                            if (childEnd - stream.Position < 4)
                                return null;
                            Span<byte> versionAndFlags = stackalloc byte[4];
                            stream.ReadExactly(versionAndFlags);
                            var version = versionAndFlags[0];
                            ulong timescale;
                            ulong duration;

                            if (version == 0)
                            {
                                if (childEnd - stream.Position < 16)
                                    return null;
                                stream.Position += 8;
                                timescale = ReadUInt32BigEndian(stream);
                                duration = ReadUInt32BigEndian(stream);
                            }
                            else if (version == 1)
                            {
                                if (childEnd - stream.Position < 28)
                                    return null;
                                stream.Position += 16;
                                timescale = ReadUInt32BigEndian(stream);
                                duration = ReadUInt64BigEndian(stream);
                            }
                            else
                            {
                                return null;
                            }

                            if (timescale == 0 || duration == 0)
                                return null;

                            var seconds = duration / (double)timescale;
                            if (double.IsNaN(seconds) || double.IsInfinity(seconds) ||
                                seconds <= 0 || seconds > TimeSpan.MaxValue.TotalSeconds)
                                return null;

                            return TimeSpan.FromSeconds(seconds);
                        }

                        stream.Position = childEnd;
                    }
                }

                stream.Position = atomEnd;
            }
        }
        catch
        {
            // Un contenedor dañado o incompleto no debe detener la importación.
        }

        return null;
    }

    static uint ReadUInt32BigEndian(Stream stream)
    {
        Span<byte> buffer = stackalloc byte[4];
        stream.ReadExactly(buffer);
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(buffer);
    }

    static ulong ReadUInt64BigEndian(Stream stream)
    {
        Span<byte> buffer = stackalloc byte[8];
        stream.ReadExactly(buffer);
        return System.Buffers.Binary.BinaryPrimitives.ReadUInt64BigEndian(buffer);
    }

    static (string? Artist, string? Album, string AlbumDirectory) ResolveArtistAlbum(string root, string fileDirectory)
    {
        var relative = Path.GetRelativePath(root, fileDirectory);
        var parts = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return (null, null, root);

        static bool IsMediaFolder(string value) => value.Trim().ToLowerInvariant() is
            "audio" or "audios" or "canciones" or "cancion" or "songs" or "tracks" or "music" or "musica" or "música" or
            "video" or "videos" or "karaoke" or "karaokes" or "fotos" or "imagenes" or "imágenes" or "covers" or "portadas";

        // ROOT es únicamente el contenedor seleccionado. Si dentro hay un artista
        // y luego una carpeta multimedia, el artista es siempre la primera carpeta.
        if (parts.Length >= 2 && IsMediaFolder(parts[1]))
            return (parts[0], "Sencillos", Path.Combine(root, parts[0]));

        if (parts.Length >= 2)
        {
            var albumDirectory = Path.Combine(root, parts[0], parts[1]);
            return (parts[0], parts[1], albumDirectory);
        }

        // Si los archivos están directamente dentro de la carpeta del artista,
        // usar esa carpeta como artista y agruparlos como sencillos.
        return (parts[0], "Sencillos", Path.Combine(root, parts[0]));
    }

    static string? NameOrNull(string directory, string root)
    {
        var full = Path.GetFullPath(directory);
        var rootFull = Path.GetFullPath(root);
        if (string.Equals(full, rootFull, StringComparison.OrdinalIgnoreCase))
            return null;
        return Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
    }

    // Recupera únicamente la imagen de portada de la carpeta del álbum ya catalogado.
    // No abre ni analiza el archivo de audio/video.
    public static Image? LoadCatalogCover(string root, Album album)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            return null;

        var trackPath = album.Tracks
            .Select(track => track.FilePath)
            .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path) && File.Exists(path));
        if (string.IsNullOrWhiteSpace(trackPath))
            return null;

        var fileDirectory = Path.GetDirectoryName(trackPath);
        if (string.IsNullOrWhiteSpace(fileDirectory))
            return null;

        try
        {
            var resolved = ResolveArtistAlbum(Path.GetFullPath(root), fileDirectory);
            return LoadFolderCover(resolved.AlbumDirectory);
        }
        catch
        {
            return null;
        }
    }

    static Image? LoadFolderCover(string directory)
    {
        if (!Directory.Exists(directory))
            return null;

        var candidates = CoverNames.Select(name => Path.Combine(directory, name))
            .Where(File.Exists)
            .Concat(Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly)
                .Where(path => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                .OrderBy(path => Path.GetFileName(path), StringComparer.CurrentCultureIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var path in candidates)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var image = Image.FromStream(stream, false, false);
                return Scale(image, 800);
            }
            catch
            {
                // La siguiente imagen puede ser una portada válida.
            }
        }

        foreach (var folderName in new[] { "Fotos", "Photos", "Imagenes", "Imágenes", "Images", "Portadas", "Artwork" })
        {
            var photoFolder = Path.Combine(directory, folderName);
            if (!Directory.Exists(photoFolder))
                continue;

            foreach (var path in Directory.EnumerateFiles(photoFolder, "*", SearchOption.TopDirectoryOnly)
                         .Where(path => ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)))
            {
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var image = Image.FromStream(stream, false, false);
                    return Scale(image, 800);
                }
                catch { }
            }
        }

        return null;
    }

    static Bitmap Scale(Image source, int maxEdge)
    {
        var width = source.Width;
        var height = source.Height;
        if (width > maxEdge || height > maxEdge)
        {
            var scale = Math.Min(maxEdge / (float)width, maxEdge / (float)height);
            width = Math.Max(1, (int)(width * scale));
            height = Math.Max(1, (int)(height * scale));
        }

        var bitmap = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.DrawImage(source, 0, 0, width, height);
        return bitmap;
    }

    static List<Album> BuildDemo()
    {
        var id = 1;
        return
        [
            Demo(ref id, "Aurora Flux", "Neon Harbor", 2026, 11, Color.FromArgb(0, 220, 255), Color.FromArgb(90, 20, 160),
                ("Marea Eléctrica", 192), ("Puerto de Cristal", 214), ("Horizonte 4AM", 241), ("Señal Abierta", 168), ("Costa Sintética", 203)),
            Demo(ref id, "Aurora Flux", "Medianoche", 2025, 29, Color.FromArgb(255, 45, 170), Color.FromArgb(40, 0, 80),
                ("Reloj de Neón", 186), ("Calle Violeta", 228), ("Último Tranvía", 175), ("Sombras Útiles", 251)),
            Demo(ref id, "Byte Sirens", "Catedral de Vidrio", 2024, 41, Color.FromArgb(120, 80, 255), Color.FromArgb(0, 40, 70),
                ("Nave Central", 234), ("Coro de Datos", 198), ("Vitral", 221), ("Órgano Láser", 263), ("Cúpula", 187)),
            Demo(ref id, "Cyan Velvet", "Lluvia Láser", 2026, 53, Color.FromArgb(0, 255, 190), Color.FromArgb(0, 80, 140),
                ("Gota 01", 154), ("Reflejo", 209), ("Paraguas de Luz", 198), ("Charco", 176), ("Tormenta Suave", 242)),
            Demo(ref id, "DJ Prisma", "Violeta", 2023, 67, Color.FromArgb(180, 40, 255), Color.FromArgb(255, 0, 140),
                ("Club Prisma", 248), ("Filtro Magenta", 231), ("Bajo Lento", 216), ("Sala B", 194)),
            Demo(ref id, "Electro Luna", "Puerto Cero", 2025, 73, Color.FromArgb(255, 120, 40), Color.FromArgb(120, 0, 80),
                ("Muelle 7", 205), ("Grúa", 188), ("Marea Baja", 223), ("Radio del Muelle", 171), ("Farola", 236)),
            Demo(ref id, "Ion Garden", "Fotón", 2026, 89, Color.FromArgb(180, 255, 40), Color.FromArgb(0, 120, 90),
                ("Invernadero", 199), ("Clorofila", 184), ("Semilla", 162), ("Mediodía", 218)),
            Demo(ref id, "Luna Sintética", "Órbita Rosa", 2024, 97, Color.FromArgb(255, 80, 160), Color.FromArgb(40, 10, 90),
                ("Aterrizaje", 227), ("Anillo", 213), ("Cráter Suave", 191), ("Retorno", 256), ("Bruma", 178)),
            Demo(ref id, "Magenta Club", "Afterglow", 2022, 103, Color.FromArgb(255, 0, 110), Color.FromArgb(40, 0, 40),
                ("Puerta Trasera", 244), ("Pista 2", 268), ("Guardarropa", 183), ("Taxi", 201)),
            Demo(ref id, "Nova Kite", "Señal Verde", 2026, 127, Color.FromArgb(40, 255, 120), Color.FromArgb(0, 60, 80),
                ("Cometa", 190), ("Antena", 207), ("Campo Abierto", 233), ("Eco", 169), ("Rumbo", 222)),
            Demo(ref id, "Quantum Hearts", "Pulso Magnético", 2025, 139, Color.FromArgb(0, 180, 255), Color.FromArgb(255, 0, 180),
                ("Colapso Dulce", 238), ("Par", 214), ("Spin", 196), ("Cámara", 252), ("Entrelazado", 221)),
            Demo(ref id, "Zafiro 9", "Última Frecuencia", 2026, 151, Color.FromArgb(40, 80, 255), Color.FromArgb(180, 255, 255),
                ("Dial", 211), ("Estática Bonita", 185), ("Canal 9", 229), ("Cierre", 246), ("Firma", 173))
        ];
    }

    static Album Demo(ref int id, string artist, string title, int year, int seed, Color from, Color to, params (string Title, int Seconds)[] tracks)
    {
        var list = new List<Track>();
        for (var i = 0; i < tracks.Length; i++)
        {
            list.Add(new Track
            {
                Title = tracks[i].Title,
                Artist = artist,
                AlbumTitle = title,
                Number = i + 1,
                Duration = TimeSpan.FromSeconds(tracks[i].Seconds),
                DemoSeed = seed * 100 + i + 1
            });
        }

        var album = new Album
        {
            Id = id++,
            Artist = artist,
            Title = title,
            Year = year,
            IsDemo = true,
            Cover = PaintCover(artist, title, seed, from, to),
            Tracks = list
        };
        return album;
    }

    static Bitmap PaintCover(string artist, string album, int seed, Color from, Color to)
    {
        const int size = 640;
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var brush = new LinearGradientBrush(new Rectangle(0, 0, size, size), from, to, 28f + seed % 120))
            graphics.FillRectangle(brush, 0, 0, size, size);

        var random = new Random(seed);
        for (var i = 0; i < 7; i++)
        {
            var diameter = random.Next(70, 300);
            var x = random.Next(-30, size - 20);
            var y = random.Next(-30, size - 20);
            if (i % 2 == 0)
            {
                using var fill = new SolidBrush(Color.FromArgb(random.Next(28, 70), Color.White));
                graphics.FillEllipse(fill, x, y, diameter, diameter);
            }
            else
            {
                using var pen = new Pen(Color.FromArgb(150, Color.White), 3f);
                graphics.DrawArc(pen, x, y, diameter, diameter, random.Next(0, 180), random.Next(90, 280));
            }
        }

        using (var scan = new Pen(Color.FromArgb(36, 0, 0, 0), 2f))
        {
            for (var y = 0; y < size; y += 5)
                graphics.DrawLine(scan, 0, y, size, y);
        }

        using var font = CreateFont(168, FontStyle.Bold, GraphicsUnit.Pixel);
        var initials = Monogram(artist);
        var measured = graphics.MeasureString(initials, font);
        using var text = new SolidBrush(Color.FromArgb(235, 255, 255, 255));
        graphics.DrawString(initials, font, text, (size - measured.Width) / 2f, (size - measured.Height) / 2f - 16);

        using var bar = new SolidBrush(Color.FromArgb(150, 4, 2, 12));
        graphics.FillRectangle(bar, 0, size - 92, size, 92);
        using var small = CreateFont(26, FontStyle.Bold, GraphicsUnit.Pixel);
        graphics.DrawString(album.ToUpperInvariant(), small, Brushes.White, 28, size - 64);
        return bitmap;
    }

    static string Monogram(string artist)
    {
        var parts = artist.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && char.IsLetter(parts[0][0]) && char.IsLetter(parts[1][0]))
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        var letters = new string(artist.Where(char.IsLetter).Take(2).ToArray()).ToUpperInvariant();
        return letters.Length > 0 ? letters : "RN";
    }

    static Font CreateFont(float size, FontStyle style, GraphicsUnit unit)
    {
        try
        {
            return new Font("Bahnschrift", size, style, unit);
        }
        catch (ArgumentException)
        {
            return new Font(FontFamily.GenericSansSerif, size, style, unit);
        }
    }

    sealed class Group
    {
        public required string Artist { get; init; }
        public required string Title { get; init; }
        public int Year { get; set; }
        public Image? Cover { get; set; }
        public bool CoverChecked { get; set; }
        public List<Track> Tracks { get; } = [];
    }
}
