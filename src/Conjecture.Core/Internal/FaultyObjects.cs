// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>The wrapped objects of one run, and whether those that the code under test got are disposed.</summary>
internal sealed class FaultyObjects(Faults faults)
{
    private readonly Dictionary<(Type Type, object Inner), object> wrappers = new(new SameObject());
    private readonly Dictionary<object, string> undisposed = new(ReferenceEqualityComparer.Instance);
    private readonly Lock gate = new();

    internal static bool CanWrap(Type type)
    {
        return type.IsInterface || type == typeof(Stream);
    }

    /// <summary>One object always gets the same wrapper, so that comparing two of them still works.</summary>
    [RequiresUnreferencedCode("Implements an interface while the test runs, and its members may be trimmed.")]
    [RequiresDynamicCode("Implements an interface while the test runs.")]
    internal object Wrap(Type type, object inner)
    {
        lock (gate)
        {
            if (!wrappers.TryGetValue((type, inner), out var wrapper))
            {
                wrapper = type == typeof(Stream) ? new FaultyStream((Stream)inner, faults, this) : FaultyProxy.Create(type, inner, faults, this);
                wrappers.Add((type, inner), wrapper);
            }

            return wrapper;
        }
    }

    /// <summary>Wraps what a call returned, if its type can fail. The caller has to dispose it, unless it comes from a property.</summary>
    [RequiresUnreferencedCode("Implements an interface while the test runs, and its members may be trimmed.")]
    [RequiresDynamicCode("Implements an interface while the test runs.")]
    internal object? WrapAnswer(Type type, object? answer, string? call)
    {
        if (answer is null || !ShouldWrapAnswer(type) || (type.IsInterface && ProxyLimits.FindProblem(type) is not null))
        {
            return answer;
        }

        var wrapper = Wrap(type, Unwrap(answer)!);
        if (call is not null && answer is (IDisposable or IAsyncDisposable))
        {
            lock (gate)
            {
                undisposed[Unwrap(wrapper)!] = $"The {TypeName.Of(type)} from {call}";
            }
        }

        return wrapper;
    }

    internal static object? Unwrap(object? value)
    {
        return value switch
        {
            FaultyProxy proxy => proxy.Inner,
            FaultyStream stream => stream.Inner,
            _ => value,
        };
    }

    internal void MarkDisposed(object inner)
    {
        lock (gate)
        {
            undisposed.Remove(inner);
        }
    }

    internal HashSet<string> FindUndisposed()
    {
        lock (gate)
        {
            return [.. undisposed.Values];
        }
    }

    // Collections are often a List<T> behind the interface, and a query has to stay with its provider.
    private static bool ShouldWrapAnswer(Type type)
    {
        var definition = type.IsGenericType ? type.GetGenericTypeDefinition() : type;
        return type == typeof(Stream)
            || definition == typeof(IDisposable)
            || definition == typeof(IAsyncDisposable)
            || definition == typeof(System.Collections.IEnumerator)
            || definition == typeof(IEnumerator<>)
            || definition == typeof(IAsyncEnumerator<>)
            || definition == typeof(IAsyncEnumerable<>)
            || (type.IsInterface
                && type.Namespace is not "System"
                && type.Namespace?.StartsWith("System.Collections", StringComparison.Ordinal) is not true
                && type.Namespace?.StartsWith("System.Linq", StringComparison.Ordinal) is not true);
    }

    private sealed class SameObject : IEqualityComparer<(Type Type, object Inner)>
    {
        public bool Equals((Type Type, object Inner) x, (Type Type, object Inner) y)
        {
            return x.Type == y.Type && ReferenceEquals(x.Inner, y.Inner);
        }

        public int GetHashCode((Type Type, object Inner) key)
        {
            return HashCode.Combine(key.Type, RuntimeHelpers.GetHashCode(key.Inner));
        }
    }
}
