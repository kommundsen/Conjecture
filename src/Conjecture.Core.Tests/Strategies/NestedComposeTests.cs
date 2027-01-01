// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.Strategies;

/// <summary><c>context.Generate(body)</c> is short for <c>context.Generate(Strategy.Compose(body))</c>.</summary>
public sealed class NestedComposeTests
{
    [Fact]
    public void ShortForm_GivesTheSameValuesAsTheLongForm()
    {
        var longForm = Strategy.Compose(static ctx => Long(ctx, 4)).WithSeed(1UL);
        var shortForm = Strategy.Compose(static ctx => Short(ctx, 4)).WithSeed(1UL);

        Assert.Equal(longForm.Stream(200), shortForm.Stream(200));
    }

    [Fact]
    public async Task ShortForm_ShrinksAsTheLongFormDoes()
    {
        var longForm = await SmallestWithLargeNumberAsync(Strategy.Compose(static ctx => Long(ctx, 4)));
        var shortForm = await SmallestWithLargeNumberAsync(Strategy.Compose(static ctx => Short(ctx, 4)));

        Assert.Equal(longForm, shortForm);
    }

    [Fact]
    public void NullBody_Throws()
    {
        var strategy = Strategy.Compose(static ctx => ctx.Generate((Func<IGenerationContext, int>)null!));

        Assert.Throws<ArgumentNullException>(() => strategy.WithSeed(1UL).Sample());
    }

    private static string Long(IGenerationContext ctx, int depth)
    {
        return depth > 0 && ctx.Generate(Strategy.Booleans())
            ? $"({LongPart(ctx, depth - 1)}+{LongPart(ctx, depth - 1)})"
            : $"{ctx.Generate(Strategy.Integers<int>(0, 100))}";
    }

    private static string LongPart(IGenerationContext ctx, int depth)
    {
        return ctx.Generate(Strategy.Compose(inner => Long(inner, depth)));
    }

    private static string Short(IGenerationContext ctx, int depth)
    {
        return depth > 0 && ctx.Generate(Strategy.Booleans())
            ? $"({ShortPart(ctx, depth - 1)}+{ShortPart(ctx, depth - 1)})"
            : $"{ctx.Generate(Strategy.Integers<int>(0, 100))}";
    }

    private static string ShortPart(IGenerationContext ctx, int depth)
    {
        return ctx.Generate(inner => Short(inner, depth));
    }

    private static bool HasOnlySmallNumbers(string text)
    {
        return !text.Split('(', ')', '+').Any(static part => int.TryParse(part, out var n) && n >= 50);
    }

    private static async Task<string> SmallestWithLargeNumberAsync(Strategy<string> strategy)
    {
        var found = await Property.FindCounterexample(
            strategy,
            HasOnlySmallNumbers,
            settings: new ConjectureSettings { Seed = 1UL, MaxExamples = 500 });

        return Assert.IsType<Counterexample<string>>(found).Value;
    }
}