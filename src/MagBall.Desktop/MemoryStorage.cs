using MagBall.Core;

namespace MagBall.Desktop;

/// <summary>Forgets everything when the program ends.</summary>
public sealed class MemoryStorage : IStorage
{
    public string? Load(string name) => null;
    public void Save(string name, string text) { }
}
