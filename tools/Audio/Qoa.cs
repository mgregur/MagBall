using System.Buffers.Binary;

namespace Audio;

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
