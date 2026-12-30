#:property PublishAot=false
// Generates the sound effects. Run with: dotnet run tools/sounds.cs
// The WAV files are committed, so this is only needed after changing something here.

const int rate = 44100;
string folder = Path.Combine("assets", "sounds");
Directory.CreateDirectory(folder);

// A quick rising blip that latches on: the pitch climbs and settles, with a brighter tone on top at the start.
Save("grab.wav", 0.14, t =>
{
    double pitch = 520 - 260 * Math.Exp(-t * 45);
    double phase = Math.Tau * (520 * t + 260 / 45.0 * (Math.Exp(-t * 45) - 1));
    double body = Math.Sin(phase) + 0.35 * Math.Sin(2 * phase);
    double click = 0.4 * Math.Sin(Math.Tau * 4 * pitch * t) * Math.Exp(-t * 120);
    return 0.45 * (body + click) * Math.Exp(-t * 26);
});

// The other way round: a short fall, softer than the grab, because it happens just as often.
Save("release.wav", 0.12, t => 0.26 * Math.Sin(Sweep(t, 620, 330, 30)) * Math.Exp(-t * 30));

// A push instead of a click: a deep thump with a buzz that opens up.
Save("repel.wav", 0.38, t =>
{
    double phase = Sweep(t, 95, 240, 7);
    double buzz = Math.Tanh(2.5 * Math.Sin(phase) + 1.2 * Math.Sin(2.01 * phase));
    return 0.34 * buzz * Math.Min(1, t * 150) * Math.Exp(-t * 9);
});

// Loops for as long as nitro burns. The end is blended into the beginning, so the seam can't be heard.
{
    const double seconds = 1.2, blend = 0.2;
    double[] hiss = Hiss(seconds + blend, 900, 7), rumble = Hiss(seconds + blend, 150, 8);
    Save("nitro.wav", seconds, t =>
    {
        double late = Math.Min(1, t / blend);
        return Burn(t) * Math.Sqrt(late) + Burn(t + seconds) * Math.Sqrt(1 - late);
    }, loops: true);

    double Burn(double t) => t >= seconds + blend ? 0 : 0.38 * hiss[(int)(t * rate)] + 0.68 * rumble[(int)(t * rate)];
}

// A dull knock. The game plays it louder for harder hits.
{
    double[] dust = Hiss(0.2, 700, 3);
    Save("wall.wav", 0.18, t => 0.6 * Math.Sin(Sweep(t, 210, 95, 40)) * Math.Exp(-t * 28) + 0.8 * dust[(int)(t * rate)] * Math.Exp(-t * 60));
}

// A crack, then many small splinters ringing at random pitches.
{
    var random = new Random(4);
    double[] crack = Hiss(0.9, 5000, 5);
    (double Start, double Pitch, double Volume)[] splinters =
        [.. Enumerable.Range(0, 34).Select(_ => (Math.Pow(random.NextDouble(), 2) * 0.5, 2200 + random.NextDouble() * 5200, 0.04 + random.NextDouble() * 0.09))];
    Save("glass.wav", 0.9, t => 0.7 * crack[(int)(t * rate)] * Math.Exp(-t * 24) + 0.35 * Math.Sin(Sweep(t, 160, 60, 20)) * Math.Exp(-t * 16)
        + splinters.Where(s => t > s.Start).Sum(s => s.Volume * Math.Sin(Math.Tau * s.Pitch * t) * Math.Exp(-(t - s.Start) * 26)));
}

// Two quick notes upwards, the sound every player knows as money.
Save("coin.wav", 0.42, t => Bell(t, 988, 14) * (t < 0.07 ? 1 : 0) + (t >= 0.07 ? Bell(t - 0.07, 1319, 9) : 0));

// Filling up: three quick steps with a bit of air.
Save("pickup.wav", 0.4, t => 0.8 * (Note(t, 0, 392) + Note(t, 0.06, 523) + Note(t, 0.12, 784)));

