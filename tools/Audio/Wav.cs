namespace Audio;

static class Wav
{
    /// <param name="channels">One for mono, two for stereo.</param>
    public static void Write(string path, float[][] channels, int rate)
    {
        int count = channels[0].Length, bytes = count * channels.Length * 2;
        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8);
        file.Write(36 + bytes);
        file.Write("WAVEfmt "u8);
        file.Write(16);
        file.Write((short)1); // PCM
        file.Write((short)channels.Length);
        file.Write(rate);
        file.Write(rate * channels.Length * 2);
        file.Write((short)(channels.Length * 2));
        file.Write((short)16);
        file.Write("data"u8);
        file.Write(bytes);
        for (int i = 0; i < count; i++)
            foreach (float[] channel in channels) file.Write((short)MathF.Round(Math.Clamp(channel[i], -1, 1) * short.MaxValue));
    }
}
