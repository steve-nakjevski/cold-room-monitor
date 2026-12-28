namespace ColdRoom.Api.Tests;

/// <summary>A folder with files named like the ones the web app is built into.</summary>
public sealed class BuiltApp : IDisposable
{
    public const string StartPage = "<!doctype html><title>Cold Room Monitor</title>";
    public const string Script = "/main-ZHRFZQQ3.js";
    public const string Icon = "/favicon.svg";

    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("coldroom-web-");

    public BuiltApp()
    {
        Write("/index.html", StartPage);
        Write(Script, string.Concat(Enumerable.Repeat("console.log('Cold Room Monitor');\n", 200)));
        Write(Icon, "<svg xmlns=\"http://www.w3.org/2000/svg\" />");
    }

    /// <summary>The setting that makes the server serve this folder.</summary>
    public (string Key, string? Value) Setting => ("webroot", _folder.FullName);

    public void Dispose() => _folder.Delete(recursive: true);

    private void Write(string path, string content) => File.WriteAllText(_folder.FullName + path, content);
}
