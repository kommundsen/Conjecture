// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.StateMachine;

public class StateMachineFailureMessageTests
{
    private const string SmallestSteps = """
          [0] Open → state=files 0
          [1] Write 0 → state=files 0*
         ✗[2] Close 0 → state=broken
        """;

    public static TheoryData<ulong> Seeds => [.. Enumerable.Range(1, 20).Select(static i => (ulong)i)];

    /// <summary>What the files are called, and which of them have unsaved text.</summary>
    private sealed record Files(int Next, ImmutableSortedDictionary<int, bool> Open, bool IsBroken)
    {
        public override string ToString()
        {
            return IsBroken ? "broken" : $"files {string.Join(' ', Open.Select(static file => $"{file.Key}{(file.Value ? "*" : "")}"))}";
        }
    }

    private sealed record Command(string Name, int File = -1)
    {
        public override string ToString()
        {
            return File < 0 ? Name : $"{Name} {File}";
        }
    }

    private enum Check { Invariant, Command, Nothing }

    /// <summary>Loses what was written to a file when it is closed. Which commands there are depends on the open files.</summary>
    private sealed class FileMachine(Check check) : IStateMachine<Files, Command>, IStateMachineAsync<Files, Command>
    {
        public Files InitialState()
        {
            return new(0, ImmutableSortedDictionary<int, bool>.Empty, IsBroken: false);
        }

        public IEnumerable<Strategy<Command>> Commands(Files state)
        {
            if (state.Open.Count > 0)
            {
                var file = Strategy.ElementOf([.. state.Open.Keys]);
                yield return file.Select(static f => new Command("Write", f));
                yield return file.Select(static f => new Command("Close", f));
            }

            yield return Strategy.Constant(new Command("Open"));
        }

        public Files RunCommand(Files state, Command command)
        {
            switch (command.Name)
            {
                case "Open":
                    return state with { Next = state.Next + 1, Open = state.Open.Add(state.Next, false) };
                case "Write":
                    return state with { Open = state.Open.SetItem(command.File, true) };
                default:
                    var isBroken = state.Open[command.File];
                    return isBroken && check == Check.Command
                        ? throw new InvalidOperationException("lost")
                        : state with { Open = state.Open.Remove(command.File), IsBroken = state.IsBroken || isBroken };
            }
        }

        public void Invariant(Files state)
        {
            if (check == Check.Invariant && state.IsBroken)
            {
                throw new InvalidOperationException("lost");
            }
        }

        public ValueTask<Files> InitialState(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(InitialState());
        }

        public ValueTask<Files> RunCommand(Files state, Command command, CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(RunCommand(state, command));
        }

        public ValueTask Invariant(Files state, CancellationToken cancellationToken)
        {
            Invariant(state);
            return ValueTask.CompletedTask;
        }
    }

    /// <summary>Breaks when a third item was added and all of them are gone again.</summary>
    private sealed class StackMachine : IStateMachine<(int Count, bool WasFull), string>
    {
        public (int Count, bool WasFull) InitialState()
        {
            return (0, false);
        }

        public IEnumerable<Strategy<string>> Commands((int Count, bool WasFull) state)
        {
            yield return Strategy.Constant("push");
            if (state.Count > 0)
            {
                yield return Strategy.Constant("pop");
            }
        }

        public (int Count, bool WasFull) RunCommand((int Count, bool WasFull) state, string command)
        {
            var count = state.Count + (command == "push" ? 1 : -1);
            return (count, state.WasFull || count == 3);
        }

        public void Invariant((int Count, bool WasFull) state)
        {
            if (state is (0, true))
            {
                throw new InvalidOperationException("broken");
            }
        }
    }

    /// <summary>Has one list as its state, which every command changes.</summary>
    private sealed class ChangedListMachine(int limit) : IStateMachine<List<int>, int>
    {
        public List<int> InitialState()
        {
            return [];
        }

        public IEnumerable<Strategy<int>> Commands(List<int> state)
        {
            yield return Strategy.Constant(7);
        }

        public List<int> RunCommand(List<int> state, int command)
        {
            state.Add(command);
            return state;
        }

        public void Invariant(List<int> state)
        {
            if (state.Count > limit)
            {
                throw new InvalidOperationException("full");
            }
        }
    }

    private static Strategy<StateMachineRun<Files>> InvariantFails()
    {
        return Strategy.StateMachineRuns(new FileMachine(Check.Invariant));
    }

#pragma warning disable IDE0060
    private static void Target(int before, [FromMethod(nameof(InvariantFails))] StateMachineRun<Files> run, int after)
    {
    }
#pragma warning restore IDE0060

