using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Sound effects and music. Creating this opens the audio device, which browsers only allow after a click.</summary>
public sealed class Sounds
{
    private static readonly string[] Names =
    [
        "grab", "grab-note", "release", "repel", "wall", "glass", "coin", "pickup", "portal", "miss", "ignite",
        "lost", "finish", "bronze", "silver", "gold", "button",
    ];

    // The note that tools/Audio gave to the effects with a melody: the A above the middle C.
    private const int Recorded = 69;

    // How often the same effect can be heard at once. Without this, a quick second coin would cut off the first.
    private const int Copies = 4;

    // A plain file with the name of a track is played instead of the layered music, so anyone can use their own.
    private static readonly string[] OwnMusic = [".ogg", ".mp3", ".wav"];

    private readonly Dictionary<string, Sound[]> _effects;
    private readonly Dictionary<string, int> _next = [];
    private readonly Random _random = new();
    private readonly string _assets;
    private readonly Settings _settings;
    private readonly Music _nitro;
    private Soundtrack? _soundtrack;
    private Music? _music;
    private string? _track, _wanted;
    private float _musicFade, _nitroFade, _ducked;
    private string? _later;
    private float _laterIn;
    private bool _silent;

    public Sounds(string assets, Settings settings)
    {
        Raylib.InitAudioDevice();
        _assets = assets;
        _settings = settings;
        _effects = Names.ToDictionary(name => name, name =>
        {
            Sound sound = Raylib.LoadSound(Path.Combine(assets, "sounds", name + ".qoa"));
            return (Sound[])[sound, .. Enumerable.Range(1, Copies - 1).Select(_ => Raylib.LoadSoundAlias(sound))];
        });
        _nitro = Raylib.LoadMusicStream(Path.Combine(assets, "sounds", "nitro.qoa"));
    }

    /// <param name="pitch">2 is an octave higher, and twice as fast.</param>
    /// <param name="side">From -1, left, to 1, right.</param>
    public void Play(string name, float volume = 1f, float pitch = 1f, float side = 0f)
    {
        int copy = _next[name] = (_next.GetValueOrDefault(name) + 1) % Copies;
        Sound sound = _effects[name][copy];
        Raylib.SetSoundVolume(sound, volume * Loudness(_settings.EffectsVolume));
        Raylib.SetSoundPitch(sound, pitch);
        Raylib.SetSoundPan(sound, Pan(side));
        Raylib.PlaySound(sound);
    }

    /// <summary>The same, but never twice exactly alike. For knocks and crashes, which would otherwise sound like a machine.</summary>
    public void PlayVaried(string name, float volume = 1f, float side = 0f) =>
        Play(name, volume * (0.92f + 0.08f * _random.NextSingle()), 0.94f + 0.12f * _random.NextSingle(), side);

    /// <summary>Plays a note of the chord that the music is at.</summary>
    /// <param name="step">Notes further up the chord.</param>
    public void PlayNote(string name, int step, float volume = 1f, float side = 0f)
    {
        // Starting a fourth below keeps the first notes close to how they were recorded.
        int key = _soundtrack?.Note(Recorded - 5, step) ?? Recorded + step * 4;
        Play(name, volume, MathF.Pow(2f, (key - Recorded) / 12f), side);
    }

    /// <summary>Plays an effect that is a whole chord, moved to the bass note of the music.</summary>
    public void PlayChord(string name, float volume = 1f)
    {
        int key = _soundtrack?.Root(Recorded - 5) ?? Recorded;
        Play(name, volume, MathF.Pow(2f, (key - Recorded) / 12f));
    }

    /// <summary>The ball exploded: the music sounds dull for a moment, as if the player's ears were ringing.</summary>
    public void Stun() => _soundtrack?.Muffle();

    /// <summary>Plays the finish sound, and the medal once that has made room for it. The music steps back for both.</summary>
    public void Celebrate(Medal medal)
    {
        PlayChord("finish");
        _ducked = medal == Medal.None ? 1.2f : 2.4f;
        if (medal == Medal.None) return;
        _later = medal.ToString().ToLowerInvariant();
        _laterIn = 0.55f;
    }

