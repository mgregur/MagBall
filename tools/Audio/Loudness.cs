namespace Audio;

/// <summary>
/// How loud something sounds to a person, in LUFS, as streaming services and broadcasters measure it (ITU-R BS.1770).
/// The parts of the music are balanced with this instead of by ear.
/// </summary>
static class Loudness
{
    public static double Of(float[] left, float[] right, int rate)
    {
        int block = rate / 10, count = left.Length / block;
        if (count < 4) return Short(left, right, rate);
        var power = new double[count];
        foreach (float[] channel in new[] { left, right })
        {
            // Ears are more sensitive to high tones and hardly hear the lowest ones.
            Eq head = Eq.HighShelf(1650, 4, rate), low = Eq.LowCut(38, 0.5, rate);
            for (int i = 0; i < count * block; i++)
            {
                double value = low.Run(head.Run(channel[i]));
                power[i / block] += value * value / block;
            }
        }
        double[] windows = [.. Enumerable.Range(0, count - 3).Select(i => (power[i] + power[i + 1] + power[i + 2] + power[i + 3]) / 4)];
        // Pauses don't count, first anything close to silence and then anything far below the rest.
        double[] heard = [.. windows.Where(w => Lufs(w) > -70)];
        if (heard.Length == 0) return -70;
        double gate = Lufs(heard.Average()) - 10;
        return Lufs(heard.Where(w => Lufs(w) > gate).Average());
    }

    public static double Of(Clip clip) => Of(clip.Left, clip.Right, Dsp.Rate);

    /// <summary>The loudest tenth of a second. For short sounds, where an average would mostly measure how fast they fade.</summary>
    public static double Loudest(Clip clip)
    {
        int block = Dsp.Rate / 10, hop = block / 4, count = clip.Length / hop + 1;
        var power = new double[count];
        foreach (float[] channel in new[] { clip.Left, clip.Right })
        {
            Eq head = Eq.HighShelf(1650, 4), low = Eq.LowCut(38, 0.5);
            for (int i = 0; i < channel.Length; i++)
            {
                double value = low.Run(head.Run(channel[i]));
                power[i / hop] += value * value / block;
            }
        }
        return Enumerable.Range(0, count).Max(i => Lufs(power.Skip(i).Take(4).Sum()));
    }

    /// <summary>Makes the clip exactly this loud.</summary>
    public static Clip Loud(this Clip clip, double lufs) => clip.Gain(Dsp.Db(lufs - Of(clip)));

    private static double Short(float[] left, float[] right, int rate)
    {
        double power = 0;
        foreach (float[] channel in new[] { left, right })
        {
            Eq head = Eq.HighShelf(1650, 4, rate), low = Eq.LowCut(38, 0.5, rate);
            power += channel.Sum(s => { double value = low.Run(head.Run(s)); return value * value; }) / channel.Length;
        }
        return Lufs(power);
    }

    private static double Lufs(double power) => -0.691 + 10 * Math.Log10(power + 1e-12);
}
