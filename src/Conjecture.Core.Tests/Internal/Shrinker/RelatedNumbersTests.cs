// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

namespace Conjecture.Core.Tests.Internal.Shrinker;

/// <summary>Numbers that decide what other numbers mean, so that only several changes at once give a smaller example.</summary>
public class RelatedNumbersTests
{
    [Fact]
    public async Task ThreeEdges_NeedOnlyThreeNodes()
    {
        await Reaches(
            static text => text.StartsWith("3:", StringComparison.Ordinal) && text.Count(static c => c == '(') == 3,
            Strategy.Compose(static ctx =>
            {
                var nodes = ctx.Generate(Strategy.Integers(2, 8));
                var edges = ctx.Generate(Strategy.Lists(Strategy.Tuples(Strategy.Integers(0, nodes - 1), Strategy.Integers(0, nodes - 1)), 0, 12));
                var different = edges.Where(static edge => edge.Item1 != edge.Item2)
                    .Select(static edge => (Math.Min(edge.Item1, edge.Item2), Math.Max(edge.Item1, edge.Item2)))
                    .Distinct();
                return new Draw($"{nodes}: {string.Join(" ", edges)}", different.Count() >= 3);
            }));
    }

    [Fact]
    public async Task SizesOfAllBoxes_ThenWhatIsInEach()
    {
        await Reaches(
            static text => text == "[2: 2]",
            Strategy.Compose(static ctx =>
            {
                var count = ctx.Generate(Strategy.Integers(1, 6));
                int[] sizes = [.. Enumerable.Range(0, count).Select(_ => ctx.Generate(Strategy.Integers(1, 5)))];
                string[] contents = [.. sizes.Select(size => ctx.Generate(Strategy.Strings(0, size)))];
                return new Draw(
                    string.Join(" ", sizes.Zip(contents, static (size, content) => $"[{size}: {content.Length}]")),
                    contents.Any(static content => content.Length >= 2));
            }));
    }

    [Fact]
    public async Task ListOfSizes_ThenAFlagForEach()
    {
        await Reaches(
            static text => text == "(2, True)",
            Strategy.Compose(static ctx =>
            {
                var sizes = ctx.Generate(Strategy.Lists(Strategy.Integers(1, 5), 1, 6));
                (int Size, bool Flag)[] boxes = [.. sizes.Select(size => (size, ctx.Generate(Strategy.Booleans())))];
                return new Draw(string.Join(" ", boxes), boxes.Any(static box => box.Size >= 2 && box.Flag));
            }));
    }

    [Fact]
    public async Task ShelfWithSomePlacesFilled()
    {
        // Seed 1 ended with the second place filled, because a pass threw away the smaller example that it had found.
        await Reaches(
            static text => text == "[2: 0]",
            Strategy.Compose(static ctx =>
            {
                List<string> shelves = [];
                var fails = false;
                foreach (var size in ctx.Generate(Strategy.Lists(Strategy.Integers(1, 5), 1, 4)))
                {
                    var places = ctx.Generate(Strategy.Permutations([.. Enumerable.Range(0, size)]));
                    var filled = ctx.Generate(Strategy.OneOf(Strategy.Constant(size), Strategy.Integers(0, size)));
                    shelves.Add($"[{size}: {string.Join(" ", places.Take(filled))}]");
                    fails |= filled > 0 && filled < size;
                }

                return new Draw(string.Join(" ", shelves), fails);
            }));
    }

    private static async Task Reaches(Func<string, bool> isSmallest, Strategy<Draw> strategy)
    {
        for (ulong seed = 1; seed <= 25; seed++)
        {
            var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                strategy,
                static draw =>
                {
                    if (draw.Fails)
                    {
                        throw new FormatException();
                    }
                },
                new() { Seed = seed, MaxExamples = 1000, SaveExamples = false, ExplainFailures = false, ReportMultipleBugs = false },
                TestContext.Current.CancellationToken));

            var smallest = Regex.Match(failure.Message, "Text = \"(.*?)\"").Groups[1].Value;
            Assert.True(isSmallest(smallest), $"Seed {seed}: {failure.Message}");
        }
    }

    private sealed record Draw(string Text, bool Fails);
}