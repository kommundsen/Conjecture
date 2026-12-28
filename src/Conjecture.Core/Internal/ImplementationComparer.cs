// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>Runs two implementations with the same input and compares their answers. An exception is an answer too.</summary>
/// <param name="expected">The implementation that is right.</param>
/// <param name="actual">The implementation to check.</param>
/// <param name="areEqual">Compares two results, or <see langword="null"/> to compare what is inside them.</param>
internal sealed class ImplementationComparer<T>(Func<T, object?> expected, Func<T, object?> actual, Func<object?, object?, bool>? areEqual)
{
    private bool anyResult;

    /// <summary>What both implementations threw last, or <see langword="null"/> if a result was compared.</summary>
    internal Exception? OnlyException { get => anyResult ? null : field; private set; }

    /// <summary>Compares the answers. Each implementation gets its own copy of the input, because it may change it.</summary>
    internal async Task Compare(T expectedInput, T actualInput)
    {
        var expectedAnswer = await AnswerOf(() => expected(expectedInput));
        var actualAnswer = await AnswerOf(() => actual(actualInput));
        if (expectedAnswer.Exception is { } expectedException && actualAnswer.Exception is { } actualException)
        {
            if (expectedException.GetType() != actualException.GetType())
            {
                throw Different(expectedAnswer, actualAnswer, null);
            }

            OnlyException = actualException;
            return;
        }

        if (expectedAnswer.Exception is not null || actualAnswer.Exception is not null)
        {
            throw Different(expectedAnswer, actualAnswer, null);
        }

        anyResult = true;
        if (areEqual is not null)
        {
            if (!areEqual(expectedAnswer.Result, actualAnswer.Result))
            {
                throw Different(expectedAnswer, actualAnswer, null);
            }
        }
        else if (ValueDifference.Find(expectedAnswer.Result, actualAnswer.Result) is { } difference)
        {
            throw Different(expectedAnswer, actualAnswer, difference);
        }
    }

    private async Task<Answer> AnswerOf(Func<object?> run)
    {
        try
        {
            var result = run();
            if (ParallelAnswer.AsTask(result) is { } task)
            {
                await task;
                result = ParallelAnswer.ResultOf(task);
            }

            // A comparer of the user gets exactly what the implementation returned.
            return new(areEqual is null ? ValueDifference.ReadLazy(result) : result, null);
        }
        catch (Exception ex) when (ex is not (UnsatisfiedAssumptionException or TestStoppedException or ConjectureException))
        {
            return new(null, ex);
        }
    }

    private static AnswersDifferException Different(Answer expected, Answer actual, ValueDifference? difference)
    {
        var expectedText = expected.Format();
        var actualText = actual.Format();
        StringBuilder message = new();
        message.AppendLine("The implementations give different answers:");
        message.AppendLine($"  expected  {expectedText}");
        message.Append($"  actual    {actualText}");
        if (difference is { Path.Length: > 0 })
        {
            expectedText = ValueDisplay.Format(difference.Expected);
            actualText = ValueDisplay.Format(difference.Actual);
            message.AppendLine().Append($"First difference, at {difference.Path.TrimStart('.')}: {actualText}, not {expectedText}");
        }

        if (difference is not null && expectedText == actualText)
        {
            message.AppendLine().Append("They look the same, but nothing says that they are equal. Pass a comparer, or return the parts that matter.");
        }

        return new(message.ToString(), actual.Exception ?? expected.Exception);
    }

    private readonly record struct Answer(object? Result, Exception? Exception)
    {
        internal string Format()
        {
            return Exception is null ? ValueDisplay.Format(Result) : ParallelAnswer.Format(Exception);
        }
    }
}