using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class VirtualSearchControl : NeonControl
{
    readonly List<Album> _catalog = [];
    readonly List<(Album Album, Track? Track, string Label, string Detail)> _results = [];
    readonly List<RectangleF> _keyRects = [];
    readonly List<string> _keys = [];
    string _query = "";
    int _keyIndex;
    int _resultIndex;
    bool _resultsFocused;
    RectangleF _closeRect;
    RectangleF _queryRect;
    RectangleF[] _resultRects = [];
    int _firstVisibleResult;
    RectangleF _clearRect;
    RectangleF _backspaceRect;
    RectangleF _spaceRect;
    RectangleF _enterRect;
    RectangleF _cancelRect;
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }
    public event Action? CloseRequested;
    public event Action<Album, int>? TrackChosen;

    static readonly string[][] KeyRows =
    [
        ["1","2","3","4","5","6","7","8","9","0"],
        ["Q","W","E","R","T","Y","U","I","O","P"],
        ["A","S","D","F","G","H","J","K","L","Ñ"],
        ["Z","X","C","V","B","N","M",",",".","-"]
    ];

    public VirtualSearchControl()
    {
        Visible = false;
        foreach (var row in KeyRows)
            _keys.AddRange(row);
        RebuildResults();
    }

    public void SetCatalog(IEnumerable<Album> albums)
    {
        _catalog.Clear();
        _catalog.AddRange(albums);
        RebuildResults();
    }

    public void Open()
    {
        _query = "";
        _keyIndex = 0;
        _resultIndex = 0;
        _resultsFocused = false;
        RebuildResults();
        Visible = true;
        BringToFront();
        Invalidate();
    }

    public bool HandleArrow(Keys key)
    {
        if (!Visible) return false;
        if (key == Keys.Up)
        {
            if (!_resultsFocused && _keyIndex >= _keys.Count)
            {
                // Desde cualquiera de las cinco acciones se vuelve a la última fila del teclado,
                // incluso cuando la búsqueda está vacía y no hay resultados.
                _keyIndex = _keys.Count - 1;
            }
            else if (_resultsFocused)
            {
                _resultIndex = Math.Max(0, _resultIndex - 1);
            }
            else if (_keyIndex < 10)
            {
                // Desde la primera fila se puede subir a los resultados cuando existen.
                if (_results.Count > 0)
                {
                    _resultsFocused = true;
                    _resultIndex = Math.Clamp(_resultIndex, 0, _results.Count - 1);
                }
            }
            else
            {
                _keyIndex = Math.Max(0, _keyIndex - 10);
            }
        }
        else if (key == Keys.Down)
        {
            if (_resultsFocused)
            {
                if (_resultIndex < _results.Count - 1)
                    _resultIndex++;
                else
                {
                    // Al pasar el último resultado se regresa al teclado.
                    _resultsFocused = false;
                    _keyIndex = 0;
                }
            }
            else if (_keyIndex >= _keys.Count)
            {
                if (_results.Count > 0)
                {
                    _resultsFocused = true;
                    _resultIndex = Math.Clamp(_resultIndex, 0, _results.Count - 1);
                }
            }
            else if (_keyIndex / 10 < KeyRows.Length - 1)
            {
                _keyIndex = Math.Min(_keys.Count - 1, _keyIndex + 10);
            }
            else
            {
                _keyIndex = _keys.Count; // Acciones del teclado.
            }
        }
        else if (key == Keys.Left)
        {
            if (_resultsFocused) _resultIndex = Math.Max(0, _resultIndex - 1);
            else if (_keyIndex >= _keys.Count) _keyIndex = Math.Max(_keys.Count, _keyIndex - 1);
            else
            {
                var rowStart = (_keyIndex / 10) * 10;
                _keyIndex = Math.Max(rowStart, _keyIndex - 1);
            }
        }
        else if (key == Keys.Right)
        {
            if (_resultsFocused) _resultIndex = Math.Min(Math.Max(0, _results.Count - 1), _resultIndex + 1);
            else if (_keyIndex >= _keys.Count) _keyIndex = Math.Min(_keys.Count + 4, _keyIndex + 1);
            else
            {
                var rowEnd = Math.Min(_keys.Count - 1, (_keyIndex / 10) * 10 + 9);
                _keyIndex = Math.Min(rowEnd, _keyIndex + 1);
            }
        }
        Invalidate();
        return true;
    }

    public bool Activate()
    {
        if (!Visible) return false;
        if (_resultsFocused)
        {
            ChooseResult();
            return true;
        }

        switch (_keyIndex - _keys.Count)
        {
            case 0: Backspace(); break;
            case 1: Clear(); break;
            case 2: Append(" "); break;
            case 3: ChooseResult(); break;
            case 4: CloseRequested?.Invoke(); break;
            default:
                if (_keyIndex >= 0 && _keyIndex < _keys.Count)
                    Append(_keys[_keyIndex]);
                break;
        }
        return true;
    }

    public void Append(string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        _query += value;
        _resultIndex = 0;
        RebuildResults();
    }

    public void Backspace()
    {
        if (_query.Length == 0) return;
        _query = _query[..^1];
        _resultIndex = 0;
        RebuildResults();
    }

    public void Clear()
    {
        _query = "";
        _resultIndex = 0;
        RebuildResults();
    }

    public bool HandleMouse(Point point)
    {
        if (!Visible) return false;
        if (_closeRect.Contains(point))
        {
            CloseRequested?.Invoke();
            return true;
        }
        if (_clearRect.Contains(point)) { _keyIndex = _keys.Count + 1; Clear(); Invalidate(); return true; }
        if (_backspaceRect.Contains(point)) { _keyIndex = _keys.Count; Backspace(); Invalidate(); return true; }
        if (_spaceRect.Contains(point)) { _keyIndex = _keys.Count + 2; Append(" "); Invalidate(); return true; }
        if (_enterRect.Contains(point)) { _keyIndex = _keys.Count + 3; ChooseResult(); Invalidate(); return true; }
        if (_cancelRect.Contains(point)) { _keyIndex = _keys.Count + 4; CloseRequested?.Invoke(); return true; }
        for (var i = 0; i < _resultRects.Length; i++)
        {
            if (!_resultRects[i].Contains(point)) continue;
            _resultIndex = _firstVisibleResult + i;
            ChooseResult();
            return true;
        }
        for (var i = 0; i < _keyRects.Count; i++)
        {
            if (!_keyRects[i].Contains(point)) continue;
            _keyIndex = i;
            Append(_keys[i]);
            return true;
        }
        return true;
    }

    protected override void OnMouseClick(MouseEventArgs e) => HandleMouse(e.Location);

    void ChooseResult()
    {
        if (_resultIndex < 0 || _resultIndex >= _results.Count) return;
        var item = _results[_resultIndex];
        if (item.Track != null)
            TrackChosen?.Invoke(item.Album, item.Album.Tracks.IndexOf(item.Track));
    }

    void RebuildResults()
    {
        _results.Clear();
        var query = NormalizeSearch(_query.Trim());
        if (query.Length == 0)
        {
            _resultIndex = 0;
            Invalidate();
            return;
        }

        // Detectar primero coincidencias directas de canción/artista.
        // Si hay una sola, mostrar únicamente esa pista: no expandir el resto del disco.
        var matchingTracks = _catalog
            .SelectMany(album => album.Tracks
                .Where(track => NormalizeSearch(track.Title).Contains(query, StringComparison.Ordinal) ||
                    NormalizeSearch(track.Artist).Contains(query, StringComparison.Ordinal))
                .Select(track => (Album: album, Track: track)))
            .ToList();

        if (matchingTracks.Count == 1)
        {
            var match = matchingTracks[0];
            _results.Add((match.Album, match.Track, $"★ {match.Track.Title}",
                $"{match.Track.Artist}  ·  {match.Album.Title}"));
        }
        else
        {
            // Cuando la búsqueda corresponde a un artista o a un álbum,
            // se conserva la expansión de su catálogo completo.
            var artistAlbums = _catalog
                .Where(a => NormalizeSearch(a.Artist).Contains(query, StringComparison.Ordinal))
                .ToList();

            IEnumerable<Album> matchedAlbums;
            if (artistAlbums.Count > 0)
            {
                matchedAlbums = artistAlbums;
            }
            else
            {
                var albumMatches = _catalog
                    .Where(a => NormalizeSearch(a.Title).Contains(query, StringComparison.Ordinal))
                    .ToList();
                matchedAlbums = albumMatches;
            }

            if (matchedAlbums.Any())
            {
                foreach (var album in matchedAlbums)
                    foreach (var track in album.Tracks)
                        _results.Add((album, track, track.Title, $"{track.Artist}  ·  {album.Title}"));
            }
            else
            {
                var matchingAlbums = matchingTracks.Select(item => item.Album)
                    .DistinctBy(album => album.Id)
                    .ToList();

                foreach (var album in matchingAlbums)
                    foreach (var track in album.Tracks)
                    {
                        var directMatch = matchingTracks.Any(item => item.Album.Id == album.Id &&
                            ReferenceEquals(item.Track, track));
                        _results.Add((album, track, directMatch ? $"★ {track.Title}" : track.Title,
                            $"{track.Artist}  ·  {album.Title}"));
                    }
            }
        }

        _results.Sort((a, b) =>
        {
            var byArtist = string.Compare(a.Album.Artist, b.Album.Artist, StringComparison.CurrentCultureIgnoreCase);
            if (byArtist != 0) return byArtist;
            var byAlbum = string.Compare(a.Album.Title, b.Album.Title, StringComparison.CurrentCultureIgnoreCase);
            if (byAlbum != 0) return byAlbum;
            return string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase);
        });
        _resultIndex = Math.Clamp(_resultIndex, 0, Math.Max(0, _results.Count - 1));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Palette.Prepare(g);
        g.Clear(Color.FromArgb(210, 4, 6, 14));
        var panel = new RectangleF(2, 2, Width - 5, Height - 5);
        Palette.FillRound(g, panel, 24, Color.FromArgb(250, 8, 12, 25));
        Palette.GlowRound(g, panel, 24, Palette.Cycle(Phase), 0.9f, true);
        var pad = Math.Max(18, Width * 0.025f);
        var headerH = Math.Max(48, Height * 0.09f);
        using var white = new SolidBrush(Palette.Ink);
        using var muted = new SolidBrush(Palette.Muted);
        using var cyan = new SolidBrush(Palette.Cyan);
        using var magenta = new SolidBrush(Palette.Magenta);
        g.DrawString("BUSCADOR GLOBAL NEON", Palette.Title, cyan, new RectangleF(pad, 12, Width - pad * 2 - 70, headerH - 8));
        _closeRect = new RectangleF(Width - pad - 48, 12, 46, 42);
        Palette.FillRound(g, _closeRect, 12, Color.FromArgb(50, Palette.Magenta));
        g.DrawString("×", Palette.NowTitle, magenta, _closeRect, Palette.Center);

        var queryY = headerH + 8;
        _queryRect = new RectangleF(pad, queryY, Width - pad * 2, 44);
        Palette.FillRound(g, _queryRect, 10, Color.FromArgb(235, 20, 29, 48));
        Palette.GlowRound(g, _queryRect, 10, Palette.Cyan, 0.55f, false);
        g.DrawString(_query.Length == 0 ? "ESCRIBE PARA BUSCAR..." : _query, Palette.BodyBold, white,
            new RectangleF(_queryRect.X + 14, _queryRect.Y + 2, _queryRect.Width - 24, _queryRect.Height - 4), new StringFormat { LineAlignment = StringAlignment.Center });
        _clearRect = RectangleF.Empty;
        _backspaceRect = RectangleF.Empty;

        var keyboardTop = Height * 0.56f;
        var keyboardBottom = Height - pad - 54;
        var keyboardH = keyboardBottom - keyboardTop;
        var keyGap = 7f;
        var rowH = Math.Max(30, (keyboardH - keyGap * 3 - 46) / 4f);
        _keyRects.Clear();
        for (var row = 0; row < KeyRows.Length; row++)
        {
            var keys = KeyRows[row];
            var keyW = Math.Min(68f, (Width - pad * 2 - keyGap * (keys.Length - 1)) / keys.Length);
            var total = keyW * keys.Length + keyGap * (keys.Length - 1);
            var startX = (Width - total) / 2f;
            for (var col = 0; col < keys.Length; col++)
            {
                var index = row * KeyRows[row].Length + col;
                var rect = new RectangleF(startX + col * (keyW + keyGap), keyboardTop + row * (rowH + keyGap), keyW, rowH);
                _keyRects.Add(rect);
                var active = !_resultsFocused && index == _keyIndex;
                Palette.FillRound(g, rect, 8, active ? Color.FromArgb(90, Palette.Cyan) : Color.FromArgb(42, 60, 82, 112));
                Palette.GlowRound(g, rect, 8, active ? Palette.Cyan : Color.FromArgb(100, Palette.Magenta), active ? 0.95f : 0.25f, active);
                g.DrawString(keys[col], Palette.BodyBold, active ? white : cyan, rect, Palette.Center);
            }
        }
        var bottomY = keyboardTop + 4 * (rowH + keyGap);
        var actionGap = 8f;
        var actionWidth = (Width - pad * 2 - actionGap * 4) / 5f;
        _backspaceRect = new RectangleF(pad, bottomY, actionWidth, 40);
        _clearRect = new RectangleF(_backspaceRect.Right + actionGap, bottomY, actionWidth, 40);
        _spaceRect = new RectangleF(_clearRect.Right + actionGap, bottomY, actionWidth, 40);
        _enterRect = new RectangleF(_spaceRect.Right + actionGap, bottomY, actionWidth, 40);
        _cancelRect = new RectangleF(_enterRect.Right + actionGap, bottomY, actionWidth, 40);
        DrawButton(g, _backspaceRect, "BORRAR", Palette.Cyan, !_resultsFocused && _keyIndex == _keys.Count);
        DrawButton(g, _clearRect, "LIMPIAR", Palette.Magenta, !_resultsFocused && _keyIndex == _keys.Count + 1);
        DrawButton(g, _spaceRect, "ESPACIO", Palette.Cyan, !_resultsFocused && _keyIndex == _keys.Count + 2);
        DrawButton(g, _enterRect, "ACEPTAR", Palette.Magenta, !_resultsFocused && _keyIndex == _keys.Count + 3);
        DrawButton(g, _cancelRect, "CANCELAR", Palette.Cyan, !_resultsFocused && _keyIndex == _keys.Count + 4);

        var resultsTop = queryY + 54;
        var resultsBottom = keyboardTop - 10;
        var resultsArea = new RectangleF(pad, resultsTop, Width - pad * 2, resultsBottom - resultsTop);
        Palette.FillRound(g, resultsArea, 12, Color.FromArgb(220, 13, 20, 34));
        const float columnHeaderHeight = 25f;
        var dataTop = resultsArea.Y + 6 + columnHeaderHeight;
        var dataHeight = Math.Max(1, resultsArea.Height - columnHeaderHeight - 12);
        var rowHeight = Math.Max(24, Math.Min(42, dataHeight / 5f));
        var visibleRows = Math.Max(1, (int)(dataHeight / rowHeight));
        _resultRects = new RectangleF[Math.Min(visibleRows, _results.Count)];
        var first = Math.Clamp(_resultIndex - visibleRows + 1, 0, Math.Max(0, _results.Count - visibleRows));
        _firstVisibleResult = first;

        var headerRect = new RectangleF(resultsArea.X + 8, resultsArea.Y + 4, resultsArea.Width - 16, columnHeaderHeight);
        var songX = headerRect.X + 8;
        var albumX = headerRect.X + headerRect.Width * 0.39f;
        var artistX = headerRect.X + headerRect.Width * 0.64f;
        var typeX = headerRect.X + headerRect.Width * 0.84f;
        using (var headerBrush = new SolidBrush(Palette.Cyan))
        {
            g.DrawString("CANCIÓN", Palette.SmallBold, headerBrush,
                new RectangleF(songX, headerRect.Y, headerRect.Width * 0.37f, headerRect.Height), Palette.LeftMiddle);
            g.DrawString("DISCO", Palette.SmallBold, headerBrush,
                new RectangleF(albumX, headerRect.Y, headerRect.Width * 0.23f, headerRect.Height), Palette.LeftMiddle);
            g.DrawString("ARTISTA", Palette.SmallBold, headerBrush,
                new RectangleF(artistX, headerRect.Y, headerRect.Width * 0.19f, headerRect.Height), Palette.LeftMiddle);
            g.DrawString("TIPO", Palette.SmallBold, headerBrush,
                new RectangleF(typeX, headerRect.Y, headerRect.Width * 0.15f, headerRect.Height), Palette.Center);
        }
        using (var linePen = new Pen(Color.FromArgb(125, Palette.Cyan), 1f))
            g.DrawLine(linePen, headerRect.X, headerRect.Bottom, headerRect.Right, headerRect.Bottom);

        for (var i = 0; i < _resultRects.Length; i++)
        {
            var resultIndex = first + i;
            var rect = new RectangleF(resultsArea.X + 8, dataTop + i * rowHeight, resultsArea.Width - 16, rowHeight - 3);
            _resultRects[i] = rect;
            var selected = _resultsFocused && resultIndex == _resultIndex;
            if (selected)
                Palette.GlowRound(g, rect, 7, Palette.Magenta, 0.95f, true);
            var item = _results[resultIndex];
            var songRect = new RectangleF(songX, rect.Y, headerRect.Width * 0.37f, rect.Height);
            var albumRect = new RectangleF(albumX, rect.Y, headerRect.Width * 0.23f, rect.Height);
            var artistRect = new RectangleF(artistX, rect.Y, headerRect.Width * 0.19f, rect.Height);
            var typeRect = new RectangleF(typeX, rect.Y, headerRect.Width * 0.15f, rect.Height);
            var textColor = selected ? Palette.Ink : Palette.Cyan;
            using var textBrush = new SolidBrush(textColor);
            g.DrawString(item.Label, Palette.SmallBold, textBrush, songRect, Palette.LeftMiddle);
            g.DrawString(item.Album.Title, Palette.SmallBold, textBrush, albumRect, Palette.LeftMiddle);
            g.DrawString(item.Track?.Artist ?? item.Album.Artist, Palette.SmallBold, textBrush, artistRect, Palette.LeftMiddle);
            var media = MediaKind(item.Track);
            var mediaColor = media == "KARAOKE" ? Palette.Magenta : media == "VIDEO" ? Palette.Cyan : Palette.Green;
            using var mediaBrush = new SolidBrush(mediaColor);
            g.DrawString(media == "KARAOKE" ? "🎤 KARAOKE" : media == "VIDEO" ? "▶ VIDEO" : "♪ AUDIO",
                Palette.SmallBold, mediaBrush, typeRect, Palette.Center);
        }
        if (_query.Trim().Length == 0)
            g.DrawString("ESCRIBE ARTISTA, ÁLBUM O CANCIÓN", Palette.BodyBold, muted, resultsArea, Palette.Center);
        else if (_results.Count == 0)
            g.DrawString("SIN RESULTADOS", Palette.BodyBold, muted, resultsArea, Palette.Center);
        g.DrawString($"{_results.Count} CANCIONES  ·  ↑↓ RESULTADOS / TECLAS  ·  ENTER SELECCIONAR  ·  ESC CERRAR",
            Palette.Small, muted, new RectangleF(pad, Height - 30, Width - pad * 2, 22), Palette.Center);
    }

    static string MediaKind(Track? track)
    {
        if (track == null) return "AUDIO";
        var path = track.FilePath ?? "";
        var title = track.Title;
        if (path.Contains("karaoke", StringComparison.OrdinalIgnoreCase) ||
            title.Contains("karaoke", StringComparison.OrdinalIgnoreCase))
            return "KARAOKE";
        return track.IsVideo ? "VIDEO" : "AUDIO";
    }

    static string NormalizeSearch(string value)
    {
        var normalized = value.Normalize(System.Text.NormalizationForm.FormD);
        var builder = new System.Text.StringBuilder(normalized.Length);
        foreach (var ch in normalized)
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToUpperInvariant(ch));
        return builder.ToString();
    }

    static void DrawButton(Graphics g, RectangleF rect, string text, Color color, bool active = false)
    {
        Palette.FillRound(g, rect, 9, active ? Color.FromArgb(95, color) : Color.FromArgb(42, color));
        Palette.GlowRound(g, rect, 9, color, active ? 1f : 0.65f, active);
        using var brush = new SolidBrush(active ? Palette.Ink : color);
        g.DrawString(text, Palette.SmallBold, brush, rect, Palette.Center);
    }
}