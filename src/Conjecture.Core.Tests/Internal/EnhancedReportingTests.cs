// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class EnhancedReportingTests
{
    [Fact]
    public async Task BuildFailureMessage_AfterShrinking_ShowsTheSmallestExampleFirst()
    {
        var message = await Fail(static x => x >= 1000);

        Assert.Matches(
            @"^Falsifying example found after \d+ examples? \(shrunk \d+ times?\)\r?\nx = 1000\r?\nReproduce with: .*\r?\nSystem.InvalidOperationException: too large\r?\nBefore shrinking:\r?\nx = \d{4,}$",
            message);
    }

    [Fact]
    public async Task BuildFailureMessage_NothingToShrink_ShowsOneExample()
    {
        var message = await Fail(static _ => true, value: 0);

        Assert.Contains("(shrunk 0 times)", message);
        Assert.DoesNotContain("Before shrinking", message);
    }

    [Fact]
    public void AppendOriginal_UsesRegisteredFormatter()
    {
        FormatterRegistry.Register<TaggedInt>(new TaggedIntFormatter());
        System.Text.StringBuilder message = new("end");

        CounterexampleFormatter.AppendOriginal(message, [("n", new TaggedInt(100))]);

        FormatterRegistry.Register<TaggedInt>(null);
        Assert.Equal(["end", "Before shrinking:", "n = TAGGED(100)"], message.ToString().Split(Environment.NewLine));
    }

    private static async Task<string> Fail(Func<int, bool> isTooLarge, int? value = null)
    {
        var strategy = value is { } only ? Strategy.Integers<int>(only, only) : Strategy.Integers<int>();
        var parameters = ((Action<int>)Property).Method.GetParameters();
        var result = await TestRunner.Run(new() { Seed = 1, ExplainFailures = false }, data =>
        {
            if (isTooLarge(strategy.Generate(data)))
            {
                throw new InvalidOperationException("too large");
            }
        });
        return TestCaseHelper.BuildFailureMessage(result, parameters, withStackTrace: false);

        static void Property(int x)
        {
            _ = x;
        }
    }

    private sealed class TaggedInt(int n)
    {
        public int N => n;
    }

    private sealed class TaggedIntFormatter : IValueFormatter<TaggedInt>
    {
        public string Format(TaggedInt value)
        {
            return $"TAGGED({value.N})";
        }
    }
}