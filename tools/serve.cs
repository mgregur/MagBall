#:sdk Microsoft.NET.Sdk.Web
#:property PublishAot=false
// Serves the published browser version on this PC only. Run with: dotnet run tools/serve.cs
// Another folder (full path) and port can be given: dotnet run tools/serve.cs -- <folder> <port>

using Microsoft.Extensions.FileProviders;

// Web programs start in the folder of this file instead of the one you are in.
string tools = (string)AppContext.GetData("EntryPointFileDirectoryPath")!;
string folder = args.ElementAtOrDefault(0)
    ?? Path.GetFullPath(Path.Combine(tools, "../src/MagBall.Web/bin/Release/net10.0/browser-wasm/AppBundle"));
string address = $"http://localhost:{args.ElementAtOrDefault(1) ?? "8080"}";
if (!File.Exists(Path.Combine(folder, "index.html")))
{
    Console.WriteLine("Nothing to serve yet. First run: dotnet publish src/MagBall.Web -c Release");
    return 1;
}

WebApplicationBuilder builder = WebApplication.CreateBuilder();
builder.WebHost.UseUrls(address);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddResponseCompression(options =>
{
    // Roughly what GitHub Pages does.
    options.MimeTypes = ["text/html", "text/javascript", "application/json", "application/wasm"];
});

WebApplication app = builder.Build();
var files = new PhysicalFileProvider(folder);
app.UseResponseCompression();
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = files,
    ServeUnknownFileTypes = true,
    // Always ask again, so a new build shows up after a reload.
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});
Console.WriteLine($"Open {address} (Ctrl+C stops)");
app.Run();
return 0;
