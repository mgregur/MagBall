// Generates the music and the sound effects of the game. The files are committed, so this is only needed after changing
// something here. Run from the folder of the project:
//   dotnet run -c Release --project tools/Audio -- music  [part of a name] [folder for a finished mix as WAV]
//   dotnet run -c Release --project tools/Audio -- sounds [part of a name] [folder for WAV files]

using System.Globalization;
using Audio;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
string kind = args.ElementAtOrDefault(0) ?? "", wanted = args.ElementAtOrDefault(1) ?? "";
string? preview = args.ElementAtOrDefault(2);

if (kind == "music")
{
    string folder = Path.Combine("assets", "music");
    Directory.CreateDirectory(folder);
    if (preview is not null) Directory.CreateDirectory(preview);
    (string Name, Func<Score> Compose)[] pieces = [("menu", Menu.Compose), ("world1", Orbit.Compose), ("world2", Polarity.Compose), ("world3", Warp.Compose)];
    foreach ((string name, Func<Score> compose) in pieces)
        if (name.Contains(wanted)) compose().Save(folder, preview);
    return 0;
}

if (kind == "sounds")
{
    string folder = Path.Combine("assets", "sounds");
    Directory.CreateDirectory(folder);
    if (preview is not null) Directory.CreateDirectory(preview);
    Sfx.Save(folder, wanted, preview);
    return 0;
}

Console.WriteLine("Say what to generate: music or sounds");
return 1;
