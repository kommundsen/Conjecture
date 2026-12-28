// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// Thrown when an example fails, by <see cref="Property"/> and by <c>[PropertyTest]</c> with xUnit. The message shows the smallest
/// one. The inner exception of <see cref="Property"/>'s is the failure of that example, and the message doesn't repeat it.
/// </summary>
public sealed class PropertyFailedException : Exception
{
    private readonly string? stackTrace;

    internal PropertyFailedException(string message, Exception? innerException) : base(message, innerException)
    {
    }

    private PropertyFailedException(string message, Exception? innerException, string? stackTrace) : base(message, innerException)
    {
        this.stackTrace = stackTrace;
    }

    /// <summary>
    /// Whether a call of the code under test still runs, because it never ended. Running the example again would start another one, and
    /// each keeps a processor busy.
    /// </summary>
    internal bool IsHanging { get; init; }

    /// <inheritdoc/>
    public override string? StackTrace => stackTrace ?? base.StackTrace;

    /// <summary>
    /// Takes the place of <paramref name="failure"/> instead of wrapping it, for a test framework that shows every inner exception
    /// too. The message must contain the one of <paramref name="failure"/>.
    /// </summary>
    internal static PropertyFailedException InPlaceOf(Exception failure, string message)
    {
        return new(message, failure.InnerException, StackTraceTrimmer.Trim(failure.StackTrace));
    }
}