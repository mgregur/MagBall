using System.Globalization;
using System.Text;

namespace Audio;

/// <summary>A note of a melody. Start and length are in sixteenth notes.</summary>
readonly record struct Note(double Start, double Key, double Length);

/// <summary>
/// One piece of music, made of layers that the game mixes while it plays. The layers may have different lengths, as long
/// as the harmony fits. The game knows the chords as well, so sound effects can play notes that go with them.
/// </summary>
/// <param name="step">Length of a sixteenth note in samples of the file. A whole number keeps the layers together forever.</param>
/// <param name="harmony">One chord per bar, separated by |. The first note is the bass. It repeats until the end.</param>
/// <param name="sections">Parts of eight bars, after which the music starts again.</param>
sealed class Score(string name, int step, string harmony, int sections)
{
    public const int FileRate = 32000;
    private const int BarsPerSection = 8;

    private readonly List<(string Name, Clip Sound, double[] Calm, double[] Full)> _layers = [];

    public string Name => name;
    public int Bars => sections * BarsPerSection;
    public int[][] Chords { get; } = [.. harmony.Split('|').Select(bar => bar.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries).Select(Key).ToArray())];

    /// <summary>A sixteenth note in samples.</summary>
    public double Step => step * (double)(Dsp.Rate / FileRate);
    public double Bar => 16 * Step;

    public int[] Chord(int bar) => Chords[bar % Chords.Length];

    public Clip Empty(int bars) => new((int)(bars * Bar), true);

    /// <summary>Sets a beat, one character per sixteenth note: x is a hit, o a softer one and - a very soft one.</summary>
    public void Beat(Clip to, Clip hit, string pattern, int bar, int bars, double gain = 1, double pan = 0)
    {
        for (int i = 0; i < bars * 16; i++)
        {
            double strength = pattern[i % pattern.Length] switch { 'x' => 1, 'o' => 0.62, '-' => 0.32, _ => 0 };
            if (strength > 0) to.Place(hit, bar * Bar + i * Step, gain * strength, pan);
        }
    }

    /// <summary>Reads a melody like "A4:3 C5:3 .:2". Every note has its length in sixteenths, and a dot is a pause.</summary>
    public static List<Note> Melody(string text)
    {
        var notes = new List<Note>();
        double at = 0;
        foreach (string part in text.Split([' ', '|', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] halves = part.Split(':');
            double length = double.Parse(halves[1], CultureInfo.InvariantCulture);
            if (halves[0] != ".") notes.Add(new Note(at, Key(halves[0]), length));
            at += length;
        }
        return notes;
    }

    /// <summary>Plays a melody on one synthesizer, sliding from note to note if the patch glides.</summary>
    /// <param name="shorten">Leaves this part of every note silent, from 0 to 1.</param>
    public void Sing(Clip to, Patch patch, string melody, int bar, double velocity = 1, double pan = 0, double transpose = 0, double shorten = 0.08, double open = 1)
    {
        Note? before = null;
        foreach (Note note in Melody(melody))
        {
            Listen(note, bar, transpose);
            double? from = before is { } b && b.Start + b.Length >= note.Start - 0.01 ? b.Key + transpose : null;
            Synth.Play(to, patch, bar * Bar + note.Start * Step, note.Length * (1 - shorten) * Step, note.Key + transpose, velocity, pan, from, open);
            before = note;
        }
    }

    /// <summary>Nobody listens while this runs, so it reports long notes that rub against a note of the chord.</summary>
    private void Listen(Note note, int bar, double transpose)
    {
        int at = (int)(note.Start / 16), key = (int)(note.Key + transpose);
        int[] chord = Chord(bar + at);
        if (note.Length < 3 || chord.Any(c => (key - c) % 12 == 0)) return;
        if (chord.FirstOrDefault(c => Math.Abs(key - c) % 12 is 1 or 11) is var near and > 0)
            Console.WriteLine($"  {name}: note {key} in bar {bar + at} (step {note.Start % 16}) rubs against {near} of the chord");
    }

    /// <summary>Makes room for the kick by turning the sound down at every beat. This is what makes the music breathe.</summary>
    /// <param name="depth">1 is silence at the beat.</param>
    public Clip Pump(Clip clip, double depth, double beats = 0.75, string beat = "x...")
    {
        double seconds = beats * 4 * Step / Dsp.Rate;
        return clip.Shape(t =>
        {
            double at = t * Dsp.Rate / Step;
            for (int back = 0; back < beat.Length + 16; back++)
            {
                int hit = (int)at - back;
                if (hit < 0) hit += beat.Length * 64;
                if (beat[hit % beat.Length] != 'x') continue;
                double since = (back + at - Math.Floor(at)) * Step / Dsp.Rate;
                double down = Math.Min(1, since / 0.004); // not at once, which would click
                return 1 - depth * down * (1 - Dsp.Smooth(since / seconds));
            }
            return 1;
        });
    }

    /// <param name="layer">The one called peak only comes in for the most exciting moments.</param>
    /// <param name="calm">Loudness in every section while nothing happens, from 0 to 1.</param>
    /// <param name="full">Loudness in every section at the height of the action.</param>
    public void Layer(string layer, Clip sound, double[] calm, double[] full)
    {
        if (calm.Length != sections || full.Length != sections) throw new ArgumentException($"{name}-{layer} needs {sections} values.");
        if (Bars % Math.Round(sound.Length / Bar) != 0) throw new ArgumentException($"{name}-{layer} doesn't fit into {Bars} bars.");
        // raylib draws straight lines between samples when it changes the rate, which dulls the highest tones.
        sound.Through(Eq.LowCut(28), Eq.Bell(800, -1.8, 0.6), Eq.HighShelf(3500, 1.5), Eq.HighShelf(9500, 3.5));
        _layers.Add((layer, sound, calm, full));
    }

    /// <summary>Writes every layer and a description for the game.</summary>
    /// <param name="preview">A folder for the finished mix at full action, for listening outside the game.</param>
    public void Save(string folder, string? preview)
    {
        var files = _layers.Select(l => (l.Name, Sound: l.Sound.At(FileRate), l.Calm, l.Full)).ToArray();
        float[][] mix = Mix(files.Select(f => (f.Sound, f.Full)));
        double gain = Dsp.Db(-14 - Loudness.Of(mix[0], mix[1], FileRate));
        long size = 0;
        foreach (var file in files)
        {
            foreach (float[] side in file.Sound) for (int i = 0; i < side.Length; i++) side[i] = (float)(side[i] * gain);
            byte[] bytes = Qoa.Encode(file.Sound, FileRate);
            size += bytes.Length;
            File.WriteAllBytes(Path.Combine(folder, $"{name}-{file.Name}.qoa"), bytes);
            Console.WriteLine($"  {name}-{file.Name}: {file.Sound[0].Length / (double)FileRate:0.0} s, {Loudness.Of(file.Sound[0], file.Sound[1], FileRate):0.0} LUFS, peak {file.Sound.Max(c => c.Max(Math.Abs)):0.00}");
        }
        File.WriteAllText(Path.Combine(folder, name + ".json"), Describe());

        mix = Mix(files.Select(f => (f.Sound, f.Full)));
        double over = mix.Average(c => c.Count(s => Math.Abs(s) > 1) / (double)c.Length);
        foreach (float[] side in mix) for (int i = 0; i < side.Length; i++) side[i] = Limit(side[i]);
        Console.WriteLine($"{name}: {60.0 * FileRate / step / 4:0.0} BPM, {mix[0].Length / (double)FileRate:0} s, {size / 1024.0 / 1024:0.00} MB, {Loudness.Of(mix[0], mix[1], FileRate):0.0} LUFS, {over:0.00%} over the limit");
        if (preview is null) return;
        Wav.Write(Path.Combine(preview, name + ".wav"), mix, FileRate);
        float[][] calm = Mix(files.Select(f => (f.Sound, f.Calm)));
        foreach (float[] side in calm) for (int i = 0; i < side.Length; i++) side[i] = Limit(side[i]);
        Wav.Write(Path.Combine(preview, name + "-calm.wav"), calm, FileRate);
    }

    /// <summary>What the game does while playing.</summary>
    private float[][] Mix(IEnumerable<(float[][] Sound, double[] Gain)> layers)
    {
        int length = Bars * 16 * step, section = BarsPerSection * 16 * step;
        float[][] mix = [new float[length], new float[length]];
        foreach ((float[][] sound, double[] gain) in layers)
            for (int c = 0; c < 2; c++)
                for (int i = 0; i < length; i++) mix[c][i] += sound[c][i % sound[c].Length] * (float)gain[i / section];
        return mix;
    }

    /// <summary>Rounds off peaks and never goes above 1. The game's mixer uses the same curve.</summary>
    private static float Limit(float x)
    {
        x = Math.Clamp(x, -3f, 3f);
        return x * (27 + x * x) / (27 + 9 * x * x);
    }

    private string Describe()
    {
        var text = new StringBuilder("{\n");
        text.Append(CultureInfo.InvariantCulture, $"  \"step\": {step},\n");
        text.Append($"  \"chords\": [{string.Join(", ", Chords.Select(c => $"[{string.Join(", ", c)}]"))}],\n");
        text.Append("  \"layers\": [\n");
        text.Append(string.Join(",\n", _layers.Select(l => $"    {{ \"name\": \"{l.Name}\", \"from\": {(l.Name == "peak" ? "0.55" : "0.1")}, \"calm\": [{List(l.Calm)}], \"full\": [{List(l.Full)}] }}")));
        return text.Append("\n  ]\n}\n").ToString();

        static string List(double[] values) => string.Join(", ", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));
    }

    /// <summary>The number of a note like C4, F#3 or Bb2.</summary>
    private static int Key(string note)
    {
        int key = "C.D.EF.G.A.B".IndexOf(note[0]), at = 1;
        if (note[at] == '#') (key, at) = (key + 1, at + 1);
        else if (note[at] == 'b') (key, at) = (key - 1, at + 1);
        return key + 12 * (int.Parse(note[at..], CultureInfo.InvariantCulture) + 1);
    }
}
