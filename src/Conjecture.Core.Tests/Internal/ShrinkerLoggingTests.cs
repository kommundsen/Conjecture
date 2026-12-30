// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Core.Tests.Internal;

public class ShrinkerLoggingTests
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

    private static IReadOnlyList<IRNode> OneIntegerNode()
    {
        return [IRNode.ForInteger(42UL, 0UL, 100UL)];
    }

    [Fact]
    public async Task ShrinkAsync_LogsShrinkingStarted_AtDebug()
    {
        CollectingLogger logger = new();
        var nodes = OneIntegerNode();

        await Conjecture.Internal.Shrinker.ShrinkAsync(nodes, _ => ValueTask.FromResult(Status.Valid), logger);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug && e.EventId.Id == 2);
    }

    [Fact]
    public async Task ShrinkAsync_LogsShrinkingCompleted_AtDebug()
    {
        CollectingLogger logger = new();
        var nodes = OneIntegerNode();

        await Conjecture.Internal.Shrinker.ShrinkAsync(nodes, _ => ValueTask.FromResult(Status.Valid), logger);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug && e.EventId.Id == 3);
    }

    [Fact]
    public async Task ShrinkAsync_LogsShrinkPassProgress_AtDebug()
    {
        CollectingLogger logger = new();
        var nodes = OneIntegerNode();

        await Conjecture.Internal.Shrinker.ShrinkAsync(nodes, _ => ValueTask.FromResult(Status.Valid), logger);

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Debug && e.EventId.Id == 10);
    }

    [Fact]
    public async Task ShrinkAsync_WithNullLogger_DoesNotThrow()
    {
        var nodes = OneIntegerNode();

        (var shrunk, var shrinkCount) = await Conjecture.Internal.Shrinker.ShrinkAsync(
            nodes, _ => ValueTask.FromResult(Status.Valid), NullLogger.Instance);

        Assert.Equal(nodes.Count, shrunk.Count);
        Assert.Equal(0, shrinkCount);
    }
}