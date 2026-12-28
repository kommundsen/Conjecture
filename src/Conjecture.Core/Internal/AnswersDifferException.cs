// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Two implementations gave different answers. The inner exception is what one of them threw, if it did.</summary>
internal sealed class AnswersDifferException(string message, Exception? innerException) : Exception(message, innerException)
{
    /// <summary>
    /// Returns what the code under test threw, or <see langword="null"/> if it only gave a wrong answer. That is
    /// <paramref name="failure"/> itself, unless it stands for a difference.
    /// </summary>
    internal static Exception? FindThrown(Exception failure)
    {
        return failure is AnswersDifferException different ? different.InnerException : failure;
    }
}