// Falls in and comes out higher, with a wobble that belongs to neither side.
Save("portal.wav", 0.5, t =>
{
    double pitch = t < 0.16 ? Sweep(t, 700, 180, 12) : Sweep(t - 0.16, 240, 980, 9);
    return 0.34 * Math.Sin(pitch + 2.2 * Math.Sin(Math.Tau * 31 * t)) * Math.Min(1, t * 90) * Math.Exp(-Math.Max(0, t - 0.16) * 9);
});

// Short, because the next attempt is already waiting: a deep burst without a drawn-out tail.
{
    double[] blast = Hiss(0.6, 1300, 6);
    Save("lost.wav", 0.55, t => 0.7 * Math.Tanh(1.6 * blast[(int)(t * rate)]) * Math.Exp(-t * 11) + 0.6 * Math.Sin(Sweep(t, 130, 38, 9)) * Math.Exp(-t * 7));
}

// A chord that opens as the ball falls into the ring. The medal sounds follow it and are in the same key.
Save("finish.wav", 1.0, t => 0.75 * (Note(t, 0, 440) + Note(t, 0.07, 554) + Note(t, 0.14, 659) + Note(t, 0.21, 880)) + 0.12 * Math.Sin(Sweep(t, 110, 220, 3)) * Math.Exp(-t * 4));
Save("bronze.wav", 0.7, t => Melody(t, 440, 554));
Save("silver.wav", 0.8, t => Melody(t, 440, 554, 659));
Save("gold.wav", 1.0, t => Melody(t, 440, 554, 659, 880));

Save("button.wav", 0.06, t => 0.24 * Math.Sin(Sweep(t, 900, 700, 40)) * Math.Exp(-t * 75));

// The angle of a tone that slides from one pitch to another.
static double Sweep(double t, double from, double to, double speed) =>
    Math.Tau * (to * t + (from - to) / speed * (1 - Math.Exp(-speed * t)));

static double Bell(double t, double pitch, double fade) =>
    0.3 * (Math.Sin(Math.Tau * pitch * t) + 0.35 * Math.Sin(Math.Tau * pitch * 2 * t) + 0.15 * Math.Sin(Math.Tau * pitch * 3.01 * t)) * Math.Exp(-t * fade);

static double Note(double t, double start, double pitch) => t < start ? 0 : Bell(t - start, pitch, 8);

static double Melody(double t, params double[] pitches) => pitches.Select((pitch, i) => Note(t, i * 0.09, pitch)).Sum() * 0.8;

// Noise without the part above a pitch.
static double[] Hiss(double seconds, double cutoff, int seed)
{
    var random = new Random(seed);
    var noise = new double[(int)(seconds * rate) + 2];
    double step = 1 - Math.Exp(-Math.Tau * cutoff / rate), smooth = 0, smoother = 0;
    for (int i = 0; i < noise.Length; i++)
    {
        smooth += (random.NextDouble() * 2 - 1 - smooth) * step;
        smoother += (smooth - smoother) * step;
        noise[i] = smoother;
    }
    double loudness = Math.Sqrt(noise.Average(n => n * n));
    return [.. noise.Select(n => n / loudness * 0.3)];
}

void Save(string name, double seconds, Func<double, double> wave, bool loops = false)
{
    int count = (int)(seconds * rate);
    using var file = new BinaryWriter(File.Create(Path.Combine(folder, name)));
    file.Write("RIFF"u8);
    file.Write(36 + count * 2);
    file.Write("WAVEfmt "u8);
    file.Write(16);
    file.Write((short)1); // PCM
    file.Write((short)1); // mono
    file.Write(rate);
    file.Write(rate * 2);
    file.Write((short)2);
    file.Write((short)16);
    file.Write("data"u8);
    file.Write(count * 2);
    double peak = 0;
    for (int i = 0; i < count; i++)
    {
        // Fade the first and last 2 ms, otherwise the cut is heard as a click.
        double fade = loops ? 1 : Math.Min(1, Math.Min(i, count - 1 - i) / (0.002 * rate));
        double sample = wave((double)i / rate) * fade;
        peak = Math.Max(peak, Math.Abs(sample));
        file.Write((short)(Math.Clamp(sample, -1, 1) * short.MaxValue));
    }
    Console.WriteLine($"{name}: {count * 2 / 1024.0:0.0} KB, peak {peak:0.00}");
}
