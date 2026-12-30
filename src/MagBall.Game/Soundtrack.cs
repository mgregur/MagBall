using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Plays a piece of music that is stored in layers, and mixes them according to how much is going on. The layers are
/// mixed here and go to raylib as one sound. Played as separate sounds they would drift apart after a hiccup.
/// </summary>
public sealed unsafe partial class Soundtrack
{
    private const int Rate = 32000;
    // Samples per update. Raylib keeps two of these ready, so the music survives a frame that takes 60 ms.
    private const int BlockLength = 2048;

    private readonly Data _data;
    private readonly Layer[] _layers;
    private readonly AudioStream _stream;
    private readonly float[] _mix = new float[BlockLength * 2];
    private readonly short[] _ready = new short[BlockLength * 2];
    private readonly int _length, _sectionLength;
    private int _at;
    private float _action, _muffled, _openness = 1f;
    private float _left, _left2, _right, _right2;

    private Soundtrack(string folder, string name, Data data)
    {
        _data = data;
        _layers = [.. data.Layers.Select(l => new Layer(File.ReadAllBytes(Path.Combine(folder, $"{name}-{l.Name}.qoa"))))];
        _sectionLength = 8 * 16 * data.Step;
        _length = data.Layers[0].Full.Length * _sectionLength;
        Raylib.SetAudioStreamBufferSizeDefault(BlockLength);
        _stream = Raylib.LoadAudioStream(Rate, 16, 2);
        Raylib.SetAudioStreamBufferSizeDefault(0);
        Raylib.PlayAudioStream(_stream);
    }

    /// <summary>Returns null if there is no music with this name.</summary>
    public static Soundtrack? Load(string folder, string name)
    {
        string path = Path.Combine(folder, name + ".json");
        if (!File.Exists(path)) return null;
        return new Soundtrack(folder, name, JsonSerializer.Deserialize(File.ReadAllText(path), SoundtrackJson.Default.Data)!);
    }

    /// <summary>
    /// A note of the chord that can be heard right now, as a piano key.
    /// </summary>
    /// <param name="lowest">The first note at or above this key.</param>
    /// <param name="step">How many notes of the chord further up.</param>
    public int Note(int lowest, int step)
    {
        int heard = (_at + _length - BlockLength * 3 / 2) % _length;
        int[] chord = _data.Chords[heard / (16 * _data.Step) % _data.Chords.Length];
        for (int key = lowest; ; key++)
            if (chord.Any(c => (key - c) % 12 == 0) && step-- <= 0) return key;
    }

    /// <summary>The bass note of the current chord, between these two keys.</summary>
    public int Root(int lowest)
    {
        int heard = (_at + _length - BlockLength * 3 / 2) % _length;
        int root = _data.Chords[heard / (16 * _data.Step) % _data.Chords.Length][0];
        return lowest + (root - lowest % 12 + 12) % 12;
    }

    /// <summary>Closes the sound for a moment, as if it was heard through a wall.</summary>
    public void Muffle() => _muffled = 1f;

    /// <summary>Has to be called every frame.</summary>
    /// <param name="action">From 0, nothing happens, to 1, the most exciting moment.</param>
    /// <param name="behindWall">Keeps the sound closed, for the pause menu.</param>
    public void Update(float seconds, float action, bool behindWall, float volume)
    {
        // Quickly up, slowly down. Otherwise the drums would drop out at every one of many quick retries.
        if (action > _action) _action = MathF.Min(action, _action + 5f * seconds);
        else _action = MathF.Max(action, _action - (_action > 0.7f ? 0.5f : 0.12f) * seconds);
        _muffled = behindWall ? MathF.Min(1f, _muffled + 6f * seconds) : MathF.Max(0f, _muffled - 1.6f * seconds);

        Raylib.SetAudioStreamVolume(_stream, volume);
        while (Raylib.IsAudioStreamProcessed(_stream))
        {
            MixBlock();
            fixed (short* ready = _ready) Raylib.UpdateAudioStream(_stream, ready, BlockLength);
        }
    }

    public void Pause() => Raylib.PauseAudioStream(_stream);
    public void Resume() => Raylib.ResumeAudioStream(_stream);
    public void Unload() => Raylib.UnloadAudioStream(_stream);

