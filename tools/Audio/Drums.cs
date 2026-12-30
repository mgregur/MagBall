namespace Audio;

/// <summary>Single drum hits. Each is calculated once and then placed on the beat.</summary>
static class Drums
{
    private static double Noise(Random random) => random.NextDouble() * 2 - 1;

    /// <param name="note">The pitch it lands on. It should fit the key, because a kick this deep is also a bass note.</param>
    public static Clip Kick(double note = 33, double length = 0.42, double punch = 1, double drive = 1.7)
    {
        var random = new Random(1);
        double low = Dsp.Pitch(note), at = 0;
        Filter click = Filter.At(3200, 0.8);
        return Clip.Seconds(length + 0.02).Draw(t =>
        {
            // Two falls on top of each other: a very fast one that is heard as a click, and one that is felt as a punch.
            double pitch = low + 170 * punch * Math.Exp(-t * 42) + 1100 * punch * Math.Exp(-t * 330);
            at += pitch / Dsp.Rate;
            double body = Math.Sin(Math.Tau * at) * Math.Pow(Dsp.Smooth(1 - t / length), 0.8) * (0.65 + 0.35 * Math.Exp(-t * 18));
            return Math.Tanh(drive * body + 0.5 * punch * click.Band(Noise(random)) * Math.Exp(-t * 260)) / Math.Tanh(drive);
        }).ToPeak(0.95);
    }

    /// <summary>The big snare of the eighties: a short crack in a huge room, which is suddenly cut off.</summary>
    public static Clip Snare(double note = 55, double room = 0.55, double cut = 0.24, int seed = 2)
    {
        var random = new Random(seed);
        double pitch = Dsp.Pitch(note);
        Filter wide = Filter.At(5200, 0.5), crack = Filter.At(2100, 0.9), low = Filter.At(900);
        Clip dry = Clip.Seconds(0.75).Draw(t =>
        {
            double tone = Math.Sin(Dsp.Sweep(t, pitch * 1.9, pitch, 60)) * Math.Exp(-t * 24) + 0.5 * Math.Sin(Dsp.Sweep(t, pitch * 2.6, pitch * 1.62, 70)) * Math.Exp(-t * 32);
            double noise = Noise(random);
            double rattle = low.High(wide.Band(noise)) * Math.Exp(-t * 17) + 0.9 * crack.Band(noise) * Math.Exp(-t * 55);
            return Math.Tanh(1.5 * (0.75 * tone + 1.7 * rattle)) * Math.Min(1, t * 4000);
        });
        Clip tail = dry.Copy().Through(new Reverb(1.6, 0.7, 7500, 0.004, 220)).Drive(1.6)
            .Shape(t => t < cut ? 1 : Math.Exp(-(t - cut) * 45));
        return dry.Place(tail, 0, room / Math.Max(tail.Peak, 0.01)).ToPeak(0.95);
    }

    public static Clip Clap(int seed = 3)
    {
        var random = new Random(seed);
        Filter body = Filter.At(1350, 1.1), air = Filter.At(2600, 0.6);
        Clip dry = Clip.Seconds(0.5).Draw(t =>
        {
            // Several hands, never quite together.
            double hands = 0;
            foreach (double hand in new[] { 0, 0.0105, 0.0212, 0.033 }) if (t >= hand) hands += Math.Exp(-(t - hand) * (hand > 0.03 ? 24 : 260));
            double noise = Noise(random);
            return (body.Band(noise) * 1.4 + air.Band(noise)) * hands;
        });
        Clip tail = dry.Copy().Through(new Reverb(0.7, 0.4, 6500, 0.006, 400));
        return dry.Place(tail, 0, 0.5).ToPeak(0.9);
    }

