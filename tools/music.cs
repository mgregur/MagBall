#:property PublishAot=false
// Generates the music loops. Run with: dotnet run -c Release tools/music.cs [name]
// The files are committed, so this is only needed after changing something here. To use other music, put a file with the
// same name into assets/music. The game also plays .ogg, .mp3 and .wav.

using System.Buffers.Binary;

const int rate = 32000;
string folder = Path.Combine("assets", "music");
Directory.CreateDirectory(folder);

// Chords are given as notes of a piano (60 is the middle C), four bars per round. Lead notes are (step, note, length),
// with 16 steps per bar and four bars per phrase.
Track[] tracks =
[
    new("menu", 92, 16, [[57, 60, 64, 71], [53, 57, 60, 67], [48, 55, 60, 64], [55, 59, 62, 69]],
        Bass: "x...............", Arp: "x...x...x...x...", Kick: "", Clap: "", Hat: "", Cutoff: 900, Drive: 1.0,
        Lead: [(8, 76, 12), (24, 74, 8), (32, 72, 14), (52, 71, 12)]),
    new("world1", 124, 32, [[57, 60, 64, 69], [53, 57, 60, 65], [48, 55, 60, 64], [55, 59, 62, 67]],
        Bass: "..x...x...x...x.", Arp: "x.xxx.x.x.xxx.xx", Kick: "x...x...x...x...", Clap: "....x.......x...", Hat: "..x...x...x...xx", Cutoff: 1500, Drive: 1.4,
        Lead: [(0, 76, 6), (6, 74, 2), (8, 72, 4), (12, 69, 4), (16, 72, 6), (22, 74, 2), (24, 76, 6), (32, 79, 6), (38, 76, 2), (40, 74, 4), (44, 72, 4), (48, 74, 10), (60, 71, 4)]),
    new("world2", 130, 32, [[52, 55, 59, 64], [52, 55, 59, 62], [48, 52, 55, 60], [50, 54, 57, 62]],
        Bass: "x.xxx.xxx.xxx.xx", Arp: "x..x..x...x..x..", Kick: "x...x...x...x.x.", Clap: "....x.......x..x", Hat: "x.x.x.x.x.x.x.x.", Cutoff: 1900, Drive: 2.2,
        Lead: [(0, 71, 3), (3, 71, 3), (6, 74, 2), (8, 76, 8), (18, 74, 2), (20, 71, 6), (32, 67, 3), (35, 67, 3), (38, 71, 2), (40, 72, 8), (48, 74, 3), (51, 74, 3), (54, 78, 2), (56, 74, 8)]),
    new("world3", 136, 32, [[50, 57, 62, 65], [46, 53, 58, 65], [43, 50, 58, 62], [45, 52, 57, 61]],
        Bass: ".xxx.xxx.xxx.xxx", Arp: "x..x..x..x..x.x.", Kick: "x...x...x...x...", Clap: "....x.......x...", Hat: "..x...x...x...x.", Cutoff: 2300, Drive: 1.6,
        Lead: [(0, 77, 12), (12, 76, 4), (16, 74, 12), (28, 77, 4), (32, 82, 10), (42, 81, 6), (48, 76, 8), (56, 73, 8)]),
];

foreach (Track track in tracks.Where(t => args.Length == 0 || t.Name == args[0]))
{
    var song = new Song(track);
    float[][] sound = song.Render();
    byte[] file = Qoa.Encode(sound, rate);
    File.WriteAllBytes(Path.Combine(folder, track.Name + ".qoa"), file);
    double loudness = Math.Sqrt(sound.Average(c => c.Average(s => (double)s * s)));
    Console.WriteLine($"{track.Name}: {sound[0].Length / (double)rate:0.0} s, {file.Length / 1024.0 / 1024:0.00} MB, "
        + $"loudness {20 * Math.Log10(loudness):0.0} dB, peak {sound.Max(c => c.Max(Math.Abs)):0.00}, "
        + $"step at the loop {sound.Max(c => Math.Abs(c[0] - c[^1])):0.000}");
}

