namespace Audio;

/// <summary>
/// Everything is calculated at 96 kHz and only brought down to the rate of the file at the end. Distortion makes new high
/// tones, and at a lower rate those would fold back as the harsh, cheap sound of early computers.
/// </summary>
static class Dsp
{
    public const int Rate = 96000;

    /// <summary>Notes are numbered like the keys of a MIDI keyboard: 69 is the A at 440 Hz, and 12 is an octave.</summary>
    public static double Pitch(double note) => 440 * Math.Pow(2, (note - 69) / 12);

    public static double Db(double decibels) => Math.Pow(10, decibels / 20);

    /// <summary>From 0 to 1 without a corner at either end.</summary>
    public static double Smooth(double x)
    {
        x = Math.Clamp(x, 0, 1);
        return x * x * (3 - 2 * x);
    }

    /// <summary>The angle of a tone that slides from one pitch to another.</summary>
    public static double Sweep(double t, double from, double to, double speed) =>
        Math.Tau * (to * t + (from - to) / speed * (1 - Math.Exp(-speed * t)));
}

/// <summary>A tone with its edges rounded off just enough to keep out tones that don't belong (PolyBLEP).</summary>
struct Osc(double phase)
{
    private double _phase = phase - Math.Floor(phase);

    /// <param name="step">Pitch divided by the sample rate.</param>
    public double Saw(double step)
    {
        Advance(step);
        return 2 * _phase - 1 - Edge(_phase, step);
    }

    /// <param name="width">How much of each wave is up. 0.5 is a square, less sounds thinner and more nasal.</param>
    public double Pulse(double step, double width)
    {
        Advance(step);
        double other = _phase + 1 - width;
        if (other >= 1) other -= 1;
        return (_phase < width ? 1 : -1) + Edge(_phase, step) - Edge(other, step) - (2 * width - 1);
    }

    public double Sine(double step)
    {
        Advance(step);
        return Math.Sin(Math.Tau * _phase);
    }

    private void Advance(double step)
    {
        _phase += step;
        if (_phase >= 1) _phase -= 1;
    }

    private static double Edge(double phase, double step)
    {
        if (phase < step)
        {
            double x = phase / step;
            return x + x - x * x - 1;
        }
        if (phase > 1 - step)
        {
            double x = (phase - 1) / step;
            return x * x + x + x + 1;
        }
        return 0;
    }
}

/// <summary>A filter with a resonance, after Andrew Simper's state variable filter. It stays calm when its pitch moves quickly.</summary>
struct Filter
{
    private double _a1, _a2, _a3, _k, _first, _second;

    public static Filter At(double cutoff, double resonance = 0.707)
    {
        var filter = new Filter();
        filter.Tune(cutoff, resonance);
        return filter;
    }

    public void Tune(double cutoff, double resonance)
    {
        double g = Math.Tan(Math.PI * Math.Clamp(cutoff, 10, 0.45 * Dsp.Rate) / Dsp.Rate);
        _k = 1 / resonance;
        _a1 = 1 / (1 + g * (g + _k));
        _a2 = g * _a1;
        _a3 = g * _a2;
    }

    public double Low(double input)
    {
        Run(input, out double low, out _);
        return low;
    }

    /// <summary>The same loudness at the middle for any resonance.</summary>
    public double Band(double input)
    {
        Run(input, out _, out double band);
        return band * _k;
    }

    public double High(double input)
    {
        Run(input, out double low, out double band);
        return input - _k * band - low;
    }

    private void Run(double input, out double low, out double band)
    {
        double difference = input - _second;
        band = _a1 * _first + _a2 * difference;
        low = _second + _a2 * _first + _a3 * difference;
        _first = 2 * band - _first;
        _second = 2 * low - _second;
    }
}

/// <summary>Raises or lowers a part of the sound, like the knobs of a mixing desk. After Robert Bristow-Johnson's cookbook.</summary>
struct Eq
{
    private double _b0, _b1, _b2, _a1, _a2, _x1, _x2, _y1, _y2;

    public static Eq Bell(double pitch, double decibels, double q = 0.8, double rate = Dsp.Rate)
    {
        double a = Math.Pow(10, decibels / 40), w = Math.Tau * pitch / rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return Make(1 + alpha * a, -2 * c, 1 - alpha * a, 1 + alpha / a, -2 * c, 1 - alpha / a);
    }

    public static Eq LowShelf(double pitch, double decibels, double rate = Dsp.Rate) => Shelf(pitch, decibels, -1, rate);
    public static Eq HighShelf(double pitch, double decibels, double rate = Dsp.Rate) => Shelf(pitch, decibels, 1, rate);

    public static Eq LowCut(double pitch, double q = 0.707, double rate = Dsp.Rate)
    {
        double w = Math.Tau * pitch / rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return Make((1 + c) / 2, -1 - c, (1 + c) / 2, 1 + alpha, -2 * c, 1 - alpha);
    }

    public static Eq HighCut(double pitch, double q = 0.707, double rate = Dsp.Rate)
    {
        double w = Math.Tau * pitch / rate, alpha = Math.Sin(w) / (2 * q), c = Math.Cos(w);
        return Make((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + alpha, -2 * c, 1 - alpha);
    }

    public double Run(double x)
    {
        double y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
        (_x2, _x1, _y2, _y1) = (_x1, x, _y1, y);
        return y;
    }

    private static Eq Shelf(double pitch, double decibels, int side, double rate)
    {
        // A high shelf is a low shelf with the pitch scale turned around.
        double a = Math.Pow(10, decibels / 40), w = Math.Tau * pitch / rate, c = -side * Math.Cos(w);
        double root = Math.Sqrt(2 * a) * Math.Sin(w);
        return Make(a * (a + 1 - (a - 1) * c + root), -side * 2 * a * (a - 1 - (a + 1) * c), a * (a + 1 - (a - 1) * c - root),
            a + 1 + (a - 1) * c + root, side * 2 * (a - 1 + (a + 1) * c), a + 1 + (a - 1) * c - root);
    }

    private static Eq Make(double b0, double b1, double b2, double a0, double a1, double a2) =>
        new() { _b0 = b0 / a0, _b1 = b1 / a0, _b2 = b2 / a0, _a1 = a1 / a0, _a2 = a2 / a0 };
}
