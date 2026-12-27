// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.ExceptionServices;

namespace Conjecture.Internal;

/// <summary>One call of a test method.</summary>
internal sealed class ExampleRun(object?[] arguments)
{
    internal object?[] Arguments { get; } = arguments;

    /// <summary>Whether the setup succeeded, so that the test method was called.</summary>
    internal bool Started { get; set; }

    /// <summary>What the test method threw.</summary>
    internal ExceptionDispatchInfo? Failure { get; set; }
}