/// <param name="Bass">One character per sixteenth note. An x plays it.</param>
/// <param name="Cutoff">How bright the arpeggio is, in Hz.</param>
/// <param name="Drive">How hard the bass is pushed. More sounds rougher.</param>
record Track(string Name, double Tempo, int Bars, int[][] Chords, string Bass, string Arp, string Kick, string Clap, string Hat,
    double Cutoff, double Drive, (int Step, int Note, int Length)[] Lead);

/// <summary>Everything is written with wrap-around: what rings on after the end is added to the beginning, so the loop has no seam.</summary>
sealed class Song(Track track)
{
    private const int Rate = 32000;
    private readonly int _length = (int)Math.Round(track.Bars * 240.0 / track.Tempo * Rate);
    private readonly Random _random = new(track.Name.Length * 7 + (int)track.Tempo);
    private double StepLength => (double)_length / (track.Bars * 16);

    public float[][] Render()
    {
        double[][] drums = Stereo(), pumped = Stereo(), echoed = Stereo();
        bool calm = track.Kick == "";
        for (int step = 0; step < track.Bars * 16; step++)
        {
            int bar = step / 16, at = step % 16;
            // Four parts of equal length: the groove, the full chords, the melody, and a break that builds up again.
            int part = bar * 4 / track.Bars;
            int barInPart = bar % (track.Bars / 4);
            bool quietBreak = part == 3 && barInPart < track.Bars / 8 && !calm;
            bool build = part == 3 && !quietBreak && !calm;
            int[] chord = track.Chords[bar % 4];
            double time = step * StepLength;

            if (Plays(track.Kick, at) && !quietBreak) Kick(drums, time);
            if (Plays(track.Clap, at) && !quietBreak) Clap(drums, time, 0.3);
            if (build && barInPart == track.Bars / 4 - 1) Clap(drums, time, 0.05 + 0.2 * at / 16);
            if (Plays(track.Hat, at) && part > 0) Hat(drums, time, at % 4 == 2 ? 0.16 : 0.08);

            if (Plays(track.Bass, at) && !quietBreak) Bass(pumped, time, chord[0] - (chord[0] > 52 ? 24 : 12), calm ? 14 : 1.3);
            if (at == 0 && (part > 0 || calm)) foreach (int note in chord) Pad(pumped, time, note, calm ? 0.05 : 0.035);
            if (Plays(track.Arp, at))
            {
                // Up and down through the chord and its octave, with a count that doesn't line up with the bars.
                int count = track.Arp[..at].Count(c => c == 'x') + bar % 4 * 3;
                int place = count % 6;
                int note = chord[(place < 4 ? place : 6 - place) % chord.Length] + (count % 5 == 4 ? 24 : 12);
                double opening = part == 0 ? 0.55 : part == 3 ? 0.4 + 0.8 * barInPart / (track.Bars / 4.0) : 1;
                Pluck(echoed, time, note, track.Cutoff * opening, 0.10, count % 2 * 0.5 - 0.25);
            }
        }

        // The melody comes in the third part, and for the calm track in every other round.
        for (int round = 0; round < track.Bars / 4; round++)
        {
            bool sings = calm ? round % 2 == 1 : round * 4 >= track.Bars / 2 && round * 4 < track.Bars * 3 / 4 + track.Bars / 8;
            if (!sings) continue;
            foreach ((int step, int note, int length) in track.Lead) Lead(echoed, (round * 64 + step) * StepLength, note, length * StepLength, calm ? 0.06 : 0.085);
        }

        if (!calm) Pump(pumped);
        Echo(echoed, 3 * StepLength, 0.42, calm ? 0.55 : 0.35);
        return Master([drums, pumped, echoed]);
    }

    private static bool Plays(string pattern, int step) => pattern != "" && pattern[step] == 'x';
    private double[][] Stereo() => [new double[_length], new double[_length]];
    private static double Pitch(double note) => 440 * Math.Pow(2, (note - 69) / 12);

