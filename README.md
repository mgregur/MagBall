# MagBall
Web build: https://mgregur.github.io/MagBall/

Swing a ball around anchor points in space, dodge the mines and reach the exit ring. The game is a series of
levels, and finishing one opens the next two. Beat the medal times and the ghost of your own best run. Collecting all
coins of a level in one run is an extra challenge.

- Play: `dotnet run --project src/MagBall.Desktop`
- Play in the browser: see below
- Tests: `dotnet test -c Release`, which takes about five minutes. For every level these check that it can be finished,
  also with all coins, that one swing isn't enough (except in the first), that nothing touches the ring around an
  anchor, and that the last jump leaves at least 0.15 s for letting go. The solver also has to reach every gold
  time, and a simulated player who misses each moment by about 0.04 s has to finish at least every third try. For one
  world only, add `--filter DisplayName~w2-`.
- Try the small test level for each mechanic, or any other folder of levels. Everything is open and nothing is saved:
  `dotnet run --project src/MagBall.Desktop -- --levels tests/levels`
- UI check in a hidden window, with screenshots:
  `dotnet run --project src/MagBall.Desktop -- --check <folder>`

Controls: hold left mouse to swing, hold right mouse or Space for nitro, `R` restarts, `Esc` or `P` pauses, `F` switches
to full screen. `Enter` continues with the next level. `F1` shows sliders for the physics, whose defaults are in
`src/MagBall.Core/Tuning.cs`. The settings have the volumes, and switches for the ghost, the screen shake, the glow and the controls
shown next to the level.

"Graphics" in the settings changes how much the picture costs, never how the game plays. High draws the scene with up to
four times the pixels and looks at it through a lens that bends around shock waves. Medium and Low leave that out and use
fewer lights and a coarser glow. Until you choose, the browser starts with High, and so does Windows,
except on a built-in graphics card, where it starts with Medium.

Results, ghosts and settings are saved in `%LocalAppData%\MagBall\save.json`. Delete it to start over. The browser
version keeps them in the browser's local storage and has no sliders. When the layout of a level or the physics change,
its best time, medal and ghost are dropped, but it stays finished and keeps its coin badge. After changing the formulas
in `World.cs`, raise `Rules` in `Fingerprint.cs` for that.

## Projects

- `src/MagBall.Core`: the simulation, levels and progress, without any graphics.
- `src/MagBall.Game`: everything both versions share, like drawing, menus and sound.
- `src/MagBall.Desktop`: the Windows program.
- `src/MagBall.Web`: the browser version.
- `tools/Audio`: makes the music and the sound effects.
- `assets`: the font (Oxanium, with its licence), the sound effects and the music.

All sound is made by a small synthesizer in `tools/Audio`:

    dotnet run -c Release --project tools/Audio -- music     # or: music world2
    dotnet run -c Release --project tools/Audio -- sounds    # or: sounds coin

A piece of music consists of layers, like drums and melody. The game mixes them while it plays (`Soundtrack.cs`): quiet
before the start, full while the nitro burns. A `.json` file next to them says how, and which chord is played when, so
that grabs and coins sound in tune. To use other music, put a file named `menu`, `world1`, `world2` or `world3` into
`assets/music`. It can be an `.ogg`, `.mp3` or `.wav` file, and is played instead of the layers. Then delete those, so that
players don't have to download them.

There are no pictures or models. Shaders paint the skies, and the shapes are built when the game starts, all in
`src/MagBall.Game`:

| File | What it draws |
| --- | --- |
| `Theme.cs` | The colours of each world |
| `Backdrop.cs`, `Space.cs` | The skies, and the grid and fence around the level |
| `Shapes.cs`, `Solids.cs`, `Lights.cs` | Walls, mines, magnets, coins and nitro, and the light that falls on them |
| `Energy.cs`, `EnergyShaders.cs`, `Trail.cs` | Ball, trail, beams, portals, wells and the exit |
| `Effects.cs`, `Feedback.cs` | Sparks and shock waves, and when they appear |
| `Glow.cs`, `Lens.cs` | The light around bright things, and the last step on High |
| `Ui.cs`, `UiShapes.cs`, `Logo.cs`, `LevelPreview.cs` | The menus |

The shaders have to work in the older language of browsers too, which reserves more words. If one doesn't compile, the
game stops with an error, so also start the browser version after changing one.

## Browser version

This needs the WebAssembly tools of .NET once: `dotnet workload install wasm-tools`.

1. Build: `dotnet publish src/MagBall.Web -c Release`
2. Serve: `dotnet run tools/serve.cs`, then open <http://localhost:8080>. Opening `index.html` as a file doesn't work.

While it is being served, these play it in a real browser (`chrome`, `edge` or `firefox`) with an empty profile and
save screenshots. The last number is the display scaling.

- Finish the first level, beat the ghost of that run, reload, smash some glass, and check sound, saving, pausing, full
  screen (not in Firefox) and the console:
  `dotnet run tools/webcheck.cs -- play firefox <folder> 1.5`
- Measure the frame rate at 1920 x 1080: `dotnet run tools/webcheck.cs -- speed chrome <folder>`

### On GitHub Pages

The page is built on this PC and then uploaded:

    dotnet run tools/publish.cs            # builds and tests, uploads nothing
    dotnet run tools/publish.cs -- push    # the same, and then uploads it

It publishes the files as they are on this PC, committed or not, to the branch `gh-pages`. The repository needs one setting
for this: Settings > Pages > Source > Deploy from a branch > `gh-pages`, `/ (root)`.

GitHub can do the same on its own computers, as described in `.github/workflows/pages.yml`. For that, set the source to
GitHub Actions and start it on the Actions tab.

## Making levels

Every `.json` file in `levels` is a level, played in file name order. The names start with the world, like
`w1-05-drifters`. The centre of the level is `[0, 0]`, x goes right and y goes up. Leaving the play area restarts the
level.

| Field | Meaning |
| --- | --- |
| `name`, `hint` | Title, and an optional line of text at the bottom of the screen |
| `size` | Width and height, `[30, 18]` if left out |
| `start`, `exit` | Positions `[x, y]` |
| `launch` | Optional speed `[x, y]` the ball gets when the first anchor is grabbed |
| `coins`, `nitro` | Lists of positions `[x, y]` |
| `anchors` | List of `[x, y]`, or `[x, y, toX, toY, seconds]` for one that travels there and back in that time. At most 4 units per second, which is distance x 3.14 / seconds |
| `repellers` | The same two forms. They push the ball away instead. A level needs at least one anchor or repeller |
| `wells` | Areas that pull the ball in: a list of `[x, y, radius, strength]`. Strength 14 and a radius of 3 to 4 are normal |
| `portals` | One `[x1, y1, x2, y2]` for each pair, two pairs at most |
| `walls` | List of `[x, y, width, height]`, where x and y are the middle. The ball bounces off |
| `breakable` | Like `walls`, but shatters when hit fast while burning nitro |
| `hazards` | Mines: a list of `[x, y, radius]`. Touching one restarts the level |
| | A mine that drifts is `[x, y, radius, toX, toY, seconds]`, with the time for going there and back |
| `medals` | Times in seconds: `[bronze, silver, gold]` |

Progress is stored by file name, so renaming a level file forgets its result.

`dotnet run -c Release tools/medals.cs` lets the solver look for the fastest run of every level and suggests medal times
from it. Add part of a file name to do this for one level only.
