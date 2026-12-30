// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Generated;

namespace Conjecture.Core.Tests.Generated;

public class StrategyRegistryContextTests
{
    [Fact]
    public void CurrentContext_WithNoScopeActive_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(static () => _ = StrategyRegistry.CurrentContext);
    }

    [Fact]
    public void CurrentContext_InsideScope_ReturnsProvidedContext()
    {
        IGenerationContext ctx = new StubGenerationContext();

        using var scope = StrategyRegistry.UseContext(ctx);

        Assert.Equal(ctx, StrategyRegistry.CurrentContext);
    }

    [Fact]
    public void CurrentContext_AfterScopeDisposed_ThrowsInvalidOperationException()
    {
        IGenerationContext ctx = new StubGenerationContext();
        var scope = StrategyRegistry.UseContext(ctx);

        scope.Dispose();

        Assert.Throws<InvalidOperationException>(static () => _ = StrategyRegistry.CurrentContext);
    }

    [Fact]
    public void CurrentContext_InnerNestedScope_SeesInnerContext()
    {
        IGenerationContext outer = new StubGenerationContext();
        IGenerationContext inner = new StubGenerationContext();

        using var outerScope = StrategyRegistry.UseContext(outer);
        using var innerScope = StrategyRegistry.UseContext(inner);

        Assert.Equal(inner, StrategyRegistry.CurrentContext);
    }

    [Fact]
    public void CurrentContext_AfterInnerScopeDisposed_RestoredToOuterContext()
    {
        IGenerationContext outer = new StubGenerationContext();
        IGenerationContext inner = new StubGenerationContext();

        using var outerScope = StrategyRegistry.UseContext(outer);
        var innerScope = StrategyRegistry.UseContext(inner);

        innerScope.Dispose();

        Assert.Equal(outer, StrategyRegistry.CurrentContext);
    }

    [Fact]
    public async Task CurrentContext_TaskRunStartedOutsideScope_DoesNotSeeAmbientContext()
    {
        // Task is started BEFORE the scope is opened — it must not see the context
        // set later by the parent. This verifies sibling-task isolation: AsyncLocal
        // values do not flow backwards to tasks already in flight.
        var taskStartedBeforeScope = Task.Run(static async () =>
        {
            await Task.Yield();
            try
            {
                _ = StrategyRegistry.CurrentContext;
                return false; // should not reach here
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        });

        IGenerationContext ctx = new StubGenerationContext();
        using var scope = StrategyRegistry.UseContext(ctx);

        var threwOutsideScope = await taskStartedBeforeScope;
        Assert.True(threwOutsideScope);
    }

    [Fact]
    public async Task CurrentContext_TaskRunStartedInsideScope_SeesAmbientContext()
    {
        // With AsyncLocal, child tasks inherit the parent's value. A Task.Run
        // launched *inside* the scope should therefore see the same context.
        // This test distinguishes AsyncLocal from [ThreadStatic] behaviour.
        IGenerationContext ctx = new StubGenerationContext();

        using var scope = StrategyRegistry.UseContext(ctx);

        var contextSeenInsideTask = await Task.Run(() =>
            // Capture inside the task — no static capture so lambda is not static.
            StrategyRegistry.CurrentContext);

        Assert.Equal(ctx, contextSeenInsideTask);
    }

    private sealed class StubGenerationContext : IGenerationContext
    {
        public T Generate<T>(Strategy<T> strategy)
        {
            throw new NotSupportedException();
        }

        public void Assume(bool condition) { }
        public void Maximize(double observation, string label = "default") { }
        public void Minimize(double observation, string label = "default") { }
    }
}