    private void Add(double[][] to, double start, double seconds, double pan, Func<double, double> wave)
    {
        int from = (int)start, count = (int)(seconds * Rate);
        double left = Math.Min(1, 1 - pan), right = Math.Min(1, 1 + pan);
        for (int i = 0; i < count; i++)
        {
            double value = wave((double)i / Rate) * Math.Min(1, (count - i) / 200.0);
            to[0][(from + i) % _length] += value * left;
            to[1][(from + i) % _length] += value * right;
        }
    }

    private void Kick(double[][] to, double start) => Add(to, start, 0.34, 0, t =>
        0.62 * Math.Sin(Math.Tau * (46 * t + 130 / 32.0 * (1 - Math.Exp(-32 * t)))) * Math.Exp(-t * 9) + 0.12 * Math.Exp(-t * 400) * Noise());

    private void Clap(double[][] to, double start, double volume)
    {
        var band = new Filter();
        Add(to, start, 0.22, 0, t => volume * 1.8 * band.Band(Noise(), 1700, 0.8) * (Math.Exp(-t * 22) + (t < 0.025 ? Math.Exp(-(t % 0.009) * 300) : 0)));
    }

    private void Hat(double[][] to, double start, double volume)
    {
        var high = new Filter();
        Add(to, start, 0.09, 0.2, t => volume * high.High(Noise(), 8500, 0.8) * Math.Exp(-t * 55));
    }

    private void Bass(double[][] to, double start, int note, double steps)
    {
        var low = new Filter();
        double phase = 0, sub = 0, pitch = Pitch(note), seconds = steps * StepLength / Rate;
        Add(to, start, seconds, 0, t =>
        {
            double tone = low.Low(Saw(ref phase, pitch), 180 + 900 * Math.Exp(-t * 14), 1.1);
            sub = (sub + pitch / Rate) % 1;
            return 0.34 * Math.Tanh(track.Drive * (tone + 0.7 * Math.Sin(Math.Tau * sub))) * Math.Min(1, t * 400) * Math.Exp(-t * 0.8);
        });
    }

    private void Pad(double[][] to, double start, int note, double volume)
    {
        foreach (double side in new[] { -1.0, 1.0 })
        {
            var low = new Filter();
            double first = _random.NextDouble(), second = _random.NextDouble();
            double seconds = 16.5 * StepLength / Rate;
            Add(to, start, seconds, side * 0.8, t =>
            {
                double tone = Saw(ref first, Pitch(note + 0.07 * side)) + Saw(ref second, Pitch(note + 12 - 0.05 * side)) * 0.5;
                double envelope = Math.Min(1, t * 5) * Math.Min(1, (seconds - t) * 5);
                return volume * envelope * low.Low(tone, 700 + 500 * Math.Sin(Math.Tau * t / seconds / 2), 0.7);
            });
        }
    }

    private void Pluck(double[][] to, double start, int note, double cutoff, double volume, double pan)
    {
        var low = new Filter();
        double phase = 0, other = 0.3, pitch = Pitch(note);
        Add(to, start, 0.32, pan, t =>
        {
            double tone = Saw(ref phase, pitch) + Saw(ref other, pitch * 1.006);
            return volume * low.Low(tone, 200 + cutoff * 2 * Math.Exp(-t * 16), 1.6) * Math.Min(1, t * 500) * Math.Exp(-t * 11);
        });
    }

    private void Lead(double[][] to, double start, int note, double length, double volume)
    {
        var low = new Filter();
        double phase = 0, other = 0.5, seconds = length / Rate + 0.12;
        Add(to, start, seconds, 0, t =>
        {
            double pitch = Pitch(note + 0.12 * Math.Sin(Math.Tau * 5.2 * t) * Math.Min(1, t * 3));
            double tone = Saw(ref phase, pitch) - Saw(ref other, pitch * 0.997); // two saws apart make a hollow square
            double envelope = Math.Min(1, t * 90) * Math.Min(1, (seconds - t) * 12);
            return volume * envelope * low.Low(tone, 2600, 0.9);
        });
    }

