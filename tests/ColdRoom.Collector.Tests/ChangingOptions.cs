using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

/// <summary>Settings a test can change while the code under test runs.</summary>
public sealed class ChangingOptions<T>(T value) : IOptionsMonitor<T>
{
    public T CurrentValue { get; set; } = value;

    public T Get(string? name) => CurrentValue;

    public IDisposable? OnChange(Action<T, string?> listener) => null;
}
