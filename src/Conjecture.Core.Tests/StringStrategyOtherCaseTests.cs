// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class StringStrategyOtherCaseTests
{
    [Fact]
    public void ForOtherCase_ChangesOnlyTheCase()
    {
        var strategy = Strategy.Strings();
        var changed = 0;
        for (var seed = 1UL; seed <= 100; seed++)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(seed));
            var text = strategy.Generate(data);

            var other = strategy.Generate(ConjectureData.ForOtherCase(data.IRNodes));

            Assert.Equal(text, other, ignoreCase: true);
            Assert.Equal(text.Length, other.Length);
            changed += text == other ? 0 : 1;
        }

        Assert.InRange(changed, 30, 100);
    }

    [Fact]
    public void ForOtherCase_CharacterIsNotAllowed_KeepsTheLetter()
    {
        var strategy = Strategy.Strings("abC", 5, 5);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1));
        var text = strategy.Generate(data);

        Assert.Equal(text, strategy.Generate(ConjectureData.ForOtherCase(data.IRNodes)));
    }
}
