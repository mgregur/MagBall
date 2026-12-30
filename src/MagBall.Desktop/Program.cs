using MagBall.Core;
using MagBall.Desktop;
using MagBall.Game;
using Raylib_cs;

// "--check <folder>" runs a script in a hidden window, saves screenshots there and leaves real progress alone.
string? checkFolder = args is ["--check", var folder] ? Path.GetFullPath(folder) : null;
// "--levels <folder>" plays other levels, all of them open, and saves nothing. For trying things out.
string? tryFolder = args is ["--levels", var other] ? Path.GetFullPath(other) : null;

string saveFolder = checkFolder ?? Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MagBall");
if (checkFolder is not null)
{
    Directory.CreateDirectory(checkFolder);
    File.Delete(Path.Combine(checkFolder, Progress.SaveName));
}

ConfigFlags flags = ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow;
flags |= checkFolder is null ? ConfigFlags.VSyncHint : ConfigFlags.HiddenWindow;
Raylib.SetConfigFlags(flags);
Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
Raylib.InitWindow(1280, 720, "MagBall");
Raylib.SetWindowMinSize(800, 450);
Raylib.SetExitKey(KeyboardKey.Null); // Esc pauses instead of closing the game

IReadOnlyList<LevelEntry> levels = LevelFile.LoadFolder(tryFolder ?? Path.Combine(AppContext.BaseDirectory, "levels"));
var platform = new Platform(Path.Combine(AppContext.BaseDirectory, "assets"), CanQuit: true, Sliders: true, Raylib.ToggleBorderlessWindowed, GraphicsCard.SuggestedQuality);
Progress progress = Progress.Load(tryFolder is null ? new FileStorage(saveFolder) : new MemoryStorage());
if (tryFolder is not null)
    foreach (LevelEntry level in levels) progress.Record(level, 99999, false, new Ghost());
var app = new App(levels, progress, platform);
if (checkFolder is not null)
{
    Check.Run(app, levels, platform, checkFolder);
}
else
{
    app.EnableSound();
    while (app.Running && !Raylib.WindowShouldClose()) app.Frame(FrameInput.Read(), Raylib.GetFrameTime());
}

app.Unload();
Raylib.CloseWindow();
