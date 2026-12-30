using System.Text.Json;
using System.Text.Json.Serialization;

namespace MagBall.Core;

/// <summary>What the player has achieved in a finished level.</summary>
/// <param name="Time">Best time in hundredths of a second. Null if the level has changed since.</param>
/// <param name="Ghost">The path of the best run.</param>
/// <param name="Coins">All coins were collected in one run, which can be a different one from the best.</param>
/// <param name="Layout">Fingerprint of the level that the time belongs to.</param>
public sealed record Result(int? Time, string? Ghost, bool Coins, string? Layout);

/// <summary>How much the graphics may cost. It never changes how the game plays.</summary>
public enum Quality { Low, Medium, High }

public sealed class Settings
{
    public float MusicVolume { get; set; } = 0.7f;
    public float EffectsVolume { get; set; } = 1f;
    public bool Ghost { get; set; } = true;
    public bool ScreenShake { get; set; } = true;
    public bool Glow { get; set; } = true;

    /// <summary>Shows the keys next to the level while playing.</summary>
    public bool Controls { get; set; } = true;

    /// <summary>Null until the player chooses one. The game then picks what suits the graphics card.</summary>
    public Quality? Quality { get; set; }
}

/// <summary>Results per finished level and the settings, kept as one piece of JSON.</summary>
public sealed partial class Progress
{
    public const string SaveName = "save.json";

    private readonly IStorage _storage;
    private readonly SaveData _data;

    private Progress(IStorage storage, SaveData data)
    {
        _storage = storage;
        _data = data;
    }

    private sealed class SaveData
    {
        public Dictionary<string, Result> Levels { get; set; } = [];
        public Settings Settings { get; set; } = new();
    }

    // The browser build removes unused code, so JSON can't look up types while the game runs.
    [JsonSerializable(typeof(SaveData))]
    private sealed partial class ProgressJson : JsonSerializerContext;

    public Settings Settings => _data.Settings;

    public static Progress Load(IStorage storage)
    {
        if (storage.Load(SaveName) is not { } text) return new Progress(storage, new SaveData());
        try
        {
            SaveData? data = JsonSerializer.Deserialize(text, ProgressJson.Default.SaveData);
            if (data?.Levels is null || data.Settings is null || data.Levels.ContainsValue(null!))
                throw new JsonException("Part of the saved data is missing.");
            return new Progress(storage, data);
        }
        catch (JsonException)
        {
            // Keep the unreadable text, so starting over doesn't destroy it.
            try
            {
                storage.Save(SaveName + ".bad", text);
            }
            catch (IOException)
            {
                // Not worth keeping the game from starting.
            }
            return new Progress(storage, new SaveData());
        }
    }

    /// <summary>The result of a finished level, without the time and ghost if those were for an older layout.</summary>
    public Result? Find(LevelEntry level)
    {
        Result? saved = _data.Levels.GetValueOrDefault(level.Id);
        return saved is null || saved.Layout == level.Layout ? saved : saved with { Time = null, Ghost = null };
    }

    public bool IsFinished(LevelEntry level) => _data.Levels.ContainsKey(level.Id);

    public Medal MedalFor(LevelEntry level) => level.Level.Medals?.Earned(Find(level)?.Time) ?? Medal.None;

    /// <summary>A level is open once one of the two before it is finished, so a single hard level never blocks the game.</summary>
    public bool IsUnlocked(IReadOnlyList<LevelEntry> levels, int index) =>
        index == 0 || IsFinished(levels[index]) || IsFinished(levels[index - 1]) || (index > 1 && IsFinished(levels[index - 2]));

    /// <summary>Remembers a finished run. Returns false if it improved nothing, so there is nothing to save.</summary>
    /// <param name="time">In hundredths of a second, so that only a difference the player can see counts as better.</param>
    public bool Record(LevelEntry level, int time, bool allCoins, Ghost ghost)
    {
        Result? old = Find(level);
        bool faster = old?.Time is not { } best || time < best;
        bool newCoins = allCoins && old?.Coins != true;
        if (!faster && !newCoins) return false;

        _data.Levels[level.Id] = new Result(
            faster ? time : old!.Time, faster ? ghost.ToText() : old!.Ghost, newCoins || old?.Coins == true, level.Layout);
        return true;
    }

    /// <exception cref="IOException">It could not be saved.</exception>
    public void Save() => _storage.Save(SaveName, JsonSerializer.Serialize(_data, ProgressJson.Default.SaveData));
}
