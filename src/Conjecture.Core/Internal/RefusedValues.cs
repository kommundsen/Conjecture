// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>Shows an object that couldn't be made, because its constructor or a property threw an exception.</summary>
internal static class RefusedValues
{
    internal static string Format(Type type, (string Name, object? Value)[] arguments, (string Name, object? Value)[] properties)
    {
        StringBuilder text = new($"<new {TypeName.Of(type)}(");
        text.AppendJoin(", ", arguments.Select(static a => $"{a.Name}: {ValueDisplay.Format(a.Value)}")).Append(')');
        if (properties.Length > 0)
        {
            text.Append(" { ").AppendJoin(", ", properties.Select(static p => $"{p.Name} = {ValueDisplay.Format(p.Value)}")).Append(" }");
        }

        return text
            .Append(" throws the exception below. If it is right to refuse these values, limit them: https://ommundsen.dev/Conjecture/articles/how-to/use-source-generators.html#limit-the-values>")
            .ToString();
    }
}