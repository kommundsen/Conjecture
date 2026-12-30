// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public sealed class ExampleDatabaseLoggingTests : IDisposable
{
    private sealed class CollectingLogger : ILogger
    {
        public List<(LogLevel Level, EventId EventId)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, eventId));
        }
    }

    private readonly string tempDir;

    public ExampleDatabaseLoggingTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
    }

    private string DbPath()
    {
        return tempDir;
    }

    [Fact]
    public void Load_WithStoredExamples_LogsDatabaseReplaying()
    {
        CollectingLogger logger = new();
        ExampleDatabase db = new(tempDir, logger);
        db.Save("hash1", [IRNode.ForBoolean(true)]);

        db.Load("hash1");

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Information && e.EventId.Id == 6);
    }

    [Fact]
    public void Save_WithCollectingLogger_LogsDatabaseSaved()
    {
        CollectingLogger logger = new();
        ExampleDatabase db = new(tempDir, logger);

        db.Save("hash1", [IRNode.ForBoolean(true)]);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug && e.EventId.Id == 11);
    }

    [Fact]
    public void Load_UnreadableFile_LogsDatabaseError()
    {
        File.WriteAllText(Path.Combine(tempDir, "hash1.conjecture.txt"), "<<<<<<< HEAD");
        CollectingLogger logger = new();

        var nodes = new ExampleDatabase(tempDir, logger).Load("hash1");

        Assert.Null(nodes);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.EventId.Id == 8);
    }

    [Fact]
    public void Load_EmptyDatabase_DoesNotLogDatabaseReplaying()
    {
        CollectingLogger logger = new();
        ExampleDatabase db = new(tempDir, logger);

        db.Load("hash1");

        Assert.DoesNotContain(logger.Entries, e => e.EventId.Id == 6);
    }

    public void Dispose()
    {
        try { Directory.Delete(tempDir, recursive: true); } catch { }
    }
}