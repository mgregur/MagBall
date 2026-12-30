#:property PublishAot=false
#:project ../src/MagBall.Core/MagBall.Core.csproj
// Plays the browser version in a real browser with an empty, temporary profile. Needs tools/serve.cs to be running.
//   dotnet run tools/webcheck.cs -- play  <chrome|edge|firefox> <folder for screenshots> [display scaling] [width x height]
//   dotnet run tools/webcheck.cs -- speed <chrome|edge|firefox> <folder for screenshots> [display scaling] [width x height]
// "play" finishes the first level twice, the second time faster than its ghost, and checks that the result survives a
// reload. Then it smashes the glass in Blast Door with nitro, and tries pausing and full screen. "speed" measures the
// last level.

using System.Diagnostics;
using System.Globalization;
using System.Net.WebSockets;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MagBall.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
bool speed = args[0] == "speed";
string name = args[1], output = Path.GetFullPath(args[2]);
double scaling = args.Length > 3 ? double.Parse(args[3]) : 1;
const string address = "http://localhost:8080/";
const string saved = "localStorage.getItem('MagBall/save.json')";
Directory.CreateDirectory(output);

// Runs before the page's own code: times every frame and listens to what goes to the speakers.
const string spy = """
    window.spy = { times: [], work: [], peak: 0, audio: null, focus: true };
    document.hasFocus = () => spy.focus; // the game pauses in the background, but someone may be working in another window
    const request = window.requestAnimationFrame.bind(window);
    window.requestAnimationFrame = callback => request(time => {
        const start = performance.now();
        callback(time);
        spy.times.push(time);
        spy.work.push(performance.now() - start);
    });
    const connect = AudioNode.prototype.connect;
    AudioNode.prototype.connect = function (target, ...rest) {
        if (target instanceof AudioDestinationNode) {
            const analyser = this.context.createAnalyser();
            connect.call(this, analyser);
            const samples = new Float32Array(analyser.fftSize);
            spy.audio = this.context;
            setInterval(() => {
                analyser.getFloatTimeDomainData(samples);
                for (const sample of samples) spy.peak = Math.max(spy.peak, Math.abs(sample));
            }, 20);
        }
        return connect.call(this, target, ...rest);
    };
    """;

IReadOnlyList<LevelEntry> levels = LevelFile.LoadFolder("levels");
(int width, int height) = speed ? (1920, 1080) : (1280, 720);
if (args.Length > 4) (width, height) = (int.Parse(args[4].Split('x')[0]), int.Parse(args[4].Split('x')[1]));
float ui = 1; // screen pixels per unit of the game's layout, which is 1280 x 720
bool passed = true;

await using Browser browser = name == "firefox" ? new Firefox() : new Chromium(name);
await browser.Start(spy, (int)(width / scaling), (int)(height / scaling), scaling);
await browser.Open(address);
await StartGame();
ui = float.Parse(await browser.Evaluate("Math.min(canvas.width / 1280, canvas.height / 720)"));
Console.WriteLine($"{name}: canvas {await browser.Evaluate("canvas.width + 'x' + canvas.height")}, "
    + await browser.Evaluate("""
        (() => {
            const gl = canvas.getContext('webgl');
            const info = gl.getExtension('WEBGL_debug_renderer_info');
            return 'smooth edges ' + gl.getContextAttributes().antialias + ', ' + gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER);
        })()
        """));

if (speed) await MeasureSpeed();
else await PlayFirstLevel();

foreach (string line in browser.Errors.Concat(browser.Warnings).Distinct()) Console.WriteLine($"  console: {line}");
Expect(browser.Errors.Count == 0, "the console has no errors");
return passed ? 0 : 1;

