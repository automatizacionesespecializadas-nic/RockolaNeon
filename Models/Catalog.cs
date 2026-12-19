namespace RockolaNeon.Models;

enum BrowseMode
{
    ByArtist,
    ByAlbum
}

enum FocusZone
{
    Albums,
    Tracks
}

sealed class Track
{
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public required string AlbumTitle { get; init; }
    public int Number { get; set; }
    public TimeSpan Duration { get; set; }
    public string? FilePath { get; init; }
    public int DemoSeed { get; init; }
    public bool IsVideo { get; init; }
    public bool IsDemo => string.IsNullOrEmpty(FilePath);
    public string MediaLabel => IsVideo ? "VIDEO" : "AUDIO";

    public string Clock => Format(Duration);

    public static string Format(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
            time = TimeSpan.Zero;
        return time.TotalHours >= 1
            ? $"{(int)time.TotalHours}:{time.Minutes:00}:{time.Seconds:00}"
            : $"{(int)time.TotalMinutes}:{time.Seconds:00}";
    }
}

sealed class Album
{
    public int Id { get; init; }
    public required string Title { get; init; }
    public required string Artist { get; init; }
    public int Year { get; init; }
    public bool IsDemo { get; init; }
    public Image? Cover { get; set; }
    public List<Track> Tracks { get; init; } = [];

    public string Subtitle => Year > 0
        ? $"{Year}  ·  {Tracks.Count} PISTAS"
        : $"{Tracks.Count} PISTAS";
}

enum PlaybackOrigin
{
    Free,
    Paid
}

sealed class QueueItem
{
    public required Album Album { get; init; }
    public required Track Track { get; init; }
    public PlaybackOrigin Origin { get; set; } = PlaybackOrigin.Paid;
    public bool IsPriority { get; init; }
    public int Cost { get; init; }
    public string Category { get; init; } = "";
    public bool Charged { get; set; }
}

sealed class PlaybackView
{
    public string Title { get; init; } = "Silencio";
    public string Artist { get; init; } = "Elige un álbum y pulsa Enter";
    public Image? Cover { get; init; }
    public TimeSpan Position { get; init; }
    public TimeSpan Duration { get; init; }
    public bool Active { get; init; }
    public bool Paused { get; init; }
    public string Next { get; init; } = "";
    public string NextArtist { get; init; } = "";
    public bool ShowNext { get; init; }
    public int QueueLeft { get; init; }
    public int Credits { get; init; }
    public bool Demo { get; init; }
    public bool IsVideo { get; init; }
    public string Status { get; init; } = "";
    public float Phase { get; init; }
    public float Glow { get; init; }
}

sealed class LibraryLoad
{
    public required List<Album> Albums { get; init; }
    public required string Folder { get; init; }
    public required bool IsDemo { get; init; }
    public int Skipped { get; init; }

    public void DisposeCovers()
    {
        foreach (var album in Albums)
            album.Cover?.Dispose();
    }
}
