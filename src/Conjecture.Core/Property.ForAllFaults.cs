// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

public static partial class Property
{
    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    /// <example>
    /// <code>
    /// await Property.ForAllFaults(async faults =>
    /// {
    ///     FakeStore store = new();
    ///     OrderService service = new(faults.Wrap&lt;IStore&gt;(store));
    ///     var saved = await faults.Run(() => service.Save(orders, faults.CancellationToken));
    ///     Assert.Equal(saved ? orders.Count : 0, store.Count);
    /// });
    /// </code>
    /// </example>
    [OverloadResolutionPriority(TaskPriority)]
    public static Task ForAllFaults(
        Func<Faults, Task> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(test, options, cancellationToken);
    }

    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    [OverloadResolutionPriority(ValueTaskPriority)]
    public static Task ForAllFaults(
        Func<Faults, ValueTask> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(faults => test(faults).AsTask(), options, cancellationToken);
    }

    /// <summary>
    /// Checks that code cleans up after an exception or a cancellation. Runs <paramref name="test"/> without a fault, and then once for each
    /// call to a wrapped object, with a fault at that call.
    /// </summary>
    /// <remarks>
    /// Also fails when an object that a wrapped one returned isn't disposed after a fault, and when a run doesn't end. Of more than 100 calls,
    /// not every one fails. A pass doesn't cover two faults in one run.
    /// </remarks>
    /// <param name="test">
    /// Makes the objects, runs the code under test with <c>faults.Run</c>, and checks what must be true afterwards. Runs many times, so it
    /// must make everything anew and not change generated values.
    /// </param>
    /// <param name="options">What can go wrong. When <see langword="null"/>, the defaults of <see cref="FaultOptions"/> apply.</param>
    /// <param name="cancellationToken">Stops the check between two runs when cancelled. The test gets <see cref="Faults.CancellationToken"/> instead.</param>
    /// <exception cref="PropertyFailedException">Thrown when the test fails after a fault.</exception>
    /// <exception cref="ConjectureException">
    /// Thrown when no call could fail, so nothing was tested, or when the test doesn't wait for <c>faults.Run</c>. Inside another property,
    /// an example without such a call is fine, but not if every example is.
    /// </exception>
    public static Task ForAllFaults(
        Action<Faults> test,
        FaultOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(test);
        return RunFaults(faults =>
        {
            test(faults);
            return Task.CompletedTask;
        }, options, cancellationToken);
    }

    /// <summary>Async to report every failure through the task, as the other methods do.</summary>
    private static async Task RunFaults(Func<Faults, Task> test, FaultOptions? options, CancellationToken cancellationToken)
    {
        const FaultKinds all = FaultKinds.Exceptions | FaultKinds.Cancellation | FaultKinds.LostAnswers;
        options ??= new();
        if (options.Kinds == 0 || (options.Kinds & ~all) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Kinds, "Kinds must be one or more values of FaultKinds.");
        }

        FaultRunner runner = new(
            test, options.Exception ?? (static () => new IOException("Thrown by Property.ForAllFaults.")), options.Kinds, cancellationToken);
        var hadCalls = await runner.Run();

        // An example can be fine without a call, such as an empty list. The other examples then have to have one.
        if (CurrentExample.Data.Value is { } example)
        {
            example.AddFaultTest(hadCalls);
        }
        else if (!hadCalls)
        {
            throw new ConjectureException(FaultRunner.NothingTested);
        }
    }
}