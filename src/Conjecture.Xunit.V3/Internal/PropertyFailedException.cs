// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// The failure of a property. The message contains the one of <paramref name="failure"/>, and xUnit shows every inner
/// exception too, so this takes the place of <paramref name="failure"/> instead of wrapping it.
/// </summary>
internal sealed class PropertyFailedException(string message, Exception failure) : Exception(message, failure.InnerException)
{
    public override string StackTrace => StackTraceTrimmer.Trim(failure.StackTrace);
}
