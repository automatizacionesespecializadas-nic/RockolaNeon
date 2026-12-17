using RockolaNeon.Models;

namespace RockolaNeon.Ui;

sealed class VirtualSearchControl : NeonControl
{
    readonly List<Album> _catalog = [];
    readonly List<(Album Album, Track? Track, string Label, string Detail)> _results = [];
    readonly List<RectangleF> _keyRects = [];
    readonly List<string> _keys = [];
    string _query = "";
    int _tab;
    int _keyIndex;
    int _resultIndex;
    bool _resultsFocused;
    RectangleF _closeRect;
    RectangleF _queryRect;
    RectangleF[] _tabRects = [];
    RectangleF[] _resultRects = [];
    int _firstVisibleResult;
    RectangleF _clearRect;
    RectangleF _backspaceRect;
    RectangleF _spaceRect;
    RectangleF _enterRect;
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Phase { get; set; }
    public event Action? CloseRequested;
    public event Action<Album>? AlbumChosen;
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
        _tab = 0;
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
            if (_resultsFocused) _resultsFocused = false;
            else _keyIndex = Math.Max(0, _keyIndex - 10);
        }
        else if (key == Keys.Down)
        {
            if (!_resultsFocused) _resultsFocused = true;
            else _resultIndex = Math.Min(Math.Max(0, _results.Count - 1), _resultIndex + 1);
        }
        else if (key == Keys.Left)
        {
            if (_resultsFocused) _resultIndex = Math.Max(0, _resultIndex - 1);
            else _keyIndex = Math.Max(0, _keyIndex - 1);
        }
        else if (key == Keys.Right)
        {
            if (_resultsFocused) _resultIndex = Math.Min(Math.Max(0, _results.Count - 1), _resultIndex + 1);
            else _keyIndex = Math.Min(Math.Max(0, _keys.Count - 1), _keyIndex + 1);
        }
        Invalidate();
        return true;
    }

    public void NextTab()
    {
        if (!Visible) return;
        _tab = (_tab + 1) % 3;
        _resultIndex = 0;
        RebuildResults();
    }

    public bool Activate()
    {
        if (!Visible) return false;
        if (_resultsFocused)
        {
            ChooseResult();
            return true;
        }
        if (_keyIndex >= 0 && _keyIndex < _keys.Count)
            Append(_keys[_keyIndex]);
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
        for (var i = 0; i < _tabRects.Length; i++)
        {
            if (!_tabRects[i].Contains(point)) continue;
            _tab = i;
            _resultIndex = 0;
            RebuildResults();
            return true;
        }
        if (_clearRect.Contains(point)) { Clear(); return true; }
        if (_backspaceRect.Contains(point)) { Backspace(); return true; }
        if (_spaceRect.Contains(point)) { Append(" "); return true; }
        if (_enterRect.Contains(point)) { ChooseResult(); return true; }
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
        if (item.Track == null) AlbumChosen?.Invoke(item.Album);
        else TrackChosen?.Invoke(item.Album, item.Album.Tracks.IndexOf(item.Track));
    }

    void RebuildResults()
    {
        _results.Clear();
        var q = NormalizeSearch(_query);
        if (_tab == 0)
        {
            foreach (var group in _catalog
                .Where(a => q.Length == 0 || NormalizeSearch(a.Artist).Contains(q, StringComparison.Ordinal))
                .GroupBy(a => a.Artist, StringComparer.CurrentCultureIgnoreCase)
                .OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
            {
                var album = group.First();
                _results.Add((album, null, group.Key, $"{group.Count()} DISCOS"));
            }
        }
        else if (_tab == 1)
        {
            foreach (var album in _catalog.Where(a => q.Length == 0 ||
                NormalizeSearch(a.Title).Contains(q, StringComparison.Ordinal) ||
                NormalizeSearch(a.Artist).Contains(q, StringComparison.Ordinal))
                .OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase))
                _results.Add((album, null, album.Title, album.Artist));
        }
        else
        {
            foreach (var album in _catalog)
                foreach (var track in album.Tracks)
                    if (q.Length == 0 || NormalizeSearch(track.Title).Contains(q, StringComparison.Ordinal) ||
                        NormalizeSearch(track.Artist).Contains(q, StringComparison.Ordinal) ||
                        NormalizeSearch(album.Title).Contains(q, StringComparison.Ordinal))
                        _results.Add((album, track, track.Title, $"{track.Artist}  ·  {album.Title}"));
            _results.Sort((a,b) => string.Compare(a.Label,b.Label,StringComparison.CurrentCultureIgnoreCase));
        }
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
        g.DrawString("BUSCADOR NEON", Palette.Title, cyan, new RectangleF(pad, 12, Width - pad * 2 - 70, headerH - 8));
        _closeRect = new RectangleF(Width - pad - 48, 12, 46, 42);
        Palette.FillRound(g, _closeRect, 12, Color.FromArgb(50, Palette.Magenta));
        g.DrawString("×", Palette.NowTitle, magenta, _closeRect, Palette.Center);

        var tabsY = headerH + 8;
        var tabW = (Width - pad * 2) / 3f;
        _tabRects = new RectangleF[3];
        string[] tabs = ["ARTISTAS", "DISCOS", "CANCIONES"];
        for (var i = 0; i < 3; i++)
        {
            _tabRects[i] = new RectangleF(pad + i * tabW, tabsY, tabW - 8, 38);
            var selected = i == _tab;
            Palette.FillRound(g, _tabRects[i], 10, selected ? Color.FromArgb(58, Palette.Cyan) : Color.FromArgb(24, 255,255,255));
            if (selected) Palette.GlowRound(g, _tabRects[i], 10, Palette.Cyan, 0.8f, true);
            g.DrawString(tabs[i], Palette.SmallBold, selected ? cyan : muted, _tabRects[i], Palette.Center);
        }

        var queryY = tabsY + 48;
        _queryRect = new RectangleF(pad, queryY, Width - pad * 2 - 110, 44);
        Palette.FillRound(g, _queryRect, 10, Color.FromArgb(235, 20, 29, 48));
        Palette.GlowRound(g, _queryRect, 10, Palette.Cyan, 0.55f, false);
        g.DrawString(_query.Length == 0 ? "ESCRIBE PARA BUSCAR..." : _query, Palette.BodyBold, white,
            new RectangleF(_queryRect.X + 14, _queryRect.Y + 2, _queryRect.Width - 24, _queryRect.Height - 4), new StringFormat { LineAlignment = StringAlignment.Center });
        _clearRect = new RectangleF(_queryRect.Right + 8, queryY, 48, 44);
        _backspaceRect = new RectangleF(_clearRect.Right + 6, queryY, 48, 44);
        DrawButton(g, _clearRect, "CLR", Palette.Magenta);
        DrawButton(g, _backspaceRect, "⌫", Palette.Cyan);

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
        _spaceRect = new RectangleF(Width * 0.28f, bottomY, Width * 0.34f, 40);
        _enterRect = new RectangleF(_spaceRect.Right + 10, bottomY, Width * 0.22f, 40);
        DrawButton(g, _spaceRect, "ESPACIO", Palette.Cyan);
        DrawButton(g, _enterRect, "ABRIR", Palette.Magenta);

        var resultsTop = queryY + 54;
        var resultsBottom = keyboardTop - 10;
        var resultsArea = new RectangleF(pad, resultsTop, Width - pad * 2, resultsBottom - resultsTop);
        Palette.FillRound(g, resultsArea, 12, Color.FromArgb(220, 13, 20, 34));
        var rowHeight = Math.Max(30, Math.Min(46, (resultsArea.Height - 12) / 5f));
        var visibleRows = Math.Max(1, (int)((resultsArea.Height - 12) / rowHeight));
        _resultRects = new RectangleF[Math.Min(visibleRows, _results.Count)];
        var first = Math.Clamp(_resultIndex - visibleRows + 1, 0, Math.Max(0, _results.Count - visibleRows));
        _firstVisibleResult = first;
        for (var i = 0; i < _resultRects.Length; i++)
        {
            var resultIndex = first + i;
            var rect = new RectangleF(resultsArea.X + 8, resultsArea.Y + 6 + i * rowHeight, resultsArea.Width - 16, rowHeight - 3);
            _resultRects[i] = rect;
            var selected = _resultsFocused && resultIndex == _resultIndex;
            if (selected) Palette.FillRound(g, rect, 7, Color.FromArgb(62, Palette.Magenta));
            var item = _results[resultIndex];
            g.DrawString(item.Label, Palette.BodyBold, selected ? white : cyan,
                new RectangleF(rect.X + 12, rect.Y, rect.Width * 0.58f, rect.Height), Palette.LeftMiddle);
            g.DrawString(item.Detail, Palette.Small, muted,
                new RectangleF(rect.X + rect.Width * 0.61f, rect.Y, rect.Width * 0.37f, rect.Height), new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter });
        }
        if (_results.Count == 0)
            g.DrawString("SIN RESULTADOS", Palette.BodyBold, muted, resultsArea, Palette.Center);
        g.DrawString($"{_results.Count} RESULTADOS  ·  ↑↓ RESULTADOS / TECLAS  ·  ENTER SELECCIONAR  ·  ESC CERRAR",
            Palette.Small, muted, new RectangleF(pad, Height - 30, Width - pad * 2, 22), Palette.Center);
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

    static void DrawButton(Graphics g, RectangleF rect, string text, Color color)
    {
        Palette.FillRound(g, rect, 9, Color.FromArgb(42, color));
        Palette.GlowRound(g, rect, 9, color, 0.65f, false);
        using var brush = new SolidBrush(color);
        g.DrawString(text, Palette.SmallBold, brush, rect, Palette.Center);
    }
}