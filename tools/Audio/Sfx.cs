namespace Audio;

/// <summary>
/// The sound effects. Most are layers of three things: a short hit that is felt, a noise that says what it is, and a
/// note. The game shifts the notes to the chord of the music, so they only use octaves, fifths and ninths, which fit
/// into minor and major chords alike.
/// </summary>
static class Sfx
{
    private const int FileRate = 48000;

    private static readonly (string Name, double Loudness, Func<Clip> Make)[] All =
    [
        ("grab", -15.5, Grab), ("grab-note", -18, GrabNote), ("release", -24, Release), ("repel", -13, Repel),
        ("wall", -14, Wall), ("glass", -11, Glass), ("coin", -16, Coin), ("pickup", -14, Pickup), ("portal", -14, Portal),
        ("miss", -21, Miss), ("ignite", -14, Ignite), ("nitro", -17, Nitro), ("lost", -9, Lost), ("finish", -10, Finish),
        ("bronze", -14, () => Medal(2)), ("silver", -13, () => Medal(3)), ("gold", -12, () => Medal(5)), ("button", -24, Button),
    ];

    public static void Save(string folder, string wanted, string? preview)
    {
        foreach ((string name, double loudness, Func<Clip> make) in All.Where(s => s.Name.Contains(wanted)))
        {
            Clip clip = make();
            if (!clip.Loops) clip.Shape(t => Math.Min(1, (clip.Length / (double)Dsp.Rate - t) / 0.03));
            clip.Gain(Dsp.Db(loudness - Loudness.Loudest(clip)));
            if (clip.Peak > 0.85) clip.Drive(0.8 + clip.Peak).ToPeak(0.85);
            float[][] sound = clip.At(FileRate);
            byte[] bytes = Qoa.Encode(sound, FileRate);
            File.WriteAllBytes(Path.Combine(folder, name + ".qoa"), bytes);
            if (preview is not null) Wav.Write(Path.Combine(preview, name + ".wav"), sound, FileRate);
            Console.WriteLine($"{name}: {sound[0].Length / (double)FileRate:0.00} s, {bytes.Length / 1024.0:0} KB, {Loudness.Loudest(clip):0.0} LUFS, peak {clip.Peak:0.00}");
        }
    }

    private static double Noise(Random random) => random.NextDouble() * 2 - 1;

    /// <summary>A magnet that snaps on: a thump, a hard metal click and a trace of current.</summary>
    private static Clip Grab()
    {
        var random = new Random(11);
        Filter click = Filter.At(3600, 1.2), spark = Filter.At(6500, 0.8);
        Clip clip = Clip.Seconds(0.3)
            .Draw(t => Math.Tanh(2.2 * Math.Sin(Dsp.Sweep(t, 250, 64, 55)) * Math.Exp(-t * 24)) * 0.9)
            .Draw(t => 1.9 * click.Band(Noise(random)) * (Math.Exp(-t * 330) + (t > 0.017 ? 0.6 * Math.Exp(-(t - 0.017) * 260) : 0)))
            .Draw(t => 0.22 * spark.Band(Noise(random)) * (Math.Sin(Math.Tau * 118 * t) > 0.6 ? 1 : 0.1) * Math.Exp(-t * 22));
        foreach ((double pitch, double pan) in new[] { (1180.0, -0.4), (1873, 0.4), (2911, 0) })
            clip.Draw(t => 0.13 * Math.Sin(Math.Tau * pitch * t) * Math.Exp(-t * 48), 0, pan);
        return clip.Through(new Reverb(0.4, 0.25, 7000, 0.003, 300), 0.18, 1);
    }

    /// <summary>The note on top of the snap. It is a separate sound, because shifting the thump as well would take its weight away.</summary>
    private static Clip GrabNote()
    {
        var pluck = new Patch(Voices: 4, Detune: 9, Spread: 0.9, Pulse: 0.5, Width: 0.35, Attack: 0.002, Decay: 0.3, Hold: 0, Release: 0.1, Cutoff: 800, Resonance: 1.3, Sweep: 2.9, FilterDecay: 0.14);
        Clip clip = Clip.Seconds(1.1);
        Synth.Play(clip, pluck, 0, 0.35 * Dsp.Rate, 69, 0.8);
        Synth.Bell(clip, 0, 81, 0.28, 0, 0.6, 2, 1.6);
        return clip.Through(new PingPong(0.13 * Dsp.Rate, 0.35, 4000), 0.3, 1).Through(new Reverb(1.1, 0.6, 6000, 0.012), 0.2, 1);
    }

