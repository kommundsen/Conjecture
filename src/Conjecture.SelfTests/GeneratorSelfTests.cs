// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;
using Conjecture.Xunit.V3;

using Xunit;

namespace Conjecture.SelfTests;

[Arbitrary]
public partial record SelfPoint(int X, int Y);

[Arbitrary]
public partial record SelfLabel(string Text);

[Arbitrary]
public partial record SelfEvent(SelfLabel Label, bool Active);

[Arbitrary]
public partial record SelfCode([StrategyRegex("^[A-Z]{2}-[0-9]{3}$")] string Value);

public class GeneratorSelfTests
{
    [Property(MaxExamples = 50)]
    public void GeneratedRecord_StrategyRegexMember_MatchesPattern(SelfCode code)
    {
        Assert.Matches("^[A-Z]{2}-[0-9]{3}$", code.Value);
    }

    [Property(MaxExamples = 20, Seed = 1UL)]
    public void GeneratedRecord_UsedAsPropertyParameter_GeneratesValidInstances(SelfPoint p)
    {
        Assert.NotNull(p);
    }

    [Property]
    public async Task GeneratedStrategy_Select_TransformsValues()
    {
        Strategy<int> xStrategy = new SelfPointArbitrary().Create().Select(p => p.X);
        ConjectureSettings settings = new() { Seed = 2UL, MaxExamples = 20, Database = false };

        var result = await TestRunner.Run(settings, data => _ = xStrategy.Generate(data));

        Assert.True(result.Passed);
    }

    [Property]
    public async Task GeneratedStrategy_Where_FiltersValues()
    {
        Strategy<SelfPoint> positivePoints = new SelfPointArbitrary().Create()
            .Where(p => p.X > 0 && p.Y > 0);
        ConjectureSettings settings = new() { Seed = 3UL, MaxExamples = 20, Database = false };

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

    [Property(MaxExamples = 20, Seed = 4UL)]
    public void GeneratedNestedRecord_CrossReference_ResolvesInnerType(SelfEvent e)
    {
        Assert.NotNull(e);
        Assert.NotNull(e.Label);
        Assert.NotNull(e.Label.Text);
    }

    [Property]
    public async Task GeneratedStrategy_SelectMany_ComposesCorrectly()
    {
        Strategy<SelfLabel> labelStrategy = new SelfLabelArbitrary().Create();
        Strategy<(SelfPoint Point, SelfLabel Label)> paired =
            new SelfPointArbitrary().Create()
                .SelectMany(p => labelStrategy.Select(l => (Point: p, Label: l)));

        ConjectureSettings settings = new() { Seed = 5UL, MaxExamples = 20, Database = false };

        var result = await TestRunner.Run(settings, data =>
        {
            (var point, var label) = paired.Generate(data);
            Assert.NotNull(point);
            Assert.NotNull(label);
        });

        Assert.True(result.Passed);
    }
}