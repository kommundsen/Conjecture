// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

[GenerateStrategy]
public partial record SelfPoint(int X, int Y);

[GenerateStrategy]
public partial record SelfLabel(string Text);

[GenerateStrategy]
public partial record SelfEvent(SelfLabel Label, bool Active);

[GenerateStrategy]
public partial record SelfCode([StrategyRegex("^[A-Z]{2}-[0-9]{3}$")] string Value);

public class GeneratorSelfTests
{
    [PropertyTest(MaxExamples = 50)]
    public void GeneratedRecord_StrategyRegexMember_MatchesPattern(SelfCode code)
    {
        Assert.Matches("^[A-Z]{2}-[0-9]{3}$", code.Value);
    }

    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void GeneratedRecord_UsedAsPropertyParameter_GeneratesValidInstances(SelfPoint p)
    {
        Assert.NotNull(p);
    }

    [PropertyTest]
    public async Task GeneratedStrategy_Select_TransformsValues()
    {
        Strategy<int> xStrategy = new SelfPointStrategyProvider().Create().Select(p => p.X);
        ConjectureSettings settings = new() { Seed = 2UL, MaxExamples = 20, SaveExamples = false };

        var result = await TestRunner.Run(settings, data => _ = xStrategy.Generate(data));

        Assert.True(result.Passed);
    }

    [PropertyTest]
    public async Task GeneratedStrategy_Where_FiltersValues()
    {
        Strategy<SelfPoint> positivePoints = new SelfPointStrategyProvider().Create()
            .Where(p => p.X > 0 && p.Y > 0);
        ConjectureSettings settings = new() { Seed = 3UL, MaxExamples = 20, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var p = positivePoints.Generate(data);
            if (p.X <= 0 || p.Y <= 0)
            {
                throw new InvalidOperationException("filter violated");
            }
        });

        Assert.True(result.Passed);
    }

    [PropertyTest(MaxExamples = 20, Seed = 4UL)]
    public void GeneratedNestedRecord_CrossReference_ResolvesInnerType(SelfEvent e)
    {
        Assert.NotNull(e);
        Assert.NotNull(e.Label);
        Assert.NotNull(e.Label.Text);
    }

    [PropertyTest]
    public async Task GeneratedStrategy_SelectMany_ComposesCorrectly()
    {
        Strategy<SelfLabel> labelStrategy = new SelfLabelStrategyProvider().Create();
        Strategy<(SelfPoint Point, SelfLabel Label)> paired =
            new SelfPointStrategyProvider().Create()
                .SelectMany(p => labelStrategy.Select(l => (Point: p, Label: l)));

        ConjectureSettings settings = new() { Seed = 5UL, MaxExamples = 20, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            (var point, var label) = paired.Generate(data);
            Assert.NotNull(point);
            Assert.NotNull(label);
        });

        Assert.True(result.Passed);
    }
}