// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using NUnit.Framework;

[assembly: GenerateStrategy<Conjecture.NUnit.Tests.EndToEnd.PlainShape>]

namespace Conjecture.NUnit.Tests.EndToEnd;

public record PlainLine(string Product, int Quantity);

public record PlainOrder(Guid Id, List<PlainLine> Lines);

public abstract record PlainShape;

public record PlainCircle(int Radius) : PlainShape;

[DefaultStrategy]
public class PlainLines : IStrategyProvider<PlainLine>
{
    public Strategy<PlainLine> Create()
    {
        return Strategy.For<PlainLine>(static c => c.Override(static line => line.Quantity, Strategy.Integers(1, 5)));
    }
}

/// <summary>Types without an attribute as test parameters.</summary>
[TestFixture]
public class PlainTypeNUnitE2ETests : PlainGenericTests<PlainShape>
{
    [PropertyTest]
    public void Order_IsGenerated_WithTheDefaultForItsLines(PlainOrder order)
    {
        foreach (var line in order.Lines)
        {
            Assert.That(line.Quantity, Is.InRange(1, 5));
        }
    }
}

public abstract class PlainGenericTests<T>
{
    [PropertyTest]
    public void Value_OfTheTypeArgument_IsGenerated(T value)
    {
        Assert.That(value, Is.Not.Null);
    }
}