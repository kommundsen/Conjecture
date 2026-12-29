// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>Makes the values for the rules of interfaces, and checks the rules with them.</summary>
/// <param name="strategy">Makes one value.</param>
/// <param name="rules">What to check.</param>
/// <param name="readsText">Whether the rules parse text.</param>
internal sealed class InterfaceRuleRunner<T>(Strategy<T> strategy, IReadOnlyList<Action<RuleExample<T>>> rules, bool readsText)
    where T : notnull
{
    private static readonly Strategy<string> Inserts = Strategy.Strings(0, 8);
    private static readonly string[] Names = ["a", "b", "c"];

    internal Task Run(ConjectureData data)
    {
        data.StartArgument();
        var values = MakeValues(data);
        data.EndArgument(strategy.Label ?? "value", values[0]);
        RuleExample<T> example = new(values[0], values[1], values[2], readsText ? MakeText(data, values[0]) : "");
        foreach (var rule in rules)
        {
            rule(example);
        }

        return Task.CompletedTask;
    }

    internal List<(string Name, object Value)> Replay(IReadOnlyList<IRNode> nodes, int valueCount)
    {
        T[]? values = null;
        return FailedValue.Replay(nodes, Enumerable.Range(0, valueCount).Select(i =>
            (Names[i], (Func<ConjectureData, object?>)(data => (values ??= MakeValues(data))[i]))));
    }

    internal string FormatFailure(TestRunResult result)
    {
        var broken = result.Failure as RuleBrokenException;
        StringBuilder message = new(CounterexampleFormatter.Format(
            Replay(result.Counterexample!, broken?.ValueCount ?? Names.Length),
            result.Seed,
            result.ExampleCount,
            result.ShrinkCount,
            result.TargetingScores,
            hasAttribute: false));
        CounterexampleFormatter.AppendShrinkingStopped(message, result);
        return broken is not null ? message.AppendLine().Append(broken.Message).ToString()
            : CanMakeValues(result.Counterexample!) ? message.ToString()
            : string.Join(
                Environment.NewLine,
                "No value could be made, because the strategy threw an exception. No rule is broken.",
                message.Replace("Falsifying example found", "Found", 0, "Falsifying example found".Length),
                "Use a strategy that only makes values that the type accepts.");
    }

    private bool CanMakeValues(IReadOnlyList<IRNode> nodes)
    {
        try
        {
            MakeValues(ConjectureData.ForRecord(nodes));
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private T[] MakeValues(ConjectureData data)
    {
        var start = data.NodeCount;
        var a = strategy.Generate(data);
        var nodes = data.IRNodes.Skip(start).ToList();
        return [a, MakeRelated(data, nodes), MakeRelated(data, nodes)];
    }

    /// <summary>
    /// Two random values are almost never equal, so some are made from the choices of the first one again. Values that differ
    /// in one choice find a member that forgets a property.
    /// </summary>
    private T MakeRelated(ConjectureData data, List<IRNode> nodes)
    {
        return data.NextInteger(0, 4) switch
        {
            0 => strategy.Generate(ConjectureData.ForRecord(nodes)),
            1 => MakeAgain(nodes, ConjectureData.ForOtherCase(nodes)),
            2 when nodes.Count > 0 => MakeAgain(nodes, ConjectureData.ForRecord(ChangeOne(data, nodes))),
            _ => strategy.Generate(data),
        };
    }

    private static List<IRNode> ChangeOne(ConjectureData data, List<IRNode> nodes)
    {
        var index = (int)data.NextInteger(0, (ulong)nodes.Count - 1);
        var node = nodes[index];
        List<IRNode> changed = [.. nodes];

        // Values that are close to each other find an Equals with a tolerance. Numbers count 0, -1, 1, -2, 2, ... so 2 is the next one.
        var distance = data.NextInteger(0, 4);
        var value = distance > 0 && distance <= node.Max - node.Value ? node.Value + distance : data.NextInteger(node.Min, node.Max);
        changed[index] = node.WithValue(value);
        return changed;
    }

    private T MakeAgain(List<IRNode> nodes, ConjectureData changed)
    {
        try
        {
            return strategy.Generate(changed);
        }
        catch (Exception)
        {
            // A filter or constructor can refuse the change, as for a currency, and a longer string needs more choices.
            return strategy.Generate(ConjectureData.ForRecord(nodes));
        }
    }

    private static string MakeText(ConjectureData data, T value)
    {
        var text = InterfaceRule.TextOf(value);

        // These are rare among random texts, and a parser often gets them wrong.
        switch (data.NextInteger(0, 9))
        {
            case 1:
                return "";
            case 2:
                return $" {text}";
            case 3:
                return $"{text} ";
        }

        var start = (int)data.NextInteger(0, (ulong)text.Length);
        var removed = data.NextInteger(0, 3) switch
        {
            0 or 1 => 0,
            2 => (int)data.NextInteger(0, (ulong)(text.Length - start)),
            _ => text.Length - start,
        };
        return $"{text[..start]}{Inserts.Generate(data)}{text[(start + removed)..]}";
    }
}