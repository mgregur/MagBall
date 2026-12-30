using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Sound effects and music. Creating this opens the audio device, which browsers only allow after a click.</summary>
public sealed class Sounds
{
    private static readonly string[] Names =
    [
        "grab", "release", "repel", "wall", "glass", "coin", "pickup", "portal", "lost", "finish",
        "bronze", "silver", "gold", "button",
    ];

    // The first one that exists is played, so music can be replaced by a file of any of these kinds.
    private static readonly string[] MusicFormats = [".ogg", ".mp3", ".wav", ".qoa"];

    private readonly Dictionary<string, Sound> _effects;
    private readonly string _assets;
    private readonly Settings _settings;
    private readonly Music _nitro;
    private Music? _music;
    private string? _track, _wanted;
    private float _musicFade, _nitroFade;
    private string? _later;
    private float _laterIn;
    private bool _silent;

    public Sounds(string assets, Settings settings)
    {
        Raylib.InitAudioDevice();
        _assets = assets;
        _settings = settings;
        _effects = Names.ToDictionary(name => name, name => Raylib.LoadSound(Path.Combine(assets, "sounds", name + ".wav")));
        _nitro = Raylib.LoadMusicStream(Path.Combine(assets, "sounds", "nitro.wav"));
    }

    public void Play(string name, float volume = 1f)
    {
        Sound sound = _effects[name];
        Raylib.SetSoundVolume(sound, volume * Loudness(_settings.EffectsVolume));
        Raylib.PlaySound(sound);
    }

    /// <summary>Plays the sound of a medal once the finish sound has made room for it.</summary>
    public void PlayLater(Medal medal)
    {
        if (medal == Medal.None) return;
        _later = medal.ToString().ToLowerInvariant();
        _laterIn = 0.45f;
    }

    /// <summary>Changes to this piece of music. The one that is already playing just goes on.</summary>
    public void ChooseMusic(string track) => _wanted = track;

    /// <summary>Music is read in small pieces, so this has to be called every frame.</summary>
    /// <param name="silent">The game is in the background.</param>
    public void Update(float seconds, bool burning, bool silent)
    {
        if (silent != _silent && _music is { } playing)
        {
            if (silent) Raylib.PauseMusicStream(playing);
            else Raylib.ResumeMusicStream(playing);
        }
        _silent = silent;
        UpdateNitro(seconds, burning && !silent);
        if (silent) return;

        if (_later is not null && (_laterIn -= seconds) <= 0)
        {
            Play(_later);
            _later = null;
        }

        if (_track != _wanted)
        {
            _musicFade -= seconds * 3f;
            if (_music is null || _musicFade <= 0) StartMusic();
        }
        else _musicFade = MathF.Min(1f, _musicFade + seconds * 2f);

        if (_music is not { } music) return;
        // Quieter than the effects, which tell the player something.
        Raylib.SetMusicVolume(music, 0.55f * MathF.Max(0f, _musicFade) * Loudness(_settings.MusicVolume));
        Raylib.UpdateMusicStream(music);
    }

    public void Unload()
    {
        if (_music is { } music) Raylib.UnloadMusicStream(music);
        Raylib.UnloadMusicStream(_nitro);
        foreach (Sound sound in _effects.Values) Raylib.UnloadSound(sound);
        Raylib.CloseAudioDevice();
    }

    private void StartMusic()
    {
        if (_music is { } old) Raylib.UnloadMusicStream(old);
        _track = _wanted;
        _musicFade = 0f;
        string? file = MusicFormats.Select(format => Path.Combine(_assets, "music", _track + format)).FirstOrDefault(File.Exists);
        _music = file is null ? null : Raylib.LoadMusicStream(file);
        if (_music is { } music) Raylib.PlayMusicStream(music);
    }

    private void UpdateNitro(float seconds, bool burning)
    {
        _nitroFade = Math.Clamp(_nitroFade + (burning ? 14f : -8f) * seconds, 0f, 1f);
        if (_nitroFade <= 0f)
        {
            Raylib.StopMusicStream(_nitro);
            return;
        }
        if (!Raylib.IsMusicStreamPlaying(_nitro)) Raylib.PlayMusicStream(_nitro);
        Raylib.SetMusicVolume(_nitro, 0.6f * _nitroFade * Loudness(_settings.EffectsVolume));
        Raylib.UpdateMusicStream(_nitro);
    }

    /// <summary>Ears hear steps in loudness, not in amplitude. Squaring makes the middle of the slider sound like half.</summary>
    private static float Loudness(float slider) => slider * slider;
}
