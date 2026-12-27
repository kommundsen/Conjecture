// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Prepares runs of a method for <see cref="GrowthMeter{TInput}"/>.</summary>
internal static class GrowthRun
{
    /// <summary>Makes the input at once, so that only the method counts, and returns the run.</summary>
    /// <param name="size">The number of items, for the message when something throws.</param>
    /// <param name="create">Makes a new input.</param>
    /// <param name="method">The method to measure.</param>
    /// <param name="describe">Writes the input, for the message. Gives <see langword="null"/> when there is nothing to say.</param>
    internal static Action Prepare<TInput>(int size, Func<TInput> create, Action<TInput> method, Func<string?> describe)
    {
        TInput input;
        try
        {
            input = create();
        }
        catch (Exception e)
        {
            throw new RunFailedException("create", size, describe(), e);
        }

        return () =>
        {
            try
            {
                method(input);
            }
            catch (Exception e)
            {
                throw new RunFailedException("The method", size, describe(), e);
            }
        };
    }
}

/// <summary>The method under test threw an exception, or the one that makes its input, so its time says nothing.</summary>
/// <param name="source">What threw.</param>
/// <param name="size">The number of items.</param>
/// <param name="input">The items, or <see langword="null"/> when the test makes the input itself.</param>
/// <param name="failure">What it threw.</param>
internal sealed class RunFailedException(string source, int size, string? input, Exception failure) : Exception(failure.Message, failure)
{
    internal string Thrower => source;

    internal int Size => size;

    internal string? Input => input;
}