// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A value broke a rule of an interface. The inner exception is what a member of the type threw, if it did.</summary>
internal sealed class RuleBrokenException(InterfaceRules kind, string rule, int valueCount, string message, Exception? innerException)
    : AnswersDifferException(message, innerException)
{
    internal InterfaceRules Kind => kind;

    /// <summary>What must be true.</summary>
    internal string Rule => rule;

    /// <summary>How many of the values the rule is about.</summary>
    internal int ValueCount => valueCount;
}