async Task PlayFirstLevel()
{
    await browser.Screenshot(Path.Combine(output, $"{name}-title.png"));
    // Nothing else has made a sound yet. It fades in, and right after a new build the page is still busy.
    string music = "0.00";
    for (int i = 0; i < 15 && music == "0.00"; i++)
    {
        await Task.Delay(200);
        music = await browser.Evaluate("spy.peak.toFixed(2)");
    }
    Expect(music != "0.00", $"the menu music plays (loudest {music})");
    await Click(260, 380); // Play
    await Task.Delay(300);

    // First a slow run, circling more than once, then R and a run that beats it.
    await Finish("slow", from: 2.5, below: int.MaxValue);
    Result slow = await SavedResult(levels[0]) ?? new Result(null, null, false, null);
    Expect(slow.Time is not null, $"the first level was finished in {slow.Time / 100.0:0.00} s and saved");
    await browser.Key("r", "KeyR", 82);
    await Task.Delay(100);
    await browser.Screenshot(Path.Combine(output, $"{name}-restarted.png"));
    await Finish("fast", from: 0, below: slow.Time ?? 0);
    Result fast = await SavedResult(levels[0]) ?? slow;
    Expect(fast.Time < slow.Time, $"after pressing R, the ghost was beaten in {fast.Time / 100.0:0.00} s: {levels[0].Level.Medals!.Earned(fast.Time)} medal");
    Expect(fast.Ghost != slow.Ghost && Ghost.FromText(fast.Ghost)?.PositionAt(0) is { } start && Vector2.Distance(start, levels[0].Level.Start) < 0.02f,
        "the faster run is the new ghost");
    Expect(fast.Coins == (slow.Coins || fast.Coins) && fast.Layout == levels[0].Layout, $"coin badge {fast.Coins}, and the layout matches this version of the level");
    string result = await browser.Evaluate(saved);

    // A button let go outside the window must not keep the ball swinging.
    await browser.Evaluate("canvas.addEventListener('mouseup', () => { spy.released = true; })");
    await browser.Mouse("down", 20, Css(600));
    if (name != "firefox") // which refuses to move the mouse out of the page
    {
        await browser.Mouse("up", -40, Css(600));
        Expect(await browser.Evaluate("spy.released") == "true", "letting go outside the window is noticed");
    }
    else await browser.Mouse("up", 20, Css(600));

    string audio = await browser.Evaluate("(spy.audio?.state ?? 'none') + ' ' + spy.peak.toFixed(2)");
    Expect(audio.StartsWith("running") && !audio.EndsWith("0.00"), $"grabbing made a sound (audio {audio})");

    await browser.Open(address);
    await StartGame();
    await Task.Delay(300);
    await browser.Screenshot(Path.Combine(output, $"{name}-reloaded.png")); // the title must say Continue
    Expect(await browser.Evaluate(saved) == result, "the result is still there after a reload");
    await Click(260, 454); // Levels
    await Task.Delay(300);
    await browser.Screenshot(Path.Combine(output, $"{name}-levels.png"));
    await PlayBlastDoor();
}

