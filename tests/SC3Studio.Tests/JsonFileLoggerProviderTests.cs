using System.Text.Json;
using Microsoft.Extensions.Logging;
using SC3Studio.Core;
using Xunit;

namespace SC3Studio.Tests;

public sealed class JsonFileLoggerProviderTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("sc3-logs-");
    private string Current => Path.Combine(directory.FullName, "studio.jsonl");
    private string Previous => Path.Combine(directory.FullName, "studio.previous.jsonl");

    [Fact]
    public void RotatesBySizeAndKeepsOnlyThePreviousFile()
    {
        using var provider = new JsonFileLoggerProvider(directory.FullName, maxBytes: 300);
        var logger = provider.CreateLogger("test");
        string payload = new('x', 90);

        logger.LogInformation("First {Payload}", payload);
        Assert.False(File.Exists(Previous));
        logger.LogInformation("Second {Payload}", payload);
        Assert.Equal($"First {payload}", ReadMessage(Assert.Single(File.ReadAllLines(Previous))));
        logger.LogInformation("Third {Payload}", payload);

        Assert.Equal($"Second {payload}", ReadMessage(Assert.Single(File.ReadAllLines(Previous))));
        Assert.Equal($"Third {payload}", ReadMessage(Assert.Single(File.ReadAllLines(Current))));
        Assert.Equal(2, Directory.GetFiles(directory.FullName).Length);
    }

    [Fact]
    public void ConcurrentWritesProduceCompleteJsonLines()
    {
        using var provider = new JsonFileLoggerProvider(directory.FullName);
        var logger = provider.CreateLogger("test");
        var exception = new InvalidOperationException("test failure");

        Parallel.For(0, 100, i => logger.LogError(exception, "Entry {Index}\nnext line", i));

        string[] lines = File.ReadAllLines(Current);
        Assert.Equal(100, lines.Length);
        var messages = new HashSet<string>();
        foreach (string line in lines)
        {
            using var document = JsonDocument.Parse(line);
            var entry = document.RootElement;
            Assert.Equal(TimeSpan.Zero, entry.GetProperty("timestamp").GetDateTimeOffset().Offset);
            Assert.Equal("Error", entry.GetProperty("level").GetString());
            Assert.Equal("test", entry.GetProperty("category").GetString());
            Assert.Contains("InvalidOperationException: test failure", entry.GetProperty("exception").GetString());
            Assert.True(messages.Add(entry.GetProperty("message").GetString()!));
        }

        Assert.Equal(Enumerable.Range(0, 100).Select(i => $"Entry {i}\nnext line").Order(), messages.Order());
    }

    [Fact]
    public void LoggingSurvivesFileAndFormatterFailures()
    {
        File.WriteAllText(Current, "blocks directory creation");
        using var provider = new JsonFileLoggerProvider(Current);
        var logger = provider.CreateLogger("test");

        logger.LogInformation("Cannot write");
        logger.Log(LogLevel.Warning, default, "", null, (_, _) => throw new InvalidOperationException());

        Assert.Equal("blocks directory creation", File.ReadAllText(Current));
    }

    private static string? ReadMessage(string line)
    {
        using var document = JsonDocument.Parse(line);
        return document.RootElement.GetProperty("message").GetString();
    }

    public void Dispose() => directory.Delete(recursive: true);
}