    /// <param name="fade">0.05 is a closed hi-hat, 0.4 an open one and 1.8 a crash.</param>
    public static Clip Metal(double fade, double lowest = 7200, double tone = 0.5, int seed = 4)
    {
        // Six squares that fit nowhere together, as in the drum machines of the time, and noise for the air.
        double[] pitches = [205.3, 369.6, 304.4, 522.7, 540, 800];
        var random = new Random(seed);
        var clip = new Clip((int)((fade * 2.2 + 0.03) * Dsp.Rate), false);
        for (int side = 0; side < 2; side++)
        {
            Osc[] squares = [.. pitches.Select(_ => new Osc(random.NextDouble()))];
            Filter first = Filter.At(lowest), second = Filter.At(lowest * 0.9), ring = Filter.At(lowest * 1.35, 1.6);
            float[] to = side == 0 ? clip.Left : clip.Right;
            for (int i = 0; i < to.Length; i++)
            {
                double t = (double)i / Dsp.Rate, metal = 0;
                for (int k = 0; k < 6; k++) metal += squares[k].Pulse(pitches[k] * (side == 0 ? 1.52 : 1.527) / Dsp.Rate, 0.5);
                double value = metal / 6 * tone + Noise(random) * (1 - tone) * 0.8;
                value = second.High(first.High(value)) + 0.4 * ring.Band(value);
                to[i] = (float)(value * Math.Min(1, t * 3000) * (0.8 * Math.Exp(-t / fade * 3) + 0.2 * Math.Exp(-t / fade * 14)) * Math.Min(1, (to.Length - i) / 900.0));
            }
        }
        return clip.ToPeak(0.8);
    }

    public static Clip Tom(double note, int seed = 5)
    {
        var random = new Random(seed);
        double pitch = Dsp.Pitch(note), at = 0;
        Filter skin = Filter.At(1800, 0.7);
        Clip dry = Clip.Seconds(0.9).Draw(t =>
        {
            at += pitch * (1 + 0.75 * Math.Exp(-t * 26)) / Dsp.Rate;
            return Math.Tanh(1.6 * Math.Sin(Math.Tau * at) * Math.Exp(-t * 9)) + 0.45 * skin.Band(Noise(random)) * Math.Exp(-t * 60);
        });
        Clip tail = dry.Copy().Through(new Reverb(1.4, 0.7, 5000, 0.004, 160)).Shape(t => t < 0.3 ? 1 : Math.Exp(-(t - 0.3) * 30));
        return dry.Place(tail, 0, 0.35 / Math.Max(tail.Peak, 0.01)).ToPeak(0.9);
    }

    /// <summary>Air that rises for as long as given and leads into the next part.</summary>
    public static Clip Riser(double seconds, double from = 400, double to = 9000, int seed = 6)
    {
        var random = new Random(seed);
        var clip = Clip.Seconds(seconds);
        for (int side = 0; side < 2; side++)
        {
            var band = new Filter();
            float[] into = side == 0 ? clip.Left : clip.Right;
            for (int i = 0; i < into.Length; i++)
            {
                double x = (double)i / into.Length;
                if (i % 16 == 0) band.Tune(from * Math.Pow(to / from, x), 1.4 + 2 * x);
                into[i] = (float)(band.Band(Noise(random)) * x * x * Math.Min(1, (into.Length - i) / 600.0));
            }
        }
        return clip.ToPeak(0.8);
    }

    /// <summary>A cymbal played backwards.</summary>
    public static Clip Reverse(double seconds)
    {
        Clip clip = Metal(seconds / 2.2, 5200, 0.35, 7);
        Array.Reverse(clip.Left);
        Array.Reverse(clip.Right);
        return clip;
    }

    /// <summary>A deep hit in a large room, for the first beat of a new part.</summary>
    public static Clip Impact(double note = 28, double seconds = 2.6)
    {
        var random = new Random(8);
        Filter air = Filter.At(1400, 0.6);
        Clip dry = Clip.Seconds(seconds).Draw(t => Math.Tanh(2 * Math.Sin(Dsp.Sweep(t, Dsp.Pitch(note) * 3.2, Dsp.Pitch(note), 11)) * Math.Exp(-t * 2.6))
            + 0.6 * air.Low(Noise(random)) * Math.Exp(-t * 14));
        Clip tail = dry.Copy().Through(new Reverb(2.4, 1, 3500, 0.01, 120));
        return dry.Place(tail, 0, 0.6).ToPeak(0.9);
    }
}