// The level with a repeller, nitro and glass. The push alone isn't enough, so this only works if Space does.
async Task PlayBlastDoor()
{
    LevelEntry level = levels.Single(l => l.Id.StartsWith("w2-08"));
    await FinishEverything();
    await Click(330, 146); // the tab of the second world
    await Task.Delay(200);
    await Click(640, 431); // its eighth level
    await Task.Delay(400);

    (double press, double hold, double margin) = BestSwingAfterGlass(level.Level);
    Console.WriteLine($"  Blast Door: grabbing again after {press:0.00} s and letting go after {hold:0.00} s, give or take {margin:0.00} s");
    int? time = null;
    for (int attempt = 0; attempt < 6 && time is null or 2000; attempt++)
    {
        await browser.Key(" ", "Space", 32, down: true);
        await browser.Mouse("down", Css(900), Css(330));
        var clock = Stopwatch.StartNew();
        await Until(press - 0.1);
        await browser.Mouse("up", Css(900), Css(330));
        await Until(press);
        await browser.Mouse("down", Css(900), Css(330));
        if (attempt == 0) await browser.Screenshot(Path.Combine(output, $"{name}-nitro.png"));
        await Until(hold);
        await browser.Mouse("up", Css(900), Css(330));
        await browser.Key(" ", "Space", 32, down: false);
        await Task.Delay(1500);
        time = (await SavedResult(level))?.Time;
        if (time == 2000) await browser.Key("r", "KeyR", 82);

        async Task Until(double seconds) => await Task.Delay(Math.Max(0, (int)(seconds * 1000 - clock.ElapsedMilliseconds)));
    }
    Expect(time < 2000, $"Blast Door was finished in {time / 100.0:0.00} s, with nitro and through the glass");
    await browser.Screenshot(Path.Combine(output, $"{name}-blast-door.png"));

    await browser.Key("r", "KeyR", 82);
    await Task.Delay(200);
    await browser.Evaluate("spy.focus = false");
    await Task.Delay(200);
    await browser.Evaluate("spy.focus = true");
    await Task.Delay(200);
    await browser.Screenshot(Path.Combine(output, $"{name}-lost-focus.png")); // must be paused
    if (browser is not Chromium chromium) return; // Firefox refuses full screen to a window that is controlled from outside
    await chromium.BringToFront();
    await Task.Delay(500);
    await browser.Key("f", "KeyF", 70);
    await Task.Delay(1500);
    Expect(await browser.Evaluate("document.fullscreenElement !== null") == "true", "F switches to full screen");
    Expect(await browser.Evaluate("Math.abs(canvas.width - Math.round(innerWidth * devicePixelRatio)) <= 1 && Math.abs(canvas.height - Math.round(innerHeight * devicePixelRatio)) <= 1") == "true",
        $"the picture fits the screen: {await browser.Evaluate("canvas.width + 'x' + canvas.height")}");
    await browser.Screenshot(Path.Combine(output, $"{name}-full-screen.png"));
    await browser.Key("f", "KeyF", 70);
    await Task.Delay(1000);
    Expect(await browser.Evaluate("document.fullscreenElement === null") == "true", "F leaves it again");

    // The same with the button in the settings. It is drawn relative to the middle of the window.
    double size = double.Parse(await browser.Evaluate("Math.min(innerWidth / 1280, innerHeight / 720)"));
    double x = double.Parse(await browser.Evaluate("innerWidth / 2")), y = double.Parse(await browser.Evaluate("innerHeight / 2"));
    await ClickAt(x, y + 49 * size); // Settings
    await ClickAt(x + 130 * size, y + 159 * size); // Full screen
    await Task.Delay(1000);
    Expect(await browser.Evaluate("document.fullscreenElement !== null") == "true", "the button in the settings switches to full screen");
    await browser.Screenshot(Path.Combine(output, $"{name}-full-screen-settings.png"));

    async Task ClickAt(double left, double top)
    {
        await browser.Mouse("down", left, top);
        await Task.Delay(80);
        await browser.Mouse("up", left, top);
        await Task.Delay(300);
    }
}

// Pretends that every level was finished in 20 seconds, with a ghost that keeps circling, and opens the level screen.
async Task FinishEverything()
{
    var storage = new TextStorage();
    Progress progress = Progress.Load(storage);
    var ghost = new Ghost();
    for (int i = 0; i < 30 * 20; i++) ghost.Add(new Vector2(-9 + 2.5f * MathF.Cos(i * 0.12f), -3.5f + 2.5f * MathF.Sin(i * 0.12f)));
    foreach (LevelEntry level in levels) progress.Record(level, 2000, false, ghost);
    progress.Save();
    await browser.Evaluate($"localStorage.setItem('MagBall/save.json', {JsonSerializer.Serialize(storage.Text)})");
    await browser.Open(address);
    await StartGame();
    await Click(260, 380); // Levels: there is nothing left to continue with
    await Task.Delay(300);
}

// Plays the first level until the saved time is below the given one.
async Task Finish(string run, double from, int below)
{
    (double hold, double margin) = BestHold(levels[0].Level, from);
    Console.WriteLine($"  {run} run: letting go after {hold:0.00} s, give or take {margin:0.00} s");
    for (int attempt = 0; attempt < 6; attempt++)
    {
        await browser.Mouse("down", Css(515), Css(360));
        var clock = Stopwatch.StartNew();
        await Task.Delay(Math.Max(0, (int)(hold * 1000 - clock.ElapsedMilliseconds)));
        await browser.Mouse("up", Css(515), Css(360));
        double held = clock.Elapsed.TotalSeconds;
        if (attempt == 0) await browser.Screenshot(Path.Combine(output, $"{name}-{run}-flying.png"));
        for (int i = 0; i < 25; i++)
        {
            if ((await SavedResult(levels[0]))?.Time < below)
            {
                Console.WriteLine($"  attempt {attempt + 1}: held for {held:0.00} s");
                await Task.Delay(100);
                await browser.Screenshot(Path.Combine(output, $"{name}-{run}-finished.png"));
                return;
            }
            await Task.Delay(100);
        }
        await browser.Key("r", "KeyR", 82); // it may also have been finished without being faster
        await Task.Delay(100);
    }
}