    private void MixBlock()
    {
        Array.Clear(_mix);
        int section = _at / _sectionLength;
        for (int i = 0; i < _layers.Length; i++)
        {
            LayerData data = _data.Layers[i];
            float part = Math.Clamp((_action - data.From) / 0.4f, 0f, 1f);
            float wanted = data.Calm[section] + (data.Full[section] - data.Calm[section]) * part;
            _layers[i].AddTo(_mix, _at, wanted);
        }
        _at = (_at + BlockLength) % _length;

        // Two simple filters in a row. Squared twice, because pitch is heard in steps that grow.
        float open = 1f - _muffled;
        open = MathF.Max(0.045f, open * open);
        float from = _openness, change = (open - from) / BlockLength;
        _openness = open;
        bool filters = from < 1f || open < 1f;
        fixed (float* mix = _mix)
        fixed (short* ready = _ready)
        {
            for (int i = 0; i < BlockLength * 2; i += 2)
            {
                float left = mix[i], right = mix[i + 1];
                if (filters)
                {
                    float amount = from + change * (i >> 1);
                    _left += amount * (left - _left);
                    _right += amount * (right - _right);
                    _left2 += amount * (_left - _left2);
                    _right2 += amount * (_right - _right2);
                    (left, right) = (_left2, _right2);
                }
                ready[i] = Limit(left);
                ready[i + 1] = Limit(right);
            }
        }
    }

    /// <summary>Rounds off peaks instead of cutting them. The generator in tools/Audio balances the music with the same curve.</summary>
    private static short Limit(float x)
    {
        x = x > 3f ? 3f : x < -3f ? -3f : x;
        return (short)(32767f * x * (27f + x * x) / (27f + 9f * x * x));
    }

    /// <summary>
    /// One file. Its frames are decoded one by one when they are needed. Raylib only decodes whole files, but in this
    /// format every frame stands on its own, so a file with a single frame is made for each.
    /// </summary>
    private sealed class Layer
    {
        private const int HeaderBytes = 8, FrameSamples = 5120, FrameBytes = 8 + 2 * (16 + 256 * 8);

        private readonly byte[] _file, _single = new byte[HeaderBytes + FrameBytes];
        private readonly short[] _decoded = new short[FrameSamples * 2];
        private readonly int _length;
        private int _frame = -1;
        private float _gain;

        public Layer(byte[] file)
        {
            _file = file;
            _length = (int)BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(4));
            file.AsSpan(0, 4).CopyTo(_single);
        }

        /// <param name="gain">Reached at the end of the block, so that a change doesn't click.</param>
        public void AddTo(float[] mix, int at, float gain)
        {
            gain = MathF.Max(gain, _gain - 0.16f); // fades out gently, because a cut would also cut its echo
            float now = _gain / 32768f, change = (gain - _gain) / 32768f / BlockLength;
            _gain = gain;
            if (now == 0f && gain == 0f) return;

            for (int done = 0; done < BlockLength;)
            {
                int place = (at + done) % _length, frame = place / FrameSamples, inFrame = place % FrameSamples;
                if (frame != _frame) Decode(frame);
                int count = Math.Min(BlockLength - done, Math.Min(FrameSamples - inFrame, _length - place));
                fixed (float* to = &mix[done * 2])
                fixed (short* from = &_decoded[inFrame * 2])
                {
                    for (int i = 0; i < count * 2; i += 2)
                    {
                        to[i] += from[i] * now;
                        to[i + 1] += from[i + 1] * now;
                        now += change;
                    }
                }
                done += count;
            }
        }

        private void Decode(int frame)
        {
            _frame = frame;
            int start = HeaderBytes + frame * FrameBytes, bytes = Math.Min(FrameBytes, _file.Length - start);
            BinaryPrimitives.WriteInt32BigEndian(_single.AsSpan(4), Math.Min(FrameSamples, _length - frame * FrameSamples));
            Buffer.BlockCopy(_file, start, _single, HeaderBytes, bytes);
            fixed (byte* single = _single, type = ".qoa\0"u8)
            {
                Wave wave = Raylib.LoadWaveFromMemory((sbyte*)type, single, HeaderBytes + bytes);
                new ReadOnlySpan<short>(wave.Data, (int)wave.FrameCount * 2).CopyTo(_decoded);
                Raylib.UnloadWave(wave);
            }
        }
    }

    /// <summary>The description that tools/Audio writes next to the layers.</summary>
    /// <param name="Step">Length of a sixteenth note in samples.</param>
    /// <param name="Chords">One per bar, as piano keys with the bass first.</param>
    private sealed record Data(int Step, int[][] Chords, LayerData[] Layers);

    /// <param name="Calm">Loudness for every eight bars while nothing happens.</param>
    /// <param name="Full">The same at the height of the action.</param>
    /// <param name="From">How much action it takes until this layer changes.</param>
    private sealed record LayerData(string Name, float[] Calm, float[] Full, float From);

    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
    [JsonSerializable(typeof(Data))]
    private sealed partial class SoundtrackJson : JsonSerializerContext;
}
