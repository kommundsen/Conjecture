// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Core;

/// <summary>Thrown when a run stops early: a deadline passed, or assumptions rejected too many examples.</summary>
public sealed class ConjectureException : Exception
{
    internal ConjectureException(string message) : base(message)
    {
    }
}