    private static async Task<string> FailAsync(Func<Task> property)
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(property);
        return failure.Message;
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task ForAll_InvariantFails_ShowsTheShortestStepsAndTheSeed(ulong seed)
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(InvariantFails(), static _ => { }, new() { Seed = seed }));

        Assert.Contains($"value = 3 steps{Environment.NewLine}{SmallestSteps}", failure.Message);
        Assert.Contains($"Seed = 0x{seed:X}", failure.Message);
        Assert.Equal("lost", failure.InnerException?.Message);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task ForAll_BodyFails_ShowsTheShortestSteps(ulong seed)
    {
        var message = await FailAsync(() => Property.ForAll(
            Strategy.StateMachineRuns(new FileMachine(Check.Nothing)), static run => !run.FinalState.IsBroken, new() { Seed = seed }));

        Assert.Contains($"value = 3 steps{Environment.NewLine}{SmallestSteps.Replace('✗', ' ')}", message);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task ForAll_AsyncMachine_ShowsTheShortestSteps(ulong seed)
    {
        var message = await FailAsync(() => Property.ForAll<Files, Command>(new FileMachine(Check.Invariant), settings: new() { Seed = seed }));

        Assert.Contains($"steps:{Environment.NewLine}{SmallestSteps}", message);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task ForAll_StepsOnlyGoTogether_ShowsTheShortestSteps(ulong seed)
    {
        var message = await FailAsync(() => Property.ForAll(Strategy.StateMachineRuns(new StackMachine()), static _ => { }, new() { Seed = seed }));

        Assert.Contains("value = 6 steps", message);
    }

    [Fact]
    public async Task ForAll_CommandsChangeTheStateObject_ShowsTheStateAfterEachStep()
    {
        var message = await FailAsync(() => Property.ForAll(
            Strategy.StateMachineRuns(new ChangedListMachine(limit: 1)), static _ => { }, new() { Seed = 1 }));

        Assert.Contains($"  [0] 7 → state=[7]{Environment.NewLine} ✗[1] 7 → state=[7, 7]", message);
    }

    [Fact]
    public async Task ForAll_CommandsChangeTheStateObjectAndBodyFails_ShowsTheStateAfterEachStep()
    {
        var message = await FailAsync(() => Property.ForAll(
            Strategy.StateMachineRuns(new ChangedListMachine(limit: 100)), static run => run.FinalState.Count < 2, new() { Seed = 1 }));

        Assert.Contains($"  [0] 7 → state=[7]{Environment.NewLine}  [1] 7 → state=[7, 7]", message);
    }

    [Fact]
    public async Task ForAll_CommandFails_ShowsTheStepsBeforeIt()
    {
        var message = await FailAsync(() => Property.ForAll(
            Strategy.StateMachineRuns(new FileMachine(Check.Command)), static _ => { }, new() { Seed = 1 }));

        Assert.Contains($"  [1] Write 0 → state=files 0*{Environment.NewLine} ✗[2] Close 0{Environment.NewLine}", message);
    }

    [Fact]
    public async Task ForAll_StrategyThrows_ShowsTheSeedAndTheException()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Integers<int>(0, 9).Select(static x => x > 4 ? throw new FormatException("too large") : x), static _ => { }, new() { Seed = 1 }));

        Assert.Contains("value = <FormatException>", failure.Message);
        Assert.Contains("Seed = 0x1", failure.Message);
        Assert.Equal("too large", Assert.IsType<FormatException>(failure.InnerException).Message);
    }

    [Fact]
    public async Task BuildFailureMessage_InvariantFails_ShowsTheParametersUpToTheRun()
    {
        var parameters = typeof(StateMachineFailureMessageTests).GetMethod(nameof(Target), BindingFlags.NonPublic | BindingFlags.Static)!.GetParameters();
        var result = await TestRunner.Run(
            new() { Seed = 1, SaveExamples = false }, data => SharedParameterStrategyResolver.Resolve(parameters, data));

        var message = TestCaseHelper.BuildFailureMessage(result, parameters);

        Assert.Contains("before = 0", message);
        Assert.Contains(string.Join(Environment.NewLine, "run = 3 steps", SmallestSteps, "Reproduce with: [PropertyTest(Seed = 0x1)]"), message);
        Assert.DoesNotContain("after = ", message);
    }
}