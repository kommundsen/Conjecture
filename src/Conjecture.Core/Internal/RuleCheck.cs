// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>One check of a rule. It notes what the members of the type answered, for the failure message.</summary>
/// <param name="kind">The rule, as the user can leave it out.</param>
/// <param name="rule">What must be true.</param>
/// <param name="valueCount">How many of the values the rule is about.</param>
internal sealed class RuleCheck(InterfaceRules kind, string rule, int valueCount)
{
    private readonly List<(string Call, object? Answer)> answers = [];

    /// <summary>Calls a member of the type, which must not throw.</summary>
    internal TAnswer Ask<TAnswer>(string call, Func<TAnswer> member)
    {
        try
        {
            var answer = member();
            answers.Add((call, answer));
            return answer;
        }
        catch (Exception ex) when (!IsControl(ex))
        {
            answers.Add((call, ex));
            throw Broken(ex);
        }
    }

    /// <summary>Calls a member of the type, which may throw. Returns whether it didn't.</summary>
    internal bool TryAsk<TAnswer>(string call, Func<TAnswer> member, out TAnswer? answer)
    {
        try
        {
            answer = member();
            answers.Add((call, answer));
            return true;
        }
        catch (Exception ex) when (!IsControl(ex))
        {
            answer = default;
            answers.Add((call, ex));
            return false;
        }
    }

    internal void Require(bool isTrue)
    {
        if (!isTrue)
        {
            throw Broken(null);
        }
    }

    private static bool IsControl(Exception ex)
    {
        return ex is UnsatisfiedAssumptionException or TestStoppedException or OperationCanceledException;
    }

    private RuleBrokenException Broken(Exception? thrown)
    {
        StringBuilder message = new();
        message.Append("Broken rule: ").AppendLine(rule);
        var width = answers.Max(static answer => answer.Call.Length);
        foreach ((var call, var answer) in answers)
        {
            var shown = answer is Exception ex ? $"{ex.GetType().Name}: {ex.Message}" : ValueDisplay.Format(answer);
            message.Append("  ").Append(call.PadRight(width)).Append("  ").AppendLine(shown);
        }

        message.Append("If that is on purpose, leave the rule out with except: InterfaceRules.").Append(kind);
        return new(kind, rule, valueCount, message.ToString(), thrown);
    }
}
