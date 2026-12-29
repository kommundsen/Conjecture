// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>One run of a test in <c>Property.ForAllFaults</c>, with at most one fault in it.</summary>
public sealed class Faults
{
    private readonly FaultPlan plan;
    private readonly FaultyObjects objects;
    private readonly CancellationTokenSource cancellation = new();
    private readonly List<string> calls = [];
    private readonly Lock gate = new();
    private int running;

    internal Faults(FaultPlan plan)
    {
        this.plan = plan;
        objects = new(this);
    }

    /// <summary>Whether something has gone wrong in this run. <see langword="false"/> in the first run, which has no fault.</summary>
    public bool Injected { get; private set; }

    /// <summary>Pass it to the code under test, to check what happens when it is cancelled at each call.</summary>
    public CancellationToken CancellationToken
    {
        get
        {
            UsesCancellation = true;
            return cancellation.Token;
        }
    }

    internal bool UsesCancellation { get; private set; }

    /// <summary>Whether a call of <c>Run</c> hasn't ended yet.</summary>
    internal bool IsRunning
    {
        get
        {
            lock (gate)
            {
                return running > 0;
            }
        }
    }

    /// <summary>What an asynchronous call of <c>Run</c> threw. If the test passes anyway, nobody awaited it.</summary>
    internal Exception? RunFailure { get; private set; }

    /// <summary>What went wrong, for the message.</summary>
    internal string Description { get; private set; } = "";

    /// <summary>
    /// Makes an object whose calls can fail while <c>Run</c> runs. The objects that it returns can fail too, if their type is an interface or a <see cref="Stream"/>.
    /// The test fails if one of those isn't disposed after a fault, but is disposed without one.
    /// </summary>
    /// <remarks>Properties, <c>Close</c> and <c>Dispose</c> never fail.</remarks>
    /// <typeparam name="T">An interface, or <see cref="Stream"/>. For any other type, call <see cref="Point"/> in a fake.</typeparam>
    /// <param name="inner">The object that does the work, such as a fake.</param>
    /// <returns>An object that passes its calls on to <paramref name="inner"/>.</returns>
    /// <exception cref="ArgumentException">
    /// <typeparamref name="T"/> is neither an interface nor <see cref="Stream"/>, or it has a member that can't be wrapped: one with a
    /// ref struct such as <see cref="Span{T}"/>, one that returns a reference, or a property with <c>init</c>.
    /// </exception>
    [RequiresUnreferencedCode("Implements an interface while the test runs, and its members may be trimmed.")]
    [RequiresDynamicCode("Implements an interface while the test runs.")]
    public T Wrap<T>(T inner)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(inner);
        if (!FaultyObjects.CanWrap(typeof(T)))
        {
            throw new ArgumentException(
                $"{TypeName.Of(typeof(T))} is not an interface. Name one that it implements, as in faults.Wrap<IStore>(store), or call faults.Point in a fake.",
                nameof(inner));
        }

        if (typeof(T).IsInterface && ProxyLimits.FindProblem(typeof(T)) is { } problem)
        {
            var name = TypeName.Of(typeof(T));
            throw new ArgumentException(
                $"{name} can't be wrapped, because {problem}. Write a class that implements {name}, and call faults.Point in its methods.",
                nameof(inner));
        }

        return (T)objects.Wrap(typeof(T), inner);
    }

    /// <summary>
    /// Marks a place where something can go wrong while <c>Run</c> runs, in a fake that can't be wrapped or in a function that the test passes.
    /// </summary>
    /// <param name="name">What to call the place in the message.</param>
    public void Point(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (Before(name))
        {
            After();
        }
    }

    /// <summary>Runs the code under test, which may fail because of the fault. Nothing fails outside of it.</summary>
    /// <param name="action">The code under test.</param>
    /// <returns>
    /// <see langword="true"/> if it finished, or <see langword="false"/> if it threw after the fault. A <see cref="NullReferenceException"/>,
    /// <see cref="IndexOutOfRangeException"/> or <see cref="InvalidCastException"/> is thrown on, because it means that the clean-up is broken.
    /// </returns>
    public bool Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Start();
        try
        {
            action();
            return true;
        }
        catch (Exception e) when (CanFollowFault(e))
        {
            return false;
        }
        finally
        {
            Stop();
        }
    }

    /// <summary>
    /// Runs the code under test, which may fail because of the fault. Nothing fails outside of it. Await it: the test fails if this throws
    /// and the test doesn't.
    /// </summary>
    /// <param name="action">The code under test. If it should throw without a fault, catch that exception in here.</param>
    /// <inheritdoc cref="Run(Action)" path="/returns"/>
    [OverloadResolutionPriority(2)]
    public async Task<bool> Run(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Start();
        try
        {
            await action();
            return true;
        }
        catch (Exception e) when (CanFollowFault(e))
        {
            return false;
        }
        catch (Exception e)
        {
            RunFailure ??= e;
            throw;
        }
        finally
        {
            Stop();
        }
    }

    /// <inheritdoc cref="Run(Func{Task})"/>
    [OverloadResolutionPriority(1)]
    public Task<bool> Run(Func<ValueTask> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Run(() => action().AsTask());
    }

    /// <summary>Counts a call, and throws or cancels if it is the one to fail. Returns whether to call <see cref="After"/> when it is done.</summary>
    internal bool Before(string name)
    {
        lock (gate)
        {
            // The test makes its objects before the run and looks at them afterwards, and neither may fail.
            if (running == 0)
            {
                return false;
            }

            calls.Add(name);
            if (calls.Count != plan.Call)
            {
                return false;
            }

            var (note, description) = plan.Kind switch
            {
                FaultKind.Throws => ("throws", $"{name} throws"),
                FaultKind.LosesAnswer => ("works, then throws", $"{name} works and then throws"),
                FaultKind.CancelsBefore => ("cancelled before it", $"cancelled right before {name}"),
                _ => ("cancelled after it", $"cancelled right after {name}"),
            };
            calls[^1] += $"  <-- {note}";
            Description = description;
            Injected = true;
        }

        if (plan.Kind == FaultKind.Throws)
        {
            throw plan.Exception();
        }

        if (plan.Kind == FaultKind.CancelsBefore)
        {
            cancellation.Cancel();
        }

        return plan.Kind is FaultKind.CancelsAfter or FaultKind.LosesAnswer;
    }

    internal void After()
    {
        if (plan.Kind == FaultKind.LosesAnswer)
        {
            throw plan.Exception();
        }

        cancellation.Cancel();
    }

    /// <summary>The kinds of objects that were returned and not disposed.</summary>
    internal HashSet<string> FindUndisposed()
    {
        return objects.FindUndisposed();
    }

    internal IReadOnlyList<string> CopyCalls()
    {
        lock (gate)
        {
            return [.. calls];
        }
    }

    internal void Start()
    {
        lock (gate)
        {
            running++;
        }
    }

    private void Stop()
    {
        lock (gate)
        {
            running--;
        }
    }

    private bool CanFollowFault(Exception e)
    {
        return Injected && e is not (NullReferenceException or IndexOutOfRangeException or InvalidCastException);
    }
}