async Task<Result?> SavedResult(LevelEntry level)
{
    var storage = new TextStorage { Text = await browser.Evaluate(saved) };
    return storage.Text == "" ? null : Progress.Load(storage).Find(level);
}

async Task MeasureSpeed()
{
    await FinishEverything();
    await Click(640, 141); // the tab of the third world
    await Task.Delay(200);
    await Click(1084, 431); // its last and busiest level
    await Task.Delay(500);
    await browser.Evaluate("spy.times.length = spy.work.length = 0");
    // Keep swinging, so the trail and the beam are part of the measurement.
    await browser.Mouse("down", Css(300), Css(360));
    await Task.Delay(10000);
    await browser.Screenshot(Path.Combine(output, $"{name}-speed.png"));
    await browser.Mouse("up", Css(300), Css(360));

    double[] times = JsonSerializer.Deserialize<double[]>(await browser.Evaluate("JSON.stringify(spy.times)"))!;
    double[] work = [.. JsonSerializer.Deserialize<double[]>(await browser.Evaluate("JSON.stringify(spy.work)"))!.Order()];
    double[] gaps = [.. times.Zip(times.Skip(1), (a, b) => b - a).Order()];
    double rate = 1000 * gaps.Length / gaps.Sum();
    Console.WriteLine($"  {rate:0} frames per second. Between frames: median {At(gaps, 0.5):0.0} ms, slowest 1% {At(gaps, 0.99):0.0} ms. "
        + $"Work per frame: median {At(work, 0.5):0.0} ms, slowest 1% {At(work, 0.99):0.0} ms");
    Expect(rate >= 59, "at least 60 frames per second");
}

async Task StartGame()
{
    for (int i = 0; await browser.Evaluate("document.getElementById('play')?.hidden") != "false"; i++)
    {
        if (i == 150 || (i > 20 && browser.Errors.Count > 0)) throw new TimeoutException("The game did not load: " + string.Join("\n", browser.Errors));
        await Task.Delay(100);
    }
    Console.WriteLine($"  ready {await browser.Evaluate("performance.now().toFixed(0)")} ms after opening the page");
    await browser.Evaluate("(() => { const r = play.getBoundingClientRect(); window.at = [r.x + r.width / 2, r.y + r.height / 2]; })()");
    double x = double.Parse(await browser.Evaluate("at[0]")), y = double.Parse(await browser.Evaluate("at[1]"));
    await browser.Mouse("down", x, y);
    await browser.Mouse("up", x, y);
    await Task.Delay(500);
}

async Task Click(double x, double y)
{
    await browser.Mouse("down", Css(x), Css(y));
    await Task.Delay(60);
    await browser.Mouse("up", Css(x), Css(y));
}

double Css(double position) => position * ui / scaling;

double At(double[] sorted, double part) => sorted[(int)((sorted.Length - 1) * part)];

void Expect(bool condition, string what)
{
    Console.WriteLine($"  {(condition ? "ok    " : "FAILED")} {what}");
    passed &= condition;
}

// The middle of the first good stretch of moments at which letting go reaches the exit, or of the longest if none is good.
static (double Hold, double Margin) BestHold(Level level, double from)
{
    var held = new World(level, new Tuning());
    held.TryAttach(level.Anchors[0].Center);
    int best = 0, bestLength = 0, length = 0;
    for (int step = 1; step < 600; step++)
    {
        held.Step();
        World released = held.Clone();
        released.Release();
        while (released.Status == Status.Playing && released.Time < 20) released.Step();
        bool wins = released.Status == Status.Won && step * World.StepSeconds > from;
        if (!wins && bestLength * World.StepSeconds >= 0.12f) break;
        length = wins ? length + 1 : 0;
        if (length > bestLength) (best, bestLength) = (step - length / 2, length);
    }
    return (best * World.StepSeconds, bestLength / 2 * World.StepSeconds);
}

