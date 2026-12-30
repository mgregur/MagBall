using System.Runtime.InteropServices.JavaScript;
using MagBall.Core;

namespace MagBall.Web;

/// <summary>
/// The browser's local storage. It is shared by everything on the same address, which on GitHub Pages
/// means all projects of one owner, so the names get a prefix.
/// </summary>
public sealed partial class BrowserStorage : IStorage
{
    private const string Prefix = "MagBall/";

    public string? Load(string name)
    {
        try
        {
            return GetItem(Prefix + name);
        }
        catch (JSException)
        {
            return null; // the player has blocked storage. The game still works, but forgets everything
        }
    }

    public void Save(string name, string text)
    {
        try
        {
            SetItem(Prefix + name, text);
        }
        catch (JSException e)
        {
            throw new IOException(e.Message, e);
        }
    }

    [JSImport("load", "storage")]
    private static partial string? GetItem(string key);

    [JSImport("save", "storage")]
    private static partial void SetItem(string key, string value);
}
