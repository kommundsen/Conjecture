// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics.CodeAnalysis;

namespace Conjecture.Internal;

/// <summary>What a command answered, copied at once, so that the system can't change it afterwards.</summary>
internal static class ParallelAnswer
{
    // A sequence without a known length may never end.
    private const int MaxSequenceLength = 1000;

    /// <summary>Runs <paramref name="command"/> and waits for it. An exception is an answer too.</summary>
    internal static object? Of(Func<object?> command)
    {
        try
        {
            return Copy(Await(command()));
        }
        catch (Exception ex)
        {
            return new Thrown(ex);
        }
    }

    internal static bool AreEqual(object? left, object? right)
    {
        return (left, right) switch
        {
            (Thrown a, Thrown b) => a.Exception.GetType() == b.Exception.GetType(),
            (Items a, Items b) => a.IsSameAs(b),
            _ => Equals(left, right),
        };
    }

    internal static string Format(object? answer)
    {
        return answer is Thrown { Exception: var ex }
            ? $"{ex.GetType().Name}: {ex.Message}"
            : ValueDisplay.Format(answer);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The command made the task, so its members are in use.")]
    private static object? Await(object? result)
    {
        if (result is ValueTask plain)
        {
            plain.AsTask().GetAwaiter().GetResult();
            return null;
        }

        if (result?.GetType() is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(ValueTask<>))
        {
            result = type.GetMethod(nameof(ValueTask<>.AsTask))!.Invoke(result, null);
        }

        if (result is not Task task)
        {
            return result;
        }

        task.GetAwaiter().GetResult();
        var value = task.GetType().GetProperty(nameof(Task<>.Result))?.GetValue(task);

        // An async method that returns Task gives a task with a value that only the runtime uses.
        return value?.GetType().Name == "VoidTaskResult" ? null : value;
    }

    private static object? Copy(object? value)
    {
        if (value is null or string or not IEnumerable)
        {
            return value;
        }

        var items = ((IEnumerable)value).Cast<object?>();
        return new Items(
            [.. (value is ICollection ? items : items.Take(MaxSequenceLength)).Select(Copy)],
            HasOrder: value is not IDictionary && !ValueDisplay.IsSet(value.GetType()));
    }

    internal sealed record Thrown(Exception Exception);

    private sealed record Items(object?[] Values, bool HasOrder) : IEnumerable
    {
        public IEnumerator GetEnumerator()
        {
            return Values.GetEnumerator();
        }

        internal bool IsSameAs(Items other)
        {
            if (Values.Length != other.Values.Length)
            {
                return false;
            }

            if (HasOrder)
            {
                return Values.Zip(other.Values).All(static pair => AreEqual(pair.First, pair.Second));
            }

            List<object?> left = [.. other.Values];
            return Values.All(value =>
            {
                var index = left.FindIndex(candidate => AreEqual(value, candidate));
                if (index >= 0)
                {
                    left.RemoveAt(index);
                }

                return index >= 0;
            });
        }
    }
}
