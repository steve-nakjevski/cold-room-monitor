using ColdRoom.Collector;
using ColdRoom.Collector.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace ColdRoom.TestSupport;

/// <summary>A database file for one test. The file is deleted when the test ends.</summary>
public sealed class TempDatabase : IDisposable
{
    private readonly string _fullPath;

    public TempDatabase()
        : this(System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"outbox-{Guid.NewGuid():N}.db"))
    {
    }

    public TempDatabase(string path)
    {
        Path = path;
        _fullPath = System.IO.Path.GetFullPath(path, AppContext.BaseDirectory);
    }

    public string Path { get; }

    public Outbox Outbox() => new(Options.Create(new CollectorOptions { DatabasePath = Path }));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_fullPath);
    }
}