    /// <summary>Changes to this piece of music. The one that is already playing just goes on.</summary>
    public void ChooseMusic(string track) => _wanted = track;

    /// <summary>Music is calculated in small pieces, so this has to be called every frame.</summary>
    /// <param name="action">How exciting the moment is, from 0 to 1. The music gets fuller with it.</param>
    /// <param name="burning">How fast the ball is while it burns nitro, or null if it doesn't.</param>
    /// <param name="paused">Lets the music sound as if it came from the next room.</param>
    /// <param name="silent">The game is in the background.</param>
    public void Update(float seconds, float action, float? burning, bool paused, bool silent)
    {
        if (silent != _silent)
        {
            _silent = silent;
            if (silent) _soundtrack?.Pause();
            else _soundtrack?.Resume();
            if (_music is { } own)
            {
                if (silent) Raylib.PauseMusicStream(own);
                else Raylib.ResumeMusicStream(own);
            }
        }
        UpdateNitro(seconds, silent ? null : burning);
        if (silent) return;

        if (_later is not null && (_laterIn -= seconds) <= 0)
        {
            PlayChord(_later);
            _later = null;
        }

        if (_track != _wanted)
        {
            _musicFade -= seconds * 3f;
            if (_track is null || _musicFade <= 0) StartMusic();
        }
        else _musicFade = MathF.Min(1f, _musicFade + seconds * 2f);

        _ducked = MathF.Max(0f, _ducked - seconds);
        // Quieter than the effects, which tell the player something.
        float volume = 0.95f * MathF.Max(0f, _musicFade) * (1f - 0.6f * MathF.Min(1f, _ducked)) * Loudness(_settings.MusicVolume);
        _soundtrack?.Update(seconds, action, paused, volume);
        if (_music is not { } music) return;
        Raylib.SetMusicVolume(music, paused ? volume * 0.5f : volume);
        Raylib.UpdateMusicStream(music);
    }

    public void Unload()
    {
        StopMusic();
        Raylib.UnloadMusicStream(_nitro);
        foreach (Sound[] copies in _effects.Values)
        {
            foreach (Sound alias in copies[1..]) Raylib.UnloadSoundAlias(alias);
            Raylib.UnloadSound(copies[0]);
        }
        Raylib.CloseAudioDevice();
    }

    private void StartMusic()
    {
        StopMusic();
        _track = _wanted;
        _musicFade = 0f;
        string folder = Path.Combine(_assets, "music");
        string? own = OwnMusic.Select(format => Path.Combine(folder, _track + format)).FirstOrDefault(File.Exists);
        if (own is null)
        {
            _soundtrack = Soundtrack.Load(folder, _track!);
            return;
        }
        _music = Raylib.LoadMusicStream(own);
        Raylib.PlayMusicStream(_music.Value);
    }

    private void StopMusic()
    {
        _soundtrack?.Unload();
        _soundtrack = null;
        if (_music is { } music) Raylib.UnloadMusicStream(music);
        _music = null;
    }

    private void UpdateNitro(float seconds, float? burning)
    {
        if (burning is not null && _nitroFade <= 0f) Play("ignite");
        _nitroFade = Math.Clamp(_nitroFade + (burning is not null ? 14f : -8f) * seconds, 0f, 1f);
        if (_nitroFade <= 0f)
        {
            Raylib.StopMusicStream(_nitro);
            return;
        }
        if (!Raylib.IsMusicStreamPlaying(_nitro)) Raylib.PlayMusicStream(_nitro);
        Raylib.SetMusicVolume(_nitro, 0.8f * _nitroFade * Loudness(_settings.EffectsVolume));
        if (burning is { } speed) Raylib.SetMusicPitch(_nitro, 0.85f + 0.4f * MathF.Min(1f, speed / 22f)); // the engine revs up
        Raylib.UpdateMusicStream(_nitro);
    }

    /// <summary>Never completely to one side, which is unpleasant with headphones.</summary>
    private static float Pan(float side) => 0.6f * Math.Clamp(side, -1f, 1f);

    /// <summary>Ears hear steps in loudness, not in amplitude. Squaring makes the middle of the slider sound like half.</summary>
    private static float Loudness(float slider) => slider * slider;
}