    /// <summary>Lets go: air that falls away. Quiet, because it happens as often as the grab.</summary>
    private static Clip Release()
    {
        var random = new Random(12);
        var air = new Filter();
        int count = 0;
        return Clip.Seconds(0.32)
            .Draw(t =>
            {
                if (count++ % 16 == 0) air.Tune(700 + 4200 * Math.Exp(-t * 16), 1.3);
                return air.Band(Noise(random)) * Math.Min(1, t * 260) * Math.Exp(-t * 20);
            })
            .Draw(t => 0.4 * Math.Sin(Dsp.Sweep(t, 760, 250, 18)) * Math.Min(1, t * 500) * Math.Exp(-t * 26))
            .Through(new Reverb(0.5, 0.3, 6000, 0.004), 0.25, 1);
    }

    /// <summary>A push: a wave of bass that opens up as it leaves.</summary>
    private static Clip Repel()
    {
        var random = new Random(13);
        var growl = new Patch(Voices: 4, Detune: 22, Spread: 1, Pulse: 0.6, Attack: 0.006, Decay: 0.4, Hold: 0.3, Release: 0.15, Cutoff: 260, Resonance: 1.8, Sweep: 3.2, FilterAttack: 0.09, FilterDecay: 0.3, Drive: 2.2);
        var wind = new Filter();
        int count = 0;
        Clip clip = Clip.Seconds(0.75).Draw(t => 1.1 * Math.Tanh(1.8 * Math.Sin(Dsp.Sweep(t, 175, 46, 16)) * Math.Exp(-t * 8)));
        Synth.Play(clip, growl, 0, 0.26 * Dsp.Rate, 40, 0.5);
        clip.Draw(t =>
        {
            if (count++ % 16 == 0) wind.Tune(400 + 2600 * Dsp.Smooth(t / 0.16), 0.9);
            return 0.8 * wind.Band(Noise(random)) * Dsp.Smooth(t / 0.05) * Math.Exp(-t * 11);
        });
        return clip.Through(new Reverb(0.8, 0.5, 4500, 0.01, 200), 0.2, 1);
    }

    private static Clip Wall()
    {
        var random = new Random(14);
        Filter knock = Filter.At(2100, 0.8);
        Clip clip = Clip.Seconds(0.45)
            .Draw(t => Math.Tanh(2.4 * Math.Sin(Dsp.Sweep(t, 330, 74, 48)) * Math.Exp(-t * 19)))
            .Draw(t => 2.3 * knock.Low(Noise(random)) * Math.Exp(-t * 70));
        // The ring of a steel plate, whose tones are not multiples of each other.
        (double Pitch, double Fade, double Pan)[] rings = [(327, 20, 0), (741, 26, -0.5), (1193, 32, 0.5), (1967, 44, -0.2), (2844, 60, 0.3)];
        foreach (var ring in rings) clip.Draw(t => 0.17 * Math.Sin(Math.Tau * ring.Pitch * t) * Math.Exp(-t * ring.Fade), 0, ring.Pan);
        return clip.Through(new Reverb(0.7, 0.45, 5000, 0.006, 250), 0.22, 1);
    }

    /// <summary>A crack, a boom behind it, and splinters that fall to all sides.</summary>
    private static Clip Glass()
    {
        var random = new Random(15);
        Filter crack = Filter.At(2400), body = Filter.At(900, 0.7);
        Clip clip = Clip.Seconds(1.7)
            .Draw(t => 1.5 * crack.High(Noise(random)) * (Math.Exp(-t * 38) + (t > 0.03 ? 0.5 * Math.Exp(-(t - 0.03) * 30) : 0)))
            .Draw(t => 1.2 * Math.Tanh(2 * Math.Sin(Dsp.Sweep(t, 210, 48, 18)) * Math.Exp(-t * 9)) + body.Band(Noise(random)) * Math.Exp(-t * 24));
        for (int i = 0; i < 70; i++)
        {
            double start = Math.Pow(random.NextDouble(), 1.8) * 0.75, pitch = 1900 * Math.Pow(2, random.NextDouble() * 2.3), fade = 18 + random.NextDouble() * 40;
            double volume = 0.05 + 0.13 * random.NextDouble() * (1 - start), other = pitch * (1.4 + random.NextDouble() * 0.7);
            clip.Draw(t => volume * (Math.Sin(Math.Tau * pitch * t) + 0.6 * Math.Sin(Math.Tau * other * t)) * Math.Min(1, t * 4000) * Math.Exp(-t * fade), start, random.NextDouble() * 1.8 - 0.9);
        }
        return clip.Through(new Reverb(1.5, 0.8, 9000, 0.01, 250), 0.28, 1);
    }

