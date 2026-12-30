namespace Audio;

/// <summary>
/// A piece of stereo sound. One that loops wraps around: what rings on after the end is added to the beginning, so the
/// seam can't be heard.
/// </summary>
sealed class Clip(int length, bool loops)
{
    public readonly float[] Left = new float[length], Right = new float[length];

    public int Length => length;
    public bool Loops => loops;

    public static Clip Seconds(double seconds) => new((int)(seconds * Dsp.Rate), false);

    public void Add(int at, double left, double right)
    {
        if (at >= length)
        {
            if (!loops) return;
            at %= length;
        }
        Left[at] += (float)left;
        Right[at] += (float)right;
    }

    /// <param name="pan">-1 is left, 1 is right.</param>
    public Clip Place(Clip other, double start, double gain = 1, double pan = 0)
    {
        double left = gain * Math.Min(1, 1 - pan), right = gain * Math.Min(1, 1 + pan);
        int from = (int)start;
        for (int i = 0; i < other.Length; i++) Add(from + i, other.Left[i] * left, other.Right[i] * right);
        return this;
    }

    /// <summary>Fills the clip from a formula of the time in seconds.</summary>
    public Clip Draw(Func<double, double> wave, double start = 0, double pan = 0)
    {
        double left = Math.Min(1, 1 - pan), right = Math.Min(1, 1 + pan);
        for (int i = (int)(start * Dsp.Rate), n = 0; i < length; i++, n++)
        {
            double value = wave((double)n / Dsp.Rate);
            Add(i, value * left, value * right);
        }
        return this;
    }

    public Clip Copy()
    {
        var copy = new Clip(length, loops);
        Left.CopyTo(copy.Left, 0);
        Right.CopyTo(copy.Right, 0);
        return copy;
    }

    /// <summary>
    /// Sends the sound through an effect. A loop goes through twice and only the second time counts, because by then the
    /// effect knows what rings over from the end.
    /// </summary>
    public Clip Through(IEffect effect, double wet = 1, double dry = 0)
    {
        for (int round = loops ? 0 : 1; round < 2; round++)
        {
            for (int i = 0; i < length; i++)
            {
                (double left, double right) = effect.Run(Left[i], Right[i]);
                if (round == 0) continue;
                Left[i] = (float)(Left[i] * dry + left * wet);
                Right[i] = (float)(Right[i] * dry + right * wet);
            }
        }
        return this;
    }

    public Clip Through(params Eq[] knobs) => Through(new Desk(knobs));

    public Clip Gain(double gain)
    {
        for (int i = 0; i < length; i++)
        {
            Left[i] *= (float)gain;
            Right[i] *= (float)gain;
        }
        return this;
    }

    /// <summary>Multiplies with a curve over time in seconds.</summary>
    public Clip Shape(Func<double, double> curve)
    {
        for (int i = 0; i < length; i++)
        {
            var gain = (float)curve((double)i / Dsp.Rate);
            Left[i] *= gain;
            Right[i] *= gain;
        }
        return this;
    }

    /// <summary>Rounds off the peaks. More drive sounds warmer first and rougher later.</summary>
    public Clip Drive(double drive)
    {
        double back = 1 / Math.Tanh(drive);
        for (int i = 0; i < length; i++)
        {
            Left[i] = (float)(Math.Tanh(Left[i] * drive) * back);
            Right[i] = (float)(Math.Tanh(Right[i] * drive) * back);
        }
        return this;
    }

    public double Peak => Math.Max(Left.Max(Math.Abs), Right.Max(Math.Abs));

    public Clip ToPeak(double peak) => Gain(peak / Peak);

    /// <summary>Brings the sound to a lower rate, after removing what is too high for it.</summary>
    public float[][] At(int rate)
    {
        int factor = Dsp.Rate / rate, reach = 48 * factor, count = length / factor;
        double cutoff = 0.46 / factor, sum = 0;
        var window = new double[2 * reach + 1];
        for (int i = -reach; i <= reach; i++)
        {
            double x = Math.Tau * cutoff * i, edge = (i + reach) / (2.0 * reach);
            sum += window[i + reach] = (i == 0 ? 1 : Math.Sin(x) / x)
                * (0.42 - 0.5 * Math.Cos(Math.Tau * edge) + 0.08 * Math.Cos(2 * Math.Tau * edge));
        }

        return [Lower(Left), Lower(Right)];

        float[] Lower(float[] from)
        {
            var to = new float[count];
            Parallel.For(0, count, n =>
            {
                double value = 0;
                for (int i = -reach; i <= reach; i++)
                {
                    int at = n * factor + i;
                    if (loops) at = (at + length) % length;
                    else if (at < 0 || at >= length) continue;
                    value += from[at] * window[i + reach];
                }
                to[n] = (float)(value / sum);
            });
            return to;
        }
    }
}
