// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Core;

/// <summary>Thrown when a <c>Where</c> filter exhausts its retry budget, marking the example as invalid.</summary>
internal sealed class UnsatisfiedAssumptionException : Exception
{
    /// <summary>An assumption in the test rejected the example.</summary>
    public UnsatisfiedAssumptionException()
        : base("An assumption rejected this example.") { }

    /// <summary>A strategy gave up. <paramref name="message"/> says why.</summary>
    public UnsatisfiedAssumptionException(string message)
        : base(message) { }
}