    /// <summary>Two bells an octave apart. The game plays every coin of a run one note higher.</summary>
    private static Clip Coin()
    {
        Clip clip = Clip.Seconds(1.2);
        Synth.Bell(clip, 0, 81, 0.75, -0.25, 0.35, 3, 1.8, 0.1);
        Synth.Bell(clip, 0.062 * Dsp.Rate, 93, 0.9, 0.25, 0.75, 2, 1.7, 0.2);
        Synth.Bell(clip, 0.124 * Dsp.Rate, 105, 0.22, 0, 0.5, 2, 1);
        return clip.Through(new PingPong(0.11 * Dsp.Rate, 0.3, 7000), 0.22, 1).Through(new Reverb(1.2, 0.6, 9000, 0.01), 0.18, 1);
    }

    /// <summary>A tank that fills up: pressure rises and ends in a power chord.</summary>
    private static Clip Pickup()
    {
        var random = new Random(16);
        var synth = new Patch(Voices: 5, Detune: 14, Spread: 1, Pulse: 0.3, Attack: 0.003, Decay: 0.3, Hold: 0.35, Release: 0.3, Cutoff: 1500, Resonance: 1, Sweep: 1.6, FilterDecay: 0.25);
        var gas = new Filter();
        int count = 0;
        Clip clip = Clip.Seconds(1.0);
        (double Start, double Key, double Volume)[] notes = [(0, 57, 0.5), (0.055, 64, 0.5), (0.11, 69, 0.55), (0.165, 57, 0.45), (0.165, 64, 0.45), (0.165, 69, 0.5), (0.165, 81, 0.35)];
        foreach (var note in notes) Synth.Play(clip, synth, note.Start * Dsp.Rate, (note.Start < 0.16 ? 0.05 : 0.2) * Dsp.Rate, note.Key, note.Volume);
        clip.Draw(t =>
        {
            if (count++ % 16 == 0) gas.Tune(600 * Math.Pow(12, Math.Min(1, t / 0.18)), 2);
            return 0.7 * gas.Band(Noise(random)) * (t < 0.18 ? t / 0.18 : Math.Exp(-(t - 0.18) * 16));
        });
        clip.Draw(t => 0.7 * Math.Sin(Dsp.Sweep(t, 160, 55, 22)) * Math.Exp(-t * 10), 0.165);
        return clip.Through(new Reverb(1.0, 0.6, 7000, 0.01), 0.2, 1);
    }

    /// <summary>In on one side and out on the other: sucked together, a gap, and thrown out higher.</summary>
    private static Clip Portal()
    {
        var random = new Random(17);
        Filter into = default, away = default;
        int first = 0, second = 0;
        Clip clip = Clip.Seconds(1.2);
        clip.Draw(t =>
        {
            if (t > 0.09) return 0;
            if (first++ % 16 == 0) into.Tune(5000 * Math.Pow(0.08, t / 0.09), 1.6);
            return 1.2 * into.Band(Noise(random)) * t / 0.09 + 0.6 * Math.Sin(Dsp.Sweep(t, 1300, 120, 30)) * (1 - t / 0.09);
        }, 0, -0.6);
        clip.Draw(t =>
        {
            if (second++ % 16 == 0) away.Tune(500 + 6000 * (1 - Math.Exp(-t * 9)), 1.5);
            return away.Band(Noise(random)) * Math.Exp(-t * 10) + 0.9 * Math.Tanh(1.6 * Math.Sin(Dsp.Sweep(t, 190, 52, 20)) * Math.Exp(-t * 11));
        }, 0.1, 0.35);
        // Two tones that shake each other faster and faster belong to neither side.
        clip.Draw(t => 0.42 * Math.Sin(Dsp.Sweep(t, 240, 880, 9) + 2.4 * Math.Sin(Dsp.Sweep(t, 12, 74, 6))) * Math.Min(1, t * 150) * Math.Exp(-t * 6.5), 0.1);
        Synth.Bell(clip, 0.16 * Dsp.Rate, 88, 0.3, 0.5, 0.8, 1.41, 2.4);
        return clip.Through(new Chorus(1.4, 0.0026)).Through(new Reverb(1.6, 0.9, 7000, 0.01), 0.35, 0.9);
    }

