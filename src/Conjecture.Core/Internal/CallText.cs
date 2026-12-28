// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// The code of a call, with the places of its parameters. It comes from the source code of a lambda, so this reads just enough C# to find
/// names: a name in a text or after a dot is no parameter.
/// </summary>
internal sealed class CallText
{
    private CallText(string source, string body, IReadOnlyList<CallTextPart> parts, IReadOnlyList<string> parameters)
    {
        Source = source;
        Body = body;
        Parts = parts;
        Parameters = parameters;
        IsBlock = body.StartsWith('{');
        IsSimple = IsWithoutOperators(parts);
    }

    /// <summary>The whole lambda, on one line.</summary>
    internal string Source { get; }

    /// <summary>What the lambda does, on one line.</summary>
    internal string Body { get; }

    internal IReadOnlyList<CallTextPart> Parts { get; }

    /// <summary>The names of the parameters. The first one is what the call is made on.</summary>
    internal IReadOnlyList<string> Parameters { get; }

    /// <summary>Whether the body is statements and not an expression.</summary>
    internal bool IsBlock { get; }

    /// <summary>Whether something can follow the body without brackets around it.</summary>
    internal bool IsSimple { get; }

    internal static CallText Parse(string expression, Delegate call)
    {
        string[] parameters = [.. call.Method.GetParameters().Select(static parameter => parameter.Name ?? "")];
        expression = string.IsNullOrWhiteSpace(expression) ? "call" : expression;
        var source = string.Concat(new CSharpReader(expression, []).Read().Select(static part => part.Text)).Trim();
        var arrow = source.IndexOf("=>", StringComparison.Ordinal);

        // The name of a method, or a variable with a delegate.
        var body = arrow < 0 || arrow + 2 == source.Length ? $"{source}({string.Join(", ", parameters)})" : source[(arrow + 2)..].Trim();
        return new(source, body, new CSharpReader(body, parameters).Read(), parameters);
    }

    /// <summary>Whether something can follow the code without brackets around it.</summary>
    internal static bool IsWithoutOperators(IReadOnlyList<CallTextPart> parts)
    {
        var depth = 0;
        foreach (var part in parts)
        {
            depth += part.Text switch { "(" or "[" or "{" => 1, ")" or "]" or "}" => -1, _ => 0 };
            if (depth == 0 && part.Parameter < 0 && part.Text is " " or "+" or "-" or "*" or "/" or "%" or "&" or "|" or "^" or "~" or "=")
            {
                return false;
            }
        }

        // "!" at the end only tells the compiler that it isn't null.
        return parts is not [{ Text: "!" }, ..];
    }
}

/// <summary>A piece of code.</summary>
/// <param name="Text">The code.</param>
/// <param name="Parameter">The index of the parameter that it names, or -1.</param>
internal readonly record struct CallTextPart(string Text, int Parameter = -1);