// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal enum FaultKind
{
    Throws,
    CancelsBefore,
    CancelsAfter,
    LosesAnswer,
}

/// <summary>Which call of a run fails, counted from 1, and how. No call fails when it is 0.</summary>
internal readonly record struct FaultPlan(int Call, FaultKind Kind, Func<Exception> Exception);