    /// <summary>The air of a mine that was just missed.</summary>
    private static Clip Miss()
    {
        var random = new Random(18);
        Filter air = default;
        int count = 0;
        return Clip.Seconds(0.45).Draw(t =>
        {
            double near = Math.Exp(-Math.Pow((t - 0.11) / 0.06, 2));
            if (count++ % 16 == 0) air.Tune(500 + 2300 * near, 1.8);
            return air.Band(Noise(random)) * near + 0.25 * near * Math.Sin(Dsp.Sweep(t, 310, 170, 12));
        }).Through(new Reverb(0.6, 0.4, 6000, 0.004), 0.25, 1);
    }

    private static Clip Ignite()
    {
        var random = new Random(19);
        Filter blast = default;
        int count = 0;
        return Clip.Seconds(0.8)
            .Draw(t =>
            {
                if (count++ % 16 == 0) blast.Tune(260 + 3800 * Math.Exp(-t * 9), 0.8);
                return Math.Tanh(2.6 * blast.Low(Noise(random)) * Math.Min(1, t * 300) * Math.Exp(-t * 6.5));
            })
            .Draw(t => 1.1 * Math.Tanh(2 * Math.Sin(Dsp.Sweep(t, 230, 50, 20)) * Math.Exp(-t * 9)))
            .Through(new Reverb(0.9, 0.6, 5000, 0.008), 0.22, 1);
    }

    /// <summary>A rocket engine that burns for as long as needed. Every tone in it fits a whole number of times into the loop.</summary>
    private static Clip Nitro()
    {
        var random = new Random(20);
        var clip = new Clip(2 * Dsp.Rate, true);
        var hiss = new Clip(2 * Dsp.Rate, true);
        for (int i = 0; i < clip.Length; i++)
        {
            clip.Left[i] = (float)Noise(random);
            clip.Right[i] = clip.Left[i]; // deep tones belong in the middle
            hiss.Left[i] = (float)Noise(random);
            hiss.Right[i] = (float)Noise(random);
        }
        clip.Through(Eq.HighCut(340, 1.4), Eq.HighCut(700), Eq.LowCut(45)).Loud(-20);
        hiss.Through(Eq.LowCut(1400), Eq.Bell(2600, 6, 0.9), Eq.HighCut(7500))
            .Shape(t => 0.72 + 0.28 * Math.Sin(Math.Tau * 27 * t) * Math.Sin(Math.Tau * 4.5 * t)).Loud(-25);
        double[] pitches = [54.5, 55, 55.5, 82, 110.5];
        foreach (double pitch in pitches)
        {
            // Twice around, so that the edges of the first wave are right as well.
            var tone = new Osc(random.NextDouble());
            double pan = random.NextDouble() - 0.5;
            for (int i = 0; i < clip.Length; i++)
            {
                double value = 0.05 * tone.Saw(pitch / Dsp.Rate);
                clip.Left[i] += (float)(value * (1 - pan));
                clip.Right[i] += (float)(value * (1 + pan));
            }
        }
        return clip.Through(Eq.HighCut(1300)).Drive(2.4).Place(hiss, 0, 1.5);
    }

    /// <summary>An explosion that is over quickly, because the next attempt has already begun.</summary>
    private static Clip Lost()
    {
        var random = new Random(21);
        Filter fire = default, left = Filter.At(1500, 0.7);
        int count = 0;
        Clip clip = Clip.Seconds(1.5)
            .Draw(t => 1.3 * Math.Tanh(2.6 * Math.Sin(Dsp.Sweep(t, 190, 34, 9)) * Math.Exp(-t * 4.8)))
            .Draw(t =>
            {
                if (count++ % 16 == 0) fire.Tune(180 + 5200 * Math.Exp(-t * 11), 0.7);
                return 1.2 * Math.Tanh(3 * fire.Low(Noise(random)) * Math.Exp(-t * 5.5));
            });
        // Pieces that hit the ground, and the power going down.
        for (int i = 0; i < 16; i++)
        {
            double start = 0.05 + random.NextDouble() * 0.4, volume = 0.35 * random.NextDouble();
            clip.Draw(t => volume * left.Band(Noise(random)) * Math.Exp(-t * 90), start, random.NextDouble() * 1.6 - 0.8);
        }
        clip.Draw(t => 0.28 * Math.Tanh(3 * Math.Sin(Dsp.Sweep(t, 620, 70, 7))) * Math.Exp(-t * 6));
        return clip.Through(new Reverb(1.5, 0.9, 4000, 0.008, 160), 0.25, 1);
    }

