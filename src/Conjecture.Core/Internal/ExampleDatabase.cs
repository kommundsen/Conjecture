// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Globalization;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Internal;

/// <summary>
/// Keeps the smallest failing example of each test in a text file, one IR node per line (ADR-0068). A test that fails in several
/// ways has one for each (ADR-0076).
/// </summary>
internal sealed class ExampleDatabase(string directory, ILogger? logger = null)
{
    private const string Header = "# The smallest example that Conjecture found for a failing test. It is deleted when the test passes.";
    private const string NextHeader = "# The smallest example that fails in another way.";

    private readonly ILogger logger = logger ?? NullLogger.Instance;

    internal void Save(string testId, IReadOnlyList<IRNode> nodes)
    {
        SaveAll(testId, [nodes]);
    }

    internal void SaveAll(string testId, IReadOnlyList<IReadOnlyList<IRNode>> examples)
    {
        try
        {
            var path = PathOf(testId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // Another test run may read the file at the same time, so it never sees half of it.
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
            File.WriteAllText(temporaryPath, string.Concat(examples.SelectMany(LinesOf).Select(line => line + "\n")));
            File.Move(temporaryPath, path, overwrite: true);
            Log.DatabaseSaved(logger, testId);
        }
        catch (Exception ex)
        {
            Log.DatabaseError(logger, ex.Message, ex);
        }
    }

    internal void Delete(string testId)
    {
        try
        {
            var path = PathOf(testId);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Log.DatabaseError(logger, ex.Message, ex);
        }
    }

    /// <summary>Returns <see langword="null"/> if there is no saved example, or none that can be read.</summary>
    internal IReadOnlyList<IReadOnlyList<IRNode>>? Load(string testId)
    {
        try
        {
            var path = PathOf(testId);
            if (!File.Exists(path))
            {
                return null;
            }

            List<List<IRNode>> examples = [[]];
            foreach (var line in File.ReadLines(path))
            {
                if (line == NextHeader)
                {
                    examples.Add([]);
                }
                else if (line.Length > 0 && line[0] != '#')
                {
                    examples[^1].Add(Parse(line));
                }
            }

            Log.DatabaseReplaying(logger, testId);
            return examples;
        }
        catch (Exception ex)
        {
            Log.DatabaseError(logger, ex.Message, ex);
            return null;
        }
    }

    private string PathOf(string testId)
    {
        return Path.Combine(directory, testId + ".conjecture.txt");
    }

    private static IEnumerable<string> LinesOf(IReadOnlyList<IRNode> nodes, int index)
    {
        return nodes.Select(Format).Prepend(index == 0 ? Header : NextHeader);
    }

    private static string Format(IRNode node)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{node.Kind} {node.Value} {node.Min} {node.Max}");
    }

    private static IRNode Parse(string line)
    {
        var parts = line.Split(' ');
        return IRNode.For(Enum.Parse<IRNodeKind>(parts[0]), Number(1), Number(2), Number(3));

        ulong Number(int index)
        {
            return ulong.Parse(parts[index], CultureInfo.InvariantCulture);
        }
    }
}