namespace Audio;

/// <summary>The settings of a synthesizer, as on the front of an old analog one. Times are in seconds.</summary>
/// <param name="Voices">Copies of the tone that play at once, spread in pitch and from left to right.</param>
/// <param name="Detune">How far the outermost copies are out of tune, in hundredths of a semitone.</param>
/// <param name="Spread">How far apart the copies are, from 0 (all in the middle) to 1.</param>
/// <param name="Saw">Loudness of the bright tone.</param>
/// <param name="Pulse">Loudness of the hollow tone.</param>
/// <param name="Sub">Loudness of a pure tone below the note.</param>
/// <param name="Below">How many octaves below that tone is.</param>
/// <param name="High">Loudness of a second bright tone one octave above.</param>
/// <param name="Cutoff">Tones above this are removed, in Hz.</param>
/// <param name="Sweep">How many octaves the filter opens at the start of a note.</param>
/// <param name="FilterDecay">How long the filter takes to close again.</param>
/// <param name="FilterHold">Which part of the sweep stays while the note is held.</param>
/// <param name="Track">How much the filter follows the pitch of the note, from 0 to 1.</param>
/// <param name="Vibrato">Depth in hundredths of a semitone. It comes in after a moment, as when a person plays.</param>
/// <param name="Glide">Time to slide from the note before.</param>
sealed record Patch(
    int Voices = 1, double Detune = 12, double Spread = 0.8,
    double Saw = 1, double Pulse = 0, double Width = 0.5, double Sub = 0, double Below = 1, double High = 0, double Noise = 0,
    double Attack = 0.004, double Decay = 0.3, double Hold = 0.7, double Release = 0.12,
    double Cutoff = 2000, double Resonance = 0.8, double Sweep = 0, double FilterAttack = 0.002, double FilterDecay = 0.25, double FilterHold = 0, double Track = 0.3,
    double Drive = 0, double Vibrato = 0, double Glide = 0);

static class Synth
{
    // The settings of the voice only change this often, in samples.
    private const int Block = 16;