    /// <summary>The ball falls into the ring: a deep hit, a wide open chord and sparks that run upwards.</summary>
    private static Clip Finish()
    {
        var wall = new Patch(Voices: 9, Detune: 20, Spread: 1, High: 0.25, Attack: 0.004, Decay: 0.9, Hold: 0.35, Release: 0.9, Cutoff: 1400, Resonance: 0.8, Sweep: 2, FilterDecay: 0.7, FilterHold: 0.15);
        Clip clip = Clip.Seconds(2.6);
        clip.Place(Drums.Impact(33, 1.6), 0, 0.75).Place(Drums.Metal(1.3, 4600, 0.35), 0, 0.22);
        foreach (int key in new[] { 45, 57, 64, 69, 71, 76 }) Synth.Play(clip, wall, 0, 0.7 * Dsp.Rate, key, 0.3);
        int[] run = [81, 83, 88, 93, 95, 100, 105];
        for (int i = 0; i < run.Length; i++) Synth.Bell(clip, (0.03 + i * 0.058) * Dsp.Rate, run[i], 0.24 + 0.02 * i, i % 2 == 0 ? -0.6 : 0.6, 0.8, 2, 1.6);
        return clip.Through(new Reverb(2.4, 1, 8000, 0.02), 0.28, 0.95);
    }

    /// <summary>A fanfare. A better medal has more notes and a longer ending.</summary>
    private static Clip Medal(int notes)
    {
        var brass = new Patch(Voices: 5, Detune: 11, Spread: 0.8, Pulse: 0.35, Attack: 0.012, Decay: 0.3, Hold: 0.65, Release: 0.3, Cutoff: 1300, Resonance: 0.9, Sweep: 1.8, FilterAttack: 0.03, FilterDecay: 0.35, FilterHold: 0.35, Vibrato: 10);
        int[] rise = notes switch { 2 => [69, 76], 3 => [69, 76, 81], _ => [69, 76, 81, 83, 88] };
        const double apart = 0.105;
        double hold = 0.18 + 0.11 * notes;
        Clip clip = Clip.Seconds(notes * apart + hold + 1.3);
        for (int i = 0; i < rise.Length; i++)
        {
            bool last = i == rise.Length - 1;
            double start = i * apart * Dsp.Rate, length = (last ? hold : apart * 0.85) * Dsp.Rate;
            Synth.Play(clip, brass, start, length, rise[i], 0.6);
            Synth.Bell(clip, start, rise[i] + 12, 0.35, i % 2 == 0 ? -0.4 : 0.4, last ? 1.2 : 0.3, 2, 1.5);
            if (last) foreach (int key in new[] { 57, 64, 69, 76 }) Synth.Play(clip, brass, start, length, key, 0.3);
        }
        if (notes > 3)
        {
            double end = (rise.Length - 1) * apart;
            clip.Place(Drums.Metal(1.2, 5200, 0.3), end * Dsp.Rate, 0.2).Place(Drums.Kick(33), end * Dsp.Rate, 0.5);
            for (int i = 0; i < 8; i++) Synth.Bell(clip, (end + 0.1 + i * 0.06) * Dsp.Rate, new[] { 93, 95, 100, 105 }[i % 4], 0.16, i % 2 == 0 ? 0.7 : -0.7, 0.6, 2, 1.2);
        }
        return clip.Through(new Reverb(1.8, 0.9, 7000, 0.015), 0.25, 1);
    }

    private static Clip Button()
    {
        Clip clip = Clip.Seconds(0.22).Draw(t => 0.7 * Math.Sin(Dsp.Sweep(t, 900, 240, 90)) * Math.Exp(-t * 70));
        Synth.Bell(clip, 0, 81, 0.5, 0, 0.11, 2, 0.9, 0.05);
        return clip.Through(new Reverb(0.3, 0.2, 7000, 0.002), 0.15, 1);
    }
}
