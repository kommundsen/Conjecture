// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

using ConjecturePropertyAttribute = Conjecture.NUnit.PropertyAttribute;

namespace Conjecture.NUnit.Tests;

/// <summary>Runs fixture methods through the adapter and checks that their return value decides the outcome.</summary>
[TestFixture]
public class PropertyReturnValueTests
{
    [TestCase(nameof(Fixture.Void))]
    [TestCase(nameof(Fixture.Bool))]
    [TestCase(nameof(Fixture.TaskOfBool))]
    [TestCase(nameof(Fixture.ValueTaskOfBool))]
    [TestCase(nameof(Fixture.ValueTaskThrowsLate))]
    public void FalseOrThrowingProperty_FailsAndShrinks(string methodName)
    {
        string? failure = Run(methodName);

        Assert.That(failure, Does.Contain("x = 1000"));
    }

    [TestCase(nameof(Fixture.AlwaysTrue))]
    [TestCase(nameof(Fixture.AlwaysTrueAsync))]
    [TestCase(nameof(Fixture.ReturnsNumber))]
    public void HoldingProperty_Passes(string methodName)
    {
        string? failure = Run(methodName);

        Assert.That(failure, Is.Null);
    }

    [TestCase(nameof(Fixture.SampleBool))]
    [TestCase(nameof(Fixture.SampleValueTaskOfBool))]
    public void SampleReturningFalse_FailsWithTheSample(string methodName)
    {
        string? failure = Run(methodName);

        Assert.That(failure, Does.Contain("x = 5000"));
    }

    private static string? Run(string methodName)
    {
        ConjecturePropertyAttribute attribute = new() { Seed = 1UL, Database = false };
        MethodWrapper method = new(typeof(Fixture), methodName);
        TestMethod test = ((ITestBuilder)attribute).BuildFrom(method, null).Single();
        Assert.That(test.RunState, Is.EqualTo(RunState.Runnable), () => $"{test.Properties.Get(PropertyNames.SkipReason)}");
        TestExecutionContext context = new()
        {
            CurrentTest = test,
            CurrentResult = test.MakeTestResult(),
            TestObject = new Fixture(),
        };

        TestResult result = ((ICommandWrapper)attribute).Wrap(new EmptyTestCommand(test)).Execute(context);

        return result.ResultState == ResultState.Success ? null : result.Message;
    }

    private sealed class Fixture
    {
        public void Void(int x)
        {
            if (x >= 1000)
            {
                throw new InvalidOperationException("too large");
            }
        }

        public bool Bool(int x)
        {
            return x < 1000;
        }

        public Task<bool> TaskOfBool(int x)
        {
            return Task.FromResult(x < 1000);
        }

        public async ValueTask<bool> ValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x < 1000;
        }

        public async ValueTask<int> ValueTaskThrowsLate(int x)
        {
            await Task.Yield();
            return x < 1000 ? x : throw new InvalidOperationException("too large");
        }

        public bool AlwaysTrue(int x)
        {
            return x == x + 0;
        }

        public async Task<bool> AlwaysTrueAsync(int x)
        {
            await Task.Yield();
            return x == x + 0;
        }

        public async Task<int> ReturnsNumber(int x)
        {
            await Task.Yield();
            return x;
        }

        [Sample(5000)]
        public bool SampleBool(int x)
        {
            return x != 5000;
        }

        [Sample(5000)]
        public async ValueTask<bool> SampleValueTaskOfBool(int x)
        {
            await Task.Yield();
            return x != 5000;
        }
    }
}