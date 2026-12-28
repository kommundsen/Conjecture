// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Writes a chain of calls as C#, with the values of their arguments. A result that a call uses twice gets a name.</summary>
internal sealed class ChainWriter
{
    private readonly List<string> steps;
    private string current;

    // Whether something can follow without brackets, and whether it is only a name.
    private bool isSimple;
    private bool isName;

    internal ChainWriter(string start)
        : this(start, isSimple: true, [])
    {
    }

    /// <param name="start">What the first call is made on.</param>
    /// <param name="isSimple">Whether something can follow <paramref name="start"/> without brackets.</param>
    /// <param name="steps">The results that have a name, which a chain inside another one adds to.</param>
    private ChainWriter(string start, bool isSimple, List<string> steps)
    {
        this.steps = steps;
        current = start;
        isName = start.All(char.IsLetterOrDigit);
        this.isSimple = isSimple;
    }

    internal void Write(IEnumerable<ChainLink> links)
    {
        foreach (var link in links)
        {
            Write(link.Text, link.Call.Arguments);
        }
    }

    public override string ToString()
    {
        return string.Join("; ", steps.Append(current));
    }

    private void Write(CallText text, object?[] arguments)
    {
        var parts = text.Parts;
        if (parts.Count(static part => part.Parameter == 0) != 1 || text.IsBlock)
        {
            NameCurrent();
        }

        StringBuilder result = new();
        Write(result, parts, arguments);
        for (var i = 0; i < arguments.Length; i++)
        {
            if (!parts.Any(part => part.Parameter == i + 1))
            {
                result.Append(CultureInfo.InvariantCulture, $" /* {text.Parameters.ElementAtOrDefault(i + 1)} = {ValueDisplay.Format(arguments[i])} */");
            }
        }

        current = result.ToString();
        isSimple = text.IsSimple;
        isName = false;
        if (text.IsBlock)
        {
            NameCurrent();
        }
    }

    private void Write(StringBuilder result, IReadOnlyList<CallTextPart> parts, object?[] arguments)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var before = i > 0 ? parts[i - 1].Text : "";
            var after = i + 1 < parts.Count ? parts[i + 1].Text : "";
            if (part.Parameter < 0)
            {
                result.Append(part.Text);
            }
            else if (part.Parameter == 0)
            {
                result.Append(Enclose(parts, i, i));
            }
            else if (arguments[part.Parameter - 1] is ICallChain chain && FindRun(parts, i) is var (from, to))
            {
                StringBuilder inner = new();
                CallTextPart[] startParts = [.. parts.Take(from..to)];
                Write(inner, startParts, arguments);
                ChainWriter writer = new(inner.ToString(), CallText.IsWithoutOperators(startParts), steps);
                chain.Write(writer);
                result.Append(writer.Enclose(parts, i, to));
                i = to;
            }
            else
            {
                var value = ValueDisplay.Format(arguments[part.Parameter - 1]);
                result.Append(value.StartsWith('-') && (before == "-" || after == ".") ? $"({value})" : value);
            }
        }
    }

    /// <summary>Puts brackets around the chain so far if it needs them in the place of the parts from <paramref name="from"/> to <paramref name="to"/>.</summary>
    private string Enclose(IReadOnlyList<CallTextPart> parts, int from, int to)
    {
        var before = parts.Take(from).LastOrDefault(static part => part.Text != " ", new("")).Text;
        var after = to + 1 < parts.Count ? parts[to + 1].Text : "";
        return isSimple || (before is "" or "(" or "," && after is "" or ")" or ",") ? current : $"({current})";
    }

    /// <summary>Finds what a chain runs on, when the parts from <paramref name="index"/> are <c>chain.Run(…)</c>.</summary>
    private static (int From, int To)? FindRun(IReadOnlyList<CallTextPart> parts, int index)
    {
        if (index + 3 >= parts.Count || parts[index + 1].Text != "." || parts[index + 2].Text != "Run" || parts[index + 3].Text != "(")
        {
            return null;
        }

        var depth = 1;
        for (var i = index + 4; i < parts.Count; i++)
        {
            depth += parts[i].Text switch { "(" => 1, ")" => -1, _ => 0 };
            if (depth == 0)
            {
                return (index + 4, i);
            }
        }

        return null;
    }

    private void NameCurrent()
    {
        if (isName)
        {
            return;
        }

        var name = string.Create(CultureInfo.InvariantCulture, $"step{steps.Count + 1}");
        steps.Add($"{name} = {current}");
        current = name;
        isSimple = true;
        isName = true;
    }
}