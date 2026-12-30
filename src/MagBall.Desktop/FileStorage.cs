using MagBall.Core;

namespace MagBall.Desktop;

/// <summary>One file per name in a folder, which is created when something is saved.</summary>
public sealed class FileStorage(string folder) : IStorage
{
    public string? Load(string name)
    {
        string path = Path.Combine(folder, name);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public void Save(string name, string text)
    {
        string path = Path.Combine(folder, name);
        try
        {
            Directory.CreateDirectory(folder);
            // Write next to the real file and swap, so a crash can't leave half a file behind.
            File.WriteAllText(path + ".tmp", text);
            File.Move(path + ".tmp", path, overwrite: true);
        }
        catch (UnauthorizedAccessException e)
        {
            throw new IOException(e.Message, e);
        }
    }
}