// Pushed off with nitro from the start: when to press again for the anchor behind the glass, and when to let go of it.
static (double Press, double Hold, double Margin) BestSwingAfterGlass(Level level)
{
    var world = new World(level, new Tuning());
    int anchor = level.Anchors.Count - 2; // the repeller comes last
    world.TryAttach(world.AnchorPosition(level.Anchors.Count - 1));
    world.NitroHeld = true;
    while (world.Attached is not null || world.FindTarget(world.AnchorPosition(anchor)) != anchor) world.Step();
    float press = world.Time + 0.1f; // a little late is fine, but too early grabs the other anchor
    while (world.Time < press) world.Step();
    world.TryAttach(world.AnchorPosition(anchor));
    int best = 0, bestLength = 0, length = 0, first = (int)(world.Time / World.StepSeconds);
    for (int step = first; step < first + 600 && world.Status == Status.Playing; step++)
    {
        world.Step();
        World released = world.Clone();
        released.Release();
        while (released.Status == Status.Playing && released.Time < 20) released.Step();
        length = released.Status == Status.Won ? length + 1 : 0;
        if (length > bestLength) (best, bestLength) = (step - length / 2, length);
    }
    return (press, best * World.StepSeconds, bestLength / 2 * World.StepSeconds);
}

/// <summary>Stands in for the browser's storage, to read and write saved data with the game's own code.</summary>
sealed class TextStorage : IStorage
{
    public string? Text { get; set; }
    public string? Load(string name) => Text;
    public void Save(string name, string text) => Text = text;
}

