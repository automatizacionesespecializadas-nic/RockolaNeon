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

    static List<Album> Scan(string root, ref int skipped, IProgress<LibraryScanProgress>? progress = null)
    {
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

        foreach (var file in Directory.EnumerateFiles(root, "*", options))
        {
            var extension = Path.GetExtension(file);
            if (AudioExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) ||
                VideoExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                mediaFiles.Add(file);

            if (mediaFiles.Count % 250 == 0 && mediaFiles.Count > 0)
                progress?.Report(new LibraryScanProgress(mediaFiles.Count, 0, skipped, "Buscando archivos"));
        }

        progress?.Report(new LibraryScanProgress(mediaFiles.Count, 0, skipped, "Procesando etiquetas"));

        // Leer etiquetas en paralelo: cada archivo abre su propia instancia TagLib.
        // La agregación posterior sigue siendo secuencial para conservar el orden.
        var uniquePaths = mediaFiles.Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        skipped += mediaFiles.Count - uniquePaths.Length;
        var entries = new ScanEntry?[uniquePaths.Length];
        var coverLocks = new System.Collections.Concurrent.ConcurrentDictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        var embeddedCoverFound = new System.Collections.Concurrent.ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var processed = 0;
        var skippedBeforeParallel = skipped;
        var skippedInParallel = 0;

        // TagLib mantiene lectores nativos/sincronizados por formato; una concurrencia
        // alta puede bloquear todos los trabajadores en bibliotecas mixtas. Dos lectores
        // mantienen el escaneo fluido sin saturar disco ni decodificadores.
        Parallel.For(0, uniquePaths.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 2 },
            index =>
            {
                try
                {
                    entries[index] = ReadFile(root, uniquePaths[index], coverLocks, embeddedCoverFound);
                }
                catch
                {
                    Interlocked.Increment(ref skippedInParallel);
                }

                var count = Interlocked.Increment(ref processed);
                if (count % 25 == 0 || count == uniquePaths.Length)
                    progress?.Report(new LibraryScanProgress(uniquePaths.Length, count,
                        skippedBeforeParallel + Volatile.Read(ref skippedInParallel), "Procesando etiquetas"));
            });

        skipped = skippedBeforeParallel + Volatile.Read(ref skippedInParallel);
        foreach (var entry in entries)
        {
            if (entry != null)
                AddFile(root, entry, groups);
        }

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

        return albums;
    }

    sealed record ScanEntry(
        string Path, string Title, string Artist, string Album, int Number, int Year,
        TimeSpan Duration, byte[]? Picture, bool IsVideo);

    static ScanEntry ReadFile(string root, string path,
        System.Collections.Concurrent.ConcurrentDictionary<string, object> coverLocks,
        System.Collections.Concurrent.ConcurrentDictionary<string, byte> embeddedCoverFound)
    {
        var title = Path.GetFileNameWithoutExtension(path);
        var artist = "";
        var album = "";
        var number = 0;
        var year = 0;
        var duration = TimeSpan.Zero;
        byte[]? picture = null;
        var isVideo = VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        var directory = Path.GetDirectoryName(path) ?? root;
        var hierarchy = ResolveArtistAlbum(root, directory);
        var coverKey = !string.IsNullOrWhiteSpace(hierarchy.Artist) && !string.IsNullOrWhiteSpace(hierarchy.Album)
            ? hierarchy.Artist + "\u001f" + hierarchy.Album
            : directory;

        try
        {
            using var tags = TagLib.File.Create(path);
            if (!string.IsNullOrWhiteSpace(tags.Tag.Title))
                title = tags.Tag.Title.Trim();
            if (tags.Tag.Performers is { Length: > 0 })
                artist = string.Join(", ", tags.Tag.Performers.Where(p => !string.IsNullOrWhiteSpace(p))).Trim();
            if (!string.IsNullOrWhiteSpace(tags.Tag.Album))
                album = tags.Tag.Album.Trim();
            if (tags.Tag.Track > 0)
                number = (int)tags.Tag.Track;
            if (tags.Tag.Year > 0)
                year = (int)tags.Tag.Year;
            if (tags.Properties.Duration > TimeSpan.Zero)
                duration = tags.Properties.Duration;

            if (!isVideo && !embeddedCoverFound.ContainsKey(coverKey))
            {
                // Serializar solo la búsqueda de portada del mismo álbum.
                var coverLock = coverLocks.GetOrAdd(coverKey, static _ => new object());
                lock (coverLock)
                {
                    if (!embeddedCoverFound.ContainsKey(coverKey) &&
                        tags.Tag.Pictures is { Length: > 0 } pictures)
                    {
                        picture = pictures[0].Data.Data?.ToArray();
                        if (picture is { Length: > 0 })
                            embeddedCoverFound.TryAdd(coverKey, 0);
                    }
                }
            }
        }
        catch
        {
            // Algunos contenedores no exponen etiquetas compatibles; el archivo sigue en el catálogo.
        }

        return new ScanEntry(path, title, artist, album, number, year, duration, picture, isVideo);
    }

    static void AddFile(string root, ScanEntry entry, Dictionary<string, Group> groups)
    {
        var path = entry.Path;
        var artist = entry.Artist;
        var album = entry.Album;
        var year = entry.Year;
        var directory = Path.GetDirectoryName(path) ?? root;
        var hierarchy = ResolveArtistAlbum(root, directory);
        var albumDirectory = hierarchy.AlbumDirectory;

        if (!string.IsNullOrWhiteSpace(hierarchy.Artist))
            artist = hierarchy.Artist;
        else if (string.IsNullOrWhiteSpace(artist))
            artist = "Artista desconocido";

        if (!string.IsNullOrWhiteSpace(hierarchy.Album))
            album = hierarchy.Album;
        else if (string.IsNullOrWhiteSpace(album))
            album = "Sencillos";

        artist = artist.Trim().ToUpperInvariant();
        album = album.Trim().ToUpperInvariant();
        var title = entry.Title.Trim().ToUpperInvariant();

        var key = artist + "\u001f" + album;
        if (!groups.TryGetValue(key, out var group))
        {
            group = new Group { Artist = artist, Title = album, Year = year };
            groups.Add(key, group);
        }

        if (group.Year == 0 && year > 0)
            group.Year = year;
        if (!group.CoverChecked)
        {
            group.Cover = LoadFolderCover(albumDirectory);
            group.CoverChecked = true;
        }
        group.Cover ??= FromBytes(entry.Picture);
        group.Tracks.Add(new Track
        {
            Title = title,
            Artist = artist,
            AlbumTitle = album,
            Number = entry.Number,
            Duration = entry.Duration,
            FilePath = path,
            IsVideo = entry.IsVideo,
            DemoSeed = path.GetHashCode()
        });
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

    static Image? FromBytes(byte[]? data)
    {
        if (data == null || data.Length < 32)
            return null;
        try
        {
            using var stream = new MemoryStream(data);
            using var image = Image.FromStream(stream, false, false);
            return Scale(image, 800);
        }
        catch
        {
            return null;
        }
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