    /// <summary>Makes room for every kick by turning the rest down for a moment. This is what makes it drive.</summary>
    private void Pump(double[][] sound)
    {
        for (int i = 0; i < _length; i++)
        {
            double sinceBeat = i % (4 * StepLength) / (4 * StepLength);
            double gain = 0.3 + 0.7 * Math.Min(1, sinceBeat * 2.2);
            sound[0][i] *= gain;
            sound[1][i] *= gain;
        }
    }

    /// <summary>Repeats that jump from side to side.</summary>
    private void Echo(double[][] sound, double delay, double feedback, double amount)
    {
        int shift = (int)delay;
        double[][] wet = Stereo();
        for (int round = 0; round < 2; round++) // the second round knows what rings over from the end
        {
            for (int i = 0; i < _length; i++)
            {
                int before = (i - shift + _length) % _length;
                wet[0][i] = sound[1][before] + wet[1][before] * feedback;
                wet[1][i] = sound[0][before] + wet[0][before] * feedback;
            }
        }
        for (int channel = 0; channel < 2; channel++)
            for (int i = 0; i < _length; i++) sound[channel][i] += wet[channel][i] * amount;
    }

    /// <summary>Adds everything up at the same loudness for every track, and rounds off the peaks.</summary>
    private float[][] Master(double[][][] parts)
    {
        double[][] sum = [.. Enumerable.Range(0, 2).Select(c => Enumerable.Range(0, _length).Select(i => parts.Sum(p => p[c][i])).ToArray())];
        double loudness = Math.Sqrt(sum.Average(c => c.Average(s => s * s)));
        double gain = Math.Pow(10, -15 / 20.0) / loudness;
        return [.. sum.Select(c => c.Select(s => (float)(0.95 * Math.Tanh(s * gain / 0.95))).ToArray())];
    }

    private double Noise() => _random.NextDouble() * 2 - 1;

    /// <summary>A sawtooth with its edge smoothed, which keeps out the harsh tones of a plain one.</summary>
    private static double Saw(ref double phase, double pitch)
    {
        double step = pitch / Rate;
        phase = (phase + step) % 1;
        double value = 2 * phase - 1;
        if (phase < step) { double x = phase / step; value -= x + x - x * x - 1; }
        else if (phase > 1 - step) { double x = (phase - 1) / step; value -= x * x + x + x + 1; }
        return value;
    }
}

/// <summary>A filter with a resonance, after Andrew Simper's state variable filter.</summary>
sealed class Filter
{
    private double _first, _second;

    public double Low(double input, double cutoff, double resonance) => Run(input, cutoff, resonance).Low;
    public double Band(double input, double cutoff, double resonance) => Run(input, cutoff, resonance).Band;
    public double High(double input, double cutoff, double resonance)
    {
        (double low, double band) = Run(input, cutoff, resonance);
        return input - band / resonance - low;
    }

    private (double Low, double Band) Run(double input, double cutoff, double resonance)
    {
        double g = Math.Tan(Math.PI * Math.Min(cutoff, 14000) / 32000), k = 1 / resonance;
        double a = 1 / (1 + g * (g + k));
        double difference = input - _second;
        double band = a * (_first + g * difference);
        double low = _second + g * band;
        _first = 2 * band - _first;
        _second = 2 * low - _second;
        return (low, band);
    }
}

/// <summary>
/// Writes QOA files (https://qoaformat.org), which raylib can stream and which are a fifth of the size of WAV. Each
/// sample is predicted from the four before it, and only the rough error of that guess is stored, in 3 bits.
/// </summary>
static class Qoa
{
    private const int SliceLength = 20, SlicesPerFrame = 256;
    private static readonly int[] Quantize = [7, 7, 7, 5, 5, 3, 3, 1, 0, 0, 2, 2, 4, 4, 6, 6, 6];
    private static readonly int[] Scales = [.. Enumerable.Range(1, 16).Select(s => (int)Math.Round(Math.Pow(s, 2.75), MidpointRounding.AwayFromZero))];
    private static readonly int[][] Errors = [.. Scales.Select(scale =>
        new[] { 0.75, -0.75, 2.5, -2.5, 4.5, -4.5, 7, -7 }.Select(e => (int)Math.Round(scale * e, MidpointRounding.AwayFromZero)).ToArray())];

