// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core;

/// <summary>Thrown by <see cref="Property"/> when an example fails. The message shows the smallest one, and the inner exception is its failure.</summary>
public sealed class PropertyFailedException : Exception
{
    internal PropertyFailedException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}
