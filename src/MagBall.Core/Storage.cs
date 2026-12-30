namespace MagBall.Core;

/// <summary>Keeps pieces of text by name: files on Windows, the page's local storage in a browser.</summary>
public interface IStorage
{
    /// <summary>Returns null if nothing was saved under this name.</summary>
    string? Load(string name);

    /// <exception cref="IOException">It could not be saved.</exception>
    void Save(string name, string text);
}