    private struct Predictor
    {
        public int H0, H1, H2, H3, W0, W1, W2, W3;

        public readonly int Guess() => (H0 * W0 + H1 * W1 + H2 * W2 + H3 * W3) >> 13;

        public void Learn(int sample, int error)
        {
            int delta = error >> 4;
            W0 += H0 < 0 ? -delta : delta;
            W1 += H1 < 0 ? -delta : delta;
            W2 += H2 < 0 ? -delta : delta;
            W3 += H3 < 0 ? -delta : delta;
            (H0, H1, H2, H3) = (H1, H2, H3, sample);
        }
    }

    public static byte[] Encode(float[][] channels, int rate)
    {
        int total = channels[0].Length;
        var file = new List<byte>();
        file.AddRange("qoaf"u8);
        Write(4, (ulong)total);
        var predictors = new Predictor[channels.Length];
        Array.Fill(predictors, new Predictor { W2 = -(1 << 13), W3 = 1 << 14 });

        for (int start = 0; start < total; start += SliceLength * SlicesPerFrame)
        {
            int samples = Math.Min(SliceLength * SlicesPerFrame, total - start);
            int slices = (samples + SliceLength - 1) / SliceLength;
            Write(1, (ulong)channels.Length);
            Write(3, (ulong)rate);
            Write(2, (ulong)samples);
            Write(2, (ulong)(8 + channels.Length * (16 + slices * 8)));
            foreach (Predictor p in predictors)
                foreach (int value in new[] { p.H0, p.H1, p.H2, p.H3, p.W0, p.W1, p.W2, p.W3 }) Write(2, (ulong)value & 0xffff);

            for (int slice = 0; slice < slices; slice++)
            {
                for (int c = 0; c < channels.Length; c++)
                {
                    int from = start + slice * SliceLength;
                    Write(8, EncodeSlice(channels[c].AsSpan(from, Math.Min(SliceLength, start + samples - from)), ref predictors[c]));
                }
            }
        }
        return [.. file];

        void Write(int bytes, ulong value)
        {
            Span<byte> buffer = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64BigEndian(buffer, value);
            foreach (byte part in buffer[^bytes..]) file.Add(part);
        }
    }

    /// <summary>Tries all 16 scales for the errors and keeps the one that comes closest.</summary>
    private static ulong EncodeSlice(ReadOnlySpan<float> samples, ref Predictor predictor)
    {
        long bestError = long.MaxValue;
        ulong best = 0;
        Predictor after = predictor;
        for (int scale = 0; scale < 16; scale++)
        {
            Predictor trial = predictor;
            var bits = (ulong)scale;
            long error = 0;
            foreach (float value in samples)
            {
                int sample = (int)Math.Clamp(MathF.Round(value * 32767), -32768, 32767);
                int guess = trial.Guess();
                int quantized = Quantize[Math.Clamp(Divide(sample - guess, Scales[scale]), -8, 8) + 8];
                int decoded = Math.Clamp(guess + Errors[scale][quantized], -32768, 32767);
                error += (long)(sample - decoded) * (sample - decoded);
                if (error >= bestError) break;
                trial.Learn(decoded, Errors[scale][quantized]);
                bits = bits << 3 | (uint)quantized;
            }
            if (error >= bestError) continue;
            (bestError, best, after) = (error, bits << 3 * (SliceLength - samples.Length), trial);
        }
        predictor = after;
        return best;
    }

    /// <summary>Rounds away from zero, because the smallest error that can be stored isn't zero either.</summary>
    private static int Divide(int value, int scale)
    {
        int reciprocal = ((1 << 16) + scale - 1) / scale;
        int n = (int)((value * (long)reciprocal + (1 << 15)) >> 16);
        return n + Math.Sign(value) - Math.Sign(n);
    }
}
