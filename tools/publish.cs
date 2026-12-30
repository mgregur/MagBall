#:property PublishAot=false
// Builds the browser version on this PC and puts it on GitHub Pages, without waiting for GitHub's computers.
//   dotnet run tools/publish.cs            builds and tests it, but uploads nothing
//   dotnet run tools/publish.cs -- push    the same, and then uploads it
// What is on this PC gets published, committed or not. It goes to the branch gh-pages, which only ever holds the newest
// version: with old ones, the repository would grow by 25 MB every time. The other branches are not touched.
// The repository needs this once: Settings > Pages > Source > Deploy from a branch > gh-pages.

using System.Diagnostics;

bool push = args is ["push"];
if (args.Length > 0 && !push)
{
    Console.WriteLine("The only option is: push");
    return 1;
}
if (!File.Exists("MagBall.slnx"))
{
    Console.WriteLine("Run this in the folder with MagBall.slnx.");
    return 1;
}
string project = Directory.GetCurrentDirectory();
string bundle = Path.Combine(project, "src/MagBall.Web/bin/Release/net10.0/browser-wasm/AppBundle");
string folder = Directory.CreateTempSubdirectory("MagBall-").FullName, site = Path.Combine(folder, "site");
try
{
    // The version of .NET that has the tools for the browser. This file only counts inside the temporary folder.
    File.WriteAllText(Path.Combine(folder, "global.json"), """{ "sdk": { "version": "10.0.203", "rollForward": "disable" } }""");
    Console.WriteLine("Building...");
    await Run(folder, "dotnet", "publish", Path.Combine(project, "src/MagBall.Web"), "-c", "Release");

    Console.WriteLine("Testing, which takes about two minutes...");
    await Run(project, "dotnet", "build", "tests/MagBall.Tests", "-c", "Release");
    string[] parts = ["DisplayName~w1-", "DisplayName~w2-", "DisplayName~w3-", "DisplayName!~w1-&DisplayName!~w2-&DisplayName!~w3-"];
    await Task.WhenAll(parts.Select(part => Run(project, "dotnet", "test", "tests/MagBall.Tests", "-c", "Release", "--no-build", "--filter", part)));

    foreach (string file in Directory.EnumerateFiles(bundle, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(site, Path.GetRelativePath(bundle, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
    }
    File.WriteAllText(Path.Combine(site, ".nojekyll"), ""); // otherwise GitHub leaves out folders that start with _

    // A repository of its own, so that nothing can happen to the real one.
    await Run(site, "git", "init", "-b", "gh-pages");
    await Run(site, "git", "config", "core.autocrlf", "false"); // the browser refuses files that were changed
    await Run(site, "git", "config", "user.name", await Run(project, "git", "config", "user.name"));
    await Run(site, "git", "config", "user.email", await Run(project, "git", "config", "user.email"));
    await Run(site, "git", "add", "--all", "--force");
    await Run(site, "git", "commit", "-m", "Publish the browser version");
    string size = $"{Directory.EnumerateFiles(bundle, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1e6:0.0} MB";
    if (!push)
    {
        Console.WriteLine($"Ready, {size}. Nothing was uploaded. To upload it: dotnet run tools/publish.cs -- push");
        return 0;
    }

    Console.WriteLine($"Uploading {size}...");
    await Run(site, "git", "push", "--force", await Run(project, "git", "remote", "get-url", "origin"), "gh-pages");
    Console.WriteLine("Uploaded. GitHub needs a few minutes to show it.");
    return 0;
}
catch (InvalidOperationException e)
{
    Console.WriteLine(e.Message);
    return 1;
}
finally
{
    foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal); // git's are read-only
    Directory.Delete(folder, true);
}

static async Task<string> Run(string folder, string program, params string[] arguments)
{
    var start = new ProcessStartInfo(program, arguments) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
    using Process process = Process.Start(start)!;
    Task<string> output = process.StandardOutput.ReadToEndAsync(), errors = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    if (process.ExitCode != 0) throw new InvalidOperationException($"This failed, so nothing was uploaded: {program} {string.Join(' ', arguments)}\n{await output}\n{await errors}");
    return (await output).Trim();
}