/// <summary>A browser controlled over a web socket. Commands and answers are matched by number.</summary>
abstract class Browser : IAsyncDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly Dictionary<int, TaskCompletionSource<JsonNode>> _waiting = [];
    private readonly string _profile = Directory.CreateTempSubdirectory("magball-browser").FullName;
    private Process? _process;
    private int _last;

    public List<string> Errors { get; } = [];
    public List<string> Warnings { get; } = [];
    protected string Profile => _profile;

    public abstract Task Start(string script, int width, int height, double scaling);
    public abstract Task Open(string url);
    /// <summary>The result as text, empty for null.</summary>
    public abstract Task<string> Evaluate(string expression);
    /// <param name="type">"down" or "up". The mouse moves there first.</param>
    public abstract Task Mouse(string type, double x, double y);
    /// <summary>Presses a key for about three frames, because the game looks once per frame.</summary>
    public async Task Key(string key, string code, int number)
    {
        await Key(key, code, number, down: true);
        await Task.Delay(50);
        await Key(key, code, number, down: false);
    }
    public abstract Task Key(string key, string code, int number, bool down);
    public abstract Task Screenshot(string path);
    protected abstract void OnEvent(string method, JsonNode data);

    protected void Launch(string program, params string[] arguments)
    {
        string[] roots = [Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];
        string path = roots.Select(r => Path.Combine(r, program)).First(File.Exists);
        _process = Process.Start(new ProcessStartInfo(path, arguments) { RedirectStandardError = true, RedirectStandardOutput = true });
        _process!.BeginErrorReadLine(); // otherwise the browser stops once nobody empties its log
        _process.BeginOutputReadLine();
    }

    protected static async Task<T> Retry<T>(Func<Task<T>> action)
    {
        for (int i = 0; ; i++)
        {
            try { return await action(); }
            catch (Exception) when (i < 100) { await Task.Delay(100); }
        }
    }

    protected async Task Connect(string url)
    {
        await _socket.ConnectAsync(new Uri(url), default);
        _ = Task.Run(Listen);
    }

    protected async Task<JsonNode> Send(string method, object parameters)
    {
        var answer = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
        int id = ++_last;
        lock (_waiting) _waiting[id] = answer;
        byte[] message = JsonSerializer.SerializeToUtf8Bytes(new { id, method, @params = parameters });
        await _socket.SendAsync(message, WebSocketMessageType.Text, true, default);
        return await answer.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private async Task Listen()
    {
        var buffer = new byte[1 << 16];
        while (_socket.State == WebSocketState.Open)
        {
            using var message = new MemoryStream();
            WebSocketReceiveResult part;
            do
            {
                try { part = await _socket.ReceiveAsync(buffer, default); }
                catch (WebSocketException) { return; }
                message.Write(buffer, 0, part.Count);
            } while (!part.EndOfMessage);
            if (part.MessageType == WebSocketMessageType.Close) return;

            JsonNode data = JsonNode.Parse(message.ToArray())!;
            if (data["id"] is { } id)
            {
                TaskCompletionSource<JsonNode> answer;
                lock (_waiting) _waiting.Remove((int)id, out answer!);
                if (data["error"] is not null) answer.SetException(new InvalidOperationException(data.ToJsonString()));
                else answer.SetResult(data["result"]!);
            }
            else if (data["method"] is { } method) OnEvent((string)method!, data["params"]!);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _socket.Dispose();
        _process?.Kill(entireProcessTree: true);
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(250); // the browser lets go of its files a moment later
            try { Directory.Delete(_profile, recursive: true); return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}

/// <summary>Chrome and Edge, through the DevTools protocol.</summary>
sealed class Chromium(string name) : Browser
{
    private TaskCompletionSource _loaded = new();

    public override async Task Start(string script, int width, int height, double scaling)
    {
        Launch(name == "edge" ? @"Microsoft\Edge\Application\msedge.exe" : @"Google\Chrome\Application\chrome.exe",
            "--remote-debugging-port=0", $"--user-data-dir={Profile}", "--no-first-run", "--no-default-browser-check",
            // Otherwise a window behind another one draws only once per second.
            "--disable-backgrounding-occluded-windows", "--disable-renderer-backgrounding", "--disable-features=CalculateNativeWinOcclusion",
            "about:blank");
        string port = (await Retry(() => File.ReadAllLinesAsync(Path.Combine(Profile, "DevToolsActivePort"))))[0];
        using var http = new HttpClient();
        JsonArray pages = JsonNode.Parse(await http.GetStringAsync($"http://127.0.0.1:{port}/json/list"))!.AsArray();
        await Connect((string)pages.First(p => (string)p!["type"]! == "page")!["webSocketDebuggerUrl"]!);
        await Send("Page.enable", new { });
        await Send("Runtime.enable", new { });
        await Send("Log.enable", new { });
        await Send("Page.addScriptToEvaluateOnNewDocument", new { source = script });
        await Send("Emulation.setDeviceMetricsOverride", new { width, height, deviceScaleFactor = scaling, mobile = false });
    }

    /// <summary>Also goes back to the real size of the window, because full screen is refused to a simulated one.</summary>
    public async Task BringToFront()
    {
        await Send("Page.bringToFront", new { });
        await Send("Emulation.clearDeviceMetricsOverride", new { });
    }

    public override async Task Open(string url)
    {
        _loaded = new TaskCompletionSource();
        await Send("Page.navigate", new { url });
        await _loaded.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    public override async Task<string> Evaluate(string expression)
    {
        JsonNode answer = await Send("Runtime.evaluate", new { expression = $"String(({expression}) ?? '')", returnByValue = true });
        if (answer["exceptionDetails"] is { } problem) throw new InvalidOperationException(problem.ToJsonString());
        return (string)answer["result"]!["value"]!;
    }

    public override async Task Mouse(string type, double x, double y)
    {
        await Send("Input.dispatchMouseEvent", new { type = "mouseMoved", x, y, buttons = type == "down" ? 0 : 1 });
        await Send("Input.dispatchMouseEvent", new { type = type == "down" ? "mousePressed" : "mouseReleased", x, y, button = "left", buttons = type == "down" ? 1 : 0, clickCount = 1 });
    }

    public override Task Key(string key, string code, int number, bool down) =>
        Send("Input.dispatchKeyEvent", new { type = down ? "keyDown" : "keyUp", key, code, windowsVirtualKeyCode = number });

    public override async Task Screenshot(string path)
    {
        JsonNode answer = await Send("Page.captureScreenshot", new { format = "png" });
        await File.WriteAllBytesAsync(path, Convert.FromBase64String((string)answer["data"]!));
    }

    protected override void OnEvent(string method, JsonNode data)
    {
        if (method == "Page.loadEventFired") _loaded.TrySetResult();
        else if (method == "Runtime.exceptionThrown") Errors.Add(data["exceptionDetails"]!.ToJsonString());
        else if (method == "Runtime.consoleAPICalled" && (string)data["type"]! is "error" or "assert") Errors.Add(data["args"]!.ToJsonString());
        else if (method == "Runtime.consoleAPICalled" && (string)data["type"]! == "warning") Warnings.Add(data["args"]!.ToJsonString());
        else if (method == "Log.entryAdded" && (string)data["entry"]!["level"]! is "error" or "warning")
            ((string)data["entry"]!["level"]! == "error" ? Errors : Warnings).Add((string)data["entry"]!["text"]!);
    }
}

/// <summary>Firefox, through WebDriver BiDi.</summary>
sealed class Firefox : Browser
{
    private string _page = "";

    public override async Task Start(string script, int width, int height, double scaling)
    {
        File.WriteAllText(Path.Combine(Profile, "user.js"), $"user_pref(\"layout.css.devPixelsPerPx\", \"{scaling}\");");
        Launch(@"Mozilla Firefox\firefox.exe", "--remote-debugging-port=0", "--profile", Profile, "--no-remote", "--new-instance",
            "--width", $"{width}", "--height", $"{height + 100}", "about:blank");
        string server = await Retry(() => File.ReadAllTextAsync(Path.Combine(Profile, "WebDriverBiDiServer.json")));
        JsonNode at = JsonNode.Parse(server)!;
        await Connect($"ws://{at["ws_host"]}:{at["ws_port"]}/session");
        await Send("session.new", new { capabilities = new { } });
        await Send("session.subscribe", new { events = new[] { "log.entryAdded" } });
        _page = (string)(await Send("browsingContext.getTree", new { }))["contexts"]![0]!["context"]!;
        await Send("script.addPreloadScript", new { functionDeclaration = $"() => {{ {script} }}" });
        // With other scalings Firefox never answers this, so there the window keeps roughly the size it got above.
        if (scaling == 1) await Send("browsingContext.setViewport", new { context = _page, viewport = new { width, height } });
    }

    public override Task Open(string url) => Send("browsingContext.navigate", new { context = _page, url, wait = "complete" });

    public override async Task<string> Evaluate(string expression)
    {
        JsonNode answer = await Send("script.evaluate", new { expression = $"String(({expression}) ?? '')", target = new { context = _page }, awaitPromise = false });
        if (answer["exceptionDetails"] is { } problem) throw new InvalidOperationException(problem.ToJsonString());
        return (string)answer["result"]!["value"]!;
    }

    public override Task Mouse(string type, double x, double y) => Send("input.performActions", new
    {
        context = _page,
        actions = new[]
        {
            new
            {
                type = "pointer", id = "mouse",
                actions = new object[]
                {
                    new { type = "pointerMove", x = (int)Math.Round(x), y = (int)Math.Round(y) },
                    type == "down" ? new { type = "pointerDown", button = 0 } : new { type = "pointerUp", button = 0 },
                },
            },
        },
    });

    public override Task Key(string key, string code, int number, bool down) => Send("input.performActions", new
    {
        context = _page,
        actions = new[]
        {
            new
            {
                type = "key", id = "keyboard",
                actions = new object[] { new { type = down ? "keyDown" : "keyUp", value = key } },
            },
        },
    });

    public override async Task Screenshot(string path)
    {
        JsonNode answer = await Send("browsingContext.captureScreenshot", new { context = _page });
        await File.WriteAllBytesAsync(path, Convert.FromBase64String((string)answer["data"]!));
    }

    protected override void OnEvent(string method, JsonNode data)
    {
        if (method == "log.entryAdded" && (string)data["level"]! is "error" or "warn")
            ((string)data["level"]! == "error" ? Errors : Warnings).Add((string?)data["text"] ?? data.ToJsonString());
    }
}