    /// <param name="start">In samples, like the length.</param>
    /// <param name="from">The note before, to glide from.</param>
    /// <param name="open">Multiplies the cutoff, to let a sound open up over several bars.</param>
    public static void Play(Clip to, Patch p, double start, double length, double note, double velocity = 1, double pan = 0, double? from = null, double open = 1)
    {
        int held = (int)length, count = held + (int)(p.Release * Dsp.Rate);
        // The same note always sounds the same, whatever order the notes are calculated in.
        var random = new Random((int)start * 31 + (int)(note * 977));
        int voices = p.Voices;
        var tones = new Osc[voices];
        var highs = new Osc[voices];
        var pulses = new Osc[voices];
        var ratio = new double[voices];
        var left = new double[voices];
        var right = new double[voices];
        for (int v = 0; v < voices; v++)
        {
            double place = voices == 1 ? 0 : 2.0 * v / (voices - 1) - 1;
            tones[v] = new Osc(random.NextDouble());
            highs[v] = new Osc(random.NextDouble());
            pulses[v] = new Osc(v * 0.37 % 1);
            // Not evenly spaced, otherwise the copies beat against each other in a regular pattern.
            ratio[v] = Math.Pow(2, (Math.Sign(place) * Math.Pow(Math.Abs(place), 1.25) * p.Detune + random.NextDouble() * 2 - 1) / 1200);
            double side = Math.Clamp((v % 2 == 0 ? 1 : -1) * Math.Abs(place) * p.Spread + pan, -1, 1);
            left[v] = Math.Sqrt((1 - side) / 2) * Math.Sqrt(2.0 / voices);
            right[v] = Math.Sqrt((1 + side) / 2) * Math.Sqrt(2.0 / voices);
        }
        var sub = new Osc(0);
        double below = Math.Pow(2, -p.Below);
        Filter l1 = default, l2 = default, r1 = default, r2 = default;
        double pitch = 0, vibratoStart = random.NextDouble(), driveBack = p.Drive > 0 ? 1 / Math.Tanh(p.Drive) : 1;
        double atRelease = Level((double)held / Dsp.Rate);

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / Dsp.Rate;
            if (i % Block == 0)
            {
                double now = note;
                if (from is { } before && p.Glide > 0) now += (before - note) * Math.Exp(-t / p.Glide * 4);
                if (p.Vibrato > 0) now += p.Vibrato / 100 * Dsp.Smooth((t - 0.15) / 0.3) * Math.Sin(Math.Tau * (5.4 * t + vibratoStart));
                pitch = Dsp.Pitch(now) / Dsp.Rate;

                double shape = t < p.FilterAttack ? t / p.FilterAttack : p.FilterHold + (1 - p.FilterHold) * Math.Exp(-(t - p.FilterAttack) / p.FilterDecay * 3);
                double cutoff = p.Cutoff * open * Math.Pow(2, p.Sweep * shape * (0.5 + 0.5 * velocity) + p.Track * (note - 60) / 12);
                cutoff = Math.Min(cutoff, 18000);
                l1.Tune(cutoff, p.Resonance);
                r1.Tune(cutoff, p.Resonance);
                l2.Tune(cutoff, 0.6);
                r2.Tune(cutoff, 0.6);
            }

            double level = i < held ? Level(t) : atRelease * Math.Exp(-(double)(i - held) / Dsp.Rate / p.Release * 5) * (1 - (double)(i - held) / (count - held));
            double sumLeft = 0, sumRight = 0;
            for (int v = 0; v < voices; v++)
            {
                double step = pitch * ratio[v];
                double value = 0;
                if (p.Saw > 0) value += p.Saw * tones[v].Saw(step);
                if (p.Pulse > 0) value += p.Pulse * pulses[v].Pulse(step, p.Width);
                if (p.High > 0) value += p.High * highs[v].Saw(step * 2.003);
                sumLeft += value * left[v];
                sumRight += value * right[v];
            }
            if (p.Noise > 0)
            {
                sumLeft += p.Noise * (random.NextDouble() * 2 - 1);
                sumRight += p.Noise * (random.NextDouble() * 2 - 1);
            }
            sumLeft = l2.Low(l1.Low(sumLeft));
            sumRight = r2.Low(r1.Low(sumRight));
            if (p.Sub > 0)
            {
                double low = p.Sub * sub.Sine(pitch * below);
                sumLeft += low;
                sumRight += low;
            }
            if (p.Drive > 0)
            {
                sumLeft = Math.Tanh(sumLeft * p.Drive) * driveBack;
                sumRight = Math.Tanh(sumRight * p.Drive) * driveBack;
            }
            to.Add((int)start + i, sumLeft * level * velocity, sumRight * level * velocity);
        }

        double Level(double t) => t < p.Attack ? t / p.Attack : p.Hold + (1 - p.Hold) * Math.Exp(-(t - p.Attack) / p.Decay * 3);
    }

    /// <summary>
    /// A bell or an electric piano, made by letting one pure tone shake the pitch of another. A high shake ratio that is
    /// not a whole number rings like metal.
    /// </summary>
    /// <param name="ratio">Pitch of the shaking tone, relative to the note.</param>
    /// <param name="bright">How strongly it shakes at the start.</param>
    public static void Bell(Clip to, double start, double note, double velocity = 1, double pan = 0, double fade = 1.2, double ratio = 3.5, double bright = 2.2, double brightFade = 0.35)
    {
        int count = (int)(fade * 1.6 * Dsp.Rate);
        double pitch = Dsp.Pitch(note);
        for (int side = 0; side < 2; side++)
        {
            // Slightly different on each side, which makes it wide without an effect.
            double tune = side == 0 ? 1.0006 : 0.9994, gain = velocity * Math.Min(1, side == 0 ? 1 - pan : 1 + pan);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Dsp.Rate, angle = Math.Tau * pitch * tune * t;
                double shake = bright * velocity * Math.Exp(-t / brightFade * 3) * Math.Sin(angle * ratio);
                double value = Math.Sin(angle + shake) + 0.25 * Math.Sin(angle * 2.001 + shake * 0.5) * Math.Exp(-t / fade * 5);
                value *= Math.Min(1, t * 700) * Math.Exp(-t / fade * 3) * Math.Min(1, (count - i) / 2000.0) * gain;
                to.Add((int)start + i, side == 0 ? value : 0, side == 0 ? 0 : value);
            }
        }
    }
}
