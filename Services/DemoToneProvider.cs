using NAudio.Wave;

namespace RockolaNeon.Services;

/// <summary>
/// Short melodic loop used when an album has no audio file on disk.
/// </summary>
sealed class DemoToneProvider : ISampleProvider
{
    static readonly double[] Scale =
    [
        196.00, 220.00, 246.94, 261.63, 293.66, 329.63, 349.23, 392.00, 440.00, 493.88, 523.25
    ];

    readonly double[] _notes;
    readonly int _total;
    int _position;

    public DemoToneProvider(int seed, TimeSpan duration)
    {
        var random = new Random(seed);
        _notes = new double[8];
        for (var i = 0; i < _notes.Length; i++)
            _notes[i] = Scale[random.Next(Scale.Length)];
        _total = Math.Max(1, (int)(WaveFormat.SampleRate * Math.Max(1, duration.TotalSeconds)));
    }

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(44100, 1);

    public TimeSpan Position => TimeSpan.FromSeconds((double)_position / WaveFormat.SampleRate);

    public TimeSpan Length => TimeSpan.FromSeconds((double)_total / WaveFormat.SampleRate);

    public int Read(float[] buffer, int offset, int count)
    {
        var available = Math.Min(count, _total - _position);
        if (available <= 0)
            return 0;

        var rate = WaveFormat.SampleRate;
        for (var i = 0; i < available; i++)
        {
            var sampleIndex = _position + i;
            var time = sampleIndex / (double)rate;
            var note = _notes[(int)(time / 0.38) % _notes.Length];
            var into = sampleIndex % (int)(rate * 0.38);
            var envelope = Math.Min(1d, into / (rate * 0.018));
            var remain = _total - sampleIndex;
            if (remain < rate * 0.35)
                envelope *= remain / (rate * 0.35);
            if (time < 0.02)
                envelope *= time / 0.02;

            var sample = Math.Sin(2 * Math.PI * note * time) * 0.20
                         + Math.Sin(2 * Math.PI * (note * 0.5) * time) * 0.07;
            buffer[offset + i] = (float)(sample * envelope);
        }

        _position += available;
        return available;
    }
}
