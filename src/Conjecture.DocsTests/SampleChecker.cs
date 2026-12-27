// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.DocsTests;

internal static class SampleChecker
{
    /// <summary>Returns what is wrong with the samples of a page, one line for each problem.</summary>
    public static async Task<IReadOnlyList<string>> FindProblems(DocsPage page)
    {
        List<string> problems = [];
        List<Sample> samples = [];
        foreach (var block in page.Blocks.Where(x => !x.IsSkipped))
        {
            if (ApiDescription.FindDifferences(page.Path, block.Line, block.Code) is { } differences)
            {
                problems.AddRange(differences);
            }
            else
            {
                samples.AddRange(Sample.Parse(page.Path, block.Line, block.Framework, block.Code, problems));
            }
        }

        var contexts = page.ReadContext() is { } context
            ? Sample.Parse(page.ContextPath, 1, null, context, problems)
            : [];
        for (var i = 0; i < samples.Count; i++)
        {
            var sample = samples[i];
            // A reader looks up first. What comes below in the same block is another version of the sample.
            var others = samples.Take(i).Reverse()
                .Concat(samples.Skip(i + 1).Where(x => x.Line != sample.Line))
                .Where(x => x.Framework is null || x.Framework == (sample.Framework ?? TestFramework.Xunit))
                .Concat(contexts);
            problems.AddRange(await SampleCompiler.FindProblems(sample, [.. others]));
        }

        return [.. problems.Distinct().Order(StringComparer.Ordinal)];
    }
}