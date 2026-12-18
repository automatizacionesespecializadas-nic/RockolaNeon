using RockolaNeon.Models;
using RockolaNeon.Services;

namespace RockolaNeon.Ui;

sealed class SoundIntelligenceControl : UserControl
{
    readonly TextBox _folder = new();
    readonly CheckBox _normalize = new();
    readonly CheckBox _equalize = new();
    readonly Label _count = new();
    readonly Label _estimate = new();
    readonly Label _status = new();
    readonly Label _statistics = new();
    readonly ProgressBar _progress = new();
    readonly Button _start = new();
    readonly Button _cancel = new();
    readonly SoundIntelligenceService _service = new();
    CancellationTokenSource? _cancellation;

    public SoundIntelligenceControl()
    {
        BackColor = Color.Black;
        ForeColor = Color.White;
        AutoScroll = true;
        var heading = MakeLabel("SOUND INTELLIGENCE", 28, 24, 700, 42, 22, Palette.Cyan, true);
        Controls.Add(heading);
        Controls.Add(MakeLabel("ANÁLISIS DE BIBLIOTECA · PERFILES POR ARCHIVO · SIN ALTERAR LOS ORIGINALES",
            30, 70, 1050, 28, 10, Palette.Muted, true));

        Controls.Add(MakeLabel("CARPETA RAÍZ DE AUDIO Y VIDEO", 30, 126, 500, 24, 10, Palette.Muted, true));
        _folder.Bounds = new Rectangle(30, 154, 850, 44);
        _folder.ReadOnly = true;
        _folder.BackColor = Palette.Panel;
        _folder.ForeColor = Color.White;
        _folder.BorderStyle = BorderStyle.FixedSingle;
        _folder.Font = Palette.Body;
        _folder.TabStop = true;
        Controls.Add(_folder);

        var browse = MakeButton("EXAMINAR", Palette.Cyan, 896, 152, 150, 48);
        browse.Click += (_, _) => BrowseFolder();
        Controls.Add(browse);
        var count = MakeButton("CONTAR ARCHIVOS", Palette.Magenta, 1058, 152, 160, 48);
        count.Click += async (_, _) => await RefreshEstimateAsync();
        Controls.Add(count);

        _normalize.Text = "Normalización de volumen";
        _normalize.Checked = true;
        ConfigureCheck(_normalize, 34, 230);
        _equalize.Text = "Ecualización inteligente";
        _equalize.Checked = true;
        ConfigureCheck(_equalize, 440, 230);

        _count.Text = "Archivos detectados: —";
        _estimate.Text = "Tiempo estimado: —";
        StyleInfo(_count, 30, 292, 520, 32, Palette.Cyan);
        StyleInfo(_estimate, 570, 292, 600, 32, Palette.Magenta);

        _start.Text = "INICIAR ANÁLISIS";
        ConfigureButton(_start, Palette.Green, 30, 352, 220, 54);
        _start.Click += async (_, _) => await StartAnalysisAsync();
        Controls.Add(_start);

        _cancel.Text = "CANCELAR";
        ConfigureButton(_cancel, Palette.Magenta, 270, 352, 170, 54);
        _cancel.Enabled = false;
        _cancel.Click += (_, _) => _cancellation?.Cancel();
        Controls.Add(_cancel);

        _progress.Bounds = new Rectangle(30, 430, 1188, 24);
        _progress.Minimum = 0;
        _progress.Maximum = 100;
        Controls.Add(_progress);

        _status.Text = "Selecciona la carpeta y revisa las opciones antes de iniciar.";
        StyleInfo(_status, 30, 470, 1180, 48, Palette.Ink);
        _status.Font = Palette.Body;

        Controls.Add(MakeLabel("RESULTADO DEL ANÁLISIS", 30, 552, 600, 26, 11, Palette.Cyan, true));
        _statistics.Text = "Todavía no se ha ejecutado ningún análisis.";
        _statistics.Bounds = new Rectangle(30, 586, 1188, 112);
        _statistics.BackColor = Palette.Panel;
        _statistics.ForeColor = Palette.Ink;
        _statistics.Font = Palette.Body;
        _statistics.Padding = new Padding(14);
        _statistics.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_statistics);

