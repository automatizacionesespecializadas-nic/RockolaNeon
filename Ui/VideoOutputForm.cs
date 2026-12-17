using LibVLCSharp.Shared;
using LibVLCSharp.WinForms;

namespace RockolaNeon.Ui;

sealed class VideoOutputForm : Form
{
    readonly VideoView _videoView;

    public VideoOutputForm(MediaPlayer mediaPlayer)
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Black;
        KeyPreview = false;

        _videoView = new VideoView
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            MediaPlayer = mediaPlayer
        };
        Controls.Add(_videoView);
    }

    protected override bool ShowWithoutActivation => true;

    public void ShowOnScreen(Screen screen)
    {
        Bounds = screen.Bounds;
        if (!Visible)
            Show();
        BringToFront();
        Activate();
    }

    public void DetachMediaPlayer()
    {
        _videoView.MediaPlayer = null;
    }
}
