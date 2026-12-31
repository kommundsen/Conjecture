// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Ends the run without counting the example as a failure, because the test asked its framework to be skipped
/// or the run was cancelled. The adapter that threw it for a skipped test passes <see cref="Exception.InnerException"/> on to the framework.
/// </summary>
internal sealed class TestStoppedException(Exception request) : Exception(request.Message, request)
{
    /// <summary>Whether the whole run was cancelled, so that no other example can run either.</summary>
    internal bool IsCancellation { get; private init; }

    internal static TestStoppedException Cancelled(CancellationToken cancellationToken)
    {
        return new(new OperationCanceledException(cancellationToken)) { IsCancellation = true };
    }
}