        Controls.Add(MakeLabel(
            "Nota: se analizan las pistas que Windows Media Foundation pueda decodificar. Los formatos sin códec disponible se contabilizan como omitidos. En videos se analiza únicamente el audio decodificable; no se modifica ni se recodifica el archivo.",
            30, 724, 1180, 62, 9, Palette.Muted, false));

        _folder.Text = MusicLibrary.ResolveFolder();
        HandleCreated += async (_, _) => await RefreshEstimateAsync();
    }

    static Label MakeLabel(string text, int x, int y, int width, int height, float size, Color color, bool bold)
        => new()
        {
            Text = text,
            Bounds = new Rectangle(x, y, width, height),
            ForeColor = color,
            BackColor = Color.Black,
            Font = Palette.FontOf("Bahnschrift", size, bold ? FontStyle.Bold : FontStyle.Regular),
            AutoEllipsis = true
        };

    void StyleInfo(Label label, int x, int y, int width, int height, Color color)
    {
        label.Bounds = new Rectangle(x, y, width, height);
        label.ForeColor = color;
        label.BackColor = Color.Black;
        label.Font = Palette.BodyBold;
        label.AutoEllipsis = true;
        label.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(label);
    }

    void ConfigureCheck(CheckBox check, int x, int y)
    {
        check.Bounds = new Rectangle(x, y, 360, 42);
        check.ForeColor = Palette.Ink;
        check.BackColor = Color.Black;
        check.Font = Palette.BodyBold;
        check.FlatStyle = FlatStyle.Flat;
        check.FlatAppearance.CheckedBackColor = Palette.Card;
        check.TabStop = true;
        Controls.Add(check);
    }

    Button MakeButton(string text, Color color, int x, int y, int width, int height)
    {
        var button = new Button { Text = text };
        ConfigureButton(button, color, x, y, width, height);
        return button;
    }

    void ConfigureButton(Button button, Color color, int x, int y, int width, int height)
    {
        button.Bounds = new Rectangle(x, y, width, height);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 2;
        button.FlatAppearance.BorderColor = color;
        button.BackColor = Color.Black;
        button.ForeColor = color;
        button.Font = Palette.BodyBold;
        button.TabStop = true;
        button.FlatAppearance.MouseOverBackColor = Palette.Card;
        button.GotFocus += (_, _) => button.FlatAppearance.BorderColor = color;
        button.LostFocus += (_, _) => button.FlatAppearance.BorderColor = Palette.Muted;
        if (!Controls.Contains(button)) Controls.Add(button);
    }

    void BrowseFolder()
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Selecciona la carpeta que contiene tus pistas de audio, video y karaoke.",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
            InitialDirectory = Directory.Exists(_folder.Text) ? _folder.Text :
                Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        _folder.Text = dialog.SelectedPath;
        _statistics.Text = "Carpeta cambiada. Ejecuta CONTAR ARCHIVOS para actualizar el inventario.";
        _ = RefreshEstimateAsync();
    }

    async Task RefreshEstimateAsync()
    {
        _status.Text = "Contando archivos en segundo plano…";
        try
        {
            var folder = _folder.Text;
            var inventory = await Task.Run(() =>
            {
                if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("La carpeta seleccionada no existe.");
                var files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories)
                    .Where(IsSupportedExtension).ToArray();
                long bytes = 0;
                foreach (var file in files)
                    try { bytes += new FileInfo(file).Length; } catch { }
                return (Count: files.Length, Bytes: bytes);
            });
            if (IsDisposed || !IsHandleCreated) return;
            _count.Text = $"Archivos detectados: {inventory.Count:N0}";
            var seconds = inventory.Bytes / (2.0 * 1024 * 1024);
            _estimate.Text = $"Tiempo estimado inicial: {FormatDuration(TimeSpan.FromSeconds(seconds))} (aproximado)";
            _status.Text = "Inventario listo. La estimación se ajustará con la velocidad real del análisis.";
        }
        catch (Exception ex)
        {
            if (IsDisposed || !IsHandleCreated) return;
            _count.Text = "Archivos detectados: —";
            _estimate.Text = "Tiempo estimado: —";
            _status.Text = ex.Message;
        }
    }

    static bool IsSupportedExtension(string path)
    {
        var extension = Path.GetExtension(path);
        return new[] { ".mp3", ".wav", ".flac", ".wma", ".aac", ".m4a", ".ogg", ".opus", ".aiff", ".aif", ".ape", ".ac3", ".dts", ".amr",
            ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mpeg", ".mpg", ".ts", ".3gp", ".ogv", ".flv", ".vob", ".m2ts" }
            .Contains(extension, StringComparer.OrdinalIgnoreCase);
    }

    async Task StartAnalysisAsync()
    {
        if (!Directory.Exists(_folder.Text))
        {
            MessageBox.Show(this, "Selecciona una carpeta válida.", "Sound Intelligence",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (!_normalize.Checked && !_equalize.Checked)
        {
            MessageBox.Show(this, "Activa Normalización de volumen o Ecualización inteligente.",
                "Sound Intelligence", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _cancellation = new CancellationTokenSource();
        _start.Enabled = false;
        _cancel.Enabled = true;
        _progress.Value = 0;
        var progress = new Progress<SoundAnalysisProgress>(UpdateProgress);
        try
        {
            _statistics.Text = "Preparando perfiles existentes en segundo plano…";
            await Task.Run(SoundIntelligenceService.Preload);
            _statistics.Text = "Analizando archivos. La reproducción y la interfaz principal permanecen disponibles.";
            var result = await Task.Run(() => _service.AnalyzeFolderAsync(_folder.Text, _normalize.Checked,
                _equalize.Checked, progress, _cancellation.Token), _cancellation.Token);
            _progress.Value = 100;
            _status.Text = "ANÁLISIS FINALIZADO · " + FormatDuration(result.Elapsed);
            _statistics.Text =
                $"Archivos encontrados: {result.Total:N0}\r\n" +
                $"Perfiles analizados o actualizados: {result.Analyzed:N0}\r\n" +
                $"Ya actualizados / no compatibles: {result.Skipped:N0}\r\n" +
                $"Errores de lectura: {result.Failed:N0}\r\n" +
                $"Tiempo real: {FormatDuration(result.Elapsed)}\r\n" +
                $"Tamaño examinado: {result.TotalBytes / (1024.0 * 1024.0):N1} MB\r\n" +
                "Los perfiles se guardaron en SQLite. Los archivos de origen permanecen intactos.";
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Análisis cancelado. Los perfiles completados se conservaron.";
            _statistics.Text = "El proceso se detuvo de forma segura. Puedes reanudarlo; los archivos que ya tienen un perfil vigente se omitirán.";
        }
        catch (Exception ex)
        {
            _status.Text = "No se pudo completar el análisis.";
            _statistics.Text = ex.Message;
        }
        finally
        {
            _cancellation.Dispose();
            _cancellation = null;
            if (!IsDisposed)
            {
                _start.Enabled = true;
                _cancel.Enabled = false;
                _ = RefreshEstimateAsync();
            }
        }
    }

    void UpdateProgress(SoundAnalysisProgress value)
    {
        if (IsDisposed || !IsHandleCreated) return;
        var done = value.Analyzed + value.Skipped + value.Failed;
        _progress.Value = value.Total == 0 ? 0 : Math.Clamp((int)(done * 100.0 / value.Total), 0, 100);
        _status.Text = $"Procesando: {value.CurrentFile} · {done:N0}/{value.Total:N0} · " +
                       $"restante estimado: {FormatDuration(MaxZero(value.EstimatedTotal - value.Elapsed))}";
        _statistics.Text =
            $"Perfiles nuevos/actualizados: {value.Analyzed:N0}\r\n" +
            $"Sin reprocesar / omitidos: {value.Skipped:N0}\r\n" +
            $"Errores: {value.Failed:N0}\r\n" +
            $"Archivos pendientes: {value.Remaining:N0}";
    }

    static TimeSpan MaxZero(TimeSpan value) => value < TimeSpan.Zero ? TimeSpan.Zero : value;

    static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalHours >= 1) return $"{(int)duration.TotalHours} h {duration.Minutes} min";
        if (duration.TotalMinutes >= 1) return $"{duration.Minutes} min {duration.Seconds} s";
        return $"{Math.Max(0, duration.Seconds)} s";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cancellation?.Cancel();
            _cancellation?.Dispose();
        }
        base.Dispose(disposing);
    }
}
