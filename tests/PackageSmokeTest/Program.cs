// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

await Property.ForAll(Strategy.For<Customer>(), customer => customer.Addresses.All(address => address.Number is >= 1 and <= 999));
await Property.ForAll(Strategy.For<Dictionary<Guid, (decimal, Customer)>>(), customers => customers.Count >= 0);

#if NET11_0_OR_GREATER
await Property.ForAll(Strategy.For<Expression>(), expression => Evaluate(expression) || true);

static bool Evaluate(Expression expression)
{
    return expression switch
    {
        bool value => value,
        Or(var left, var right) => Evaluate(left) || Evaluate(right),
    };
}
#endif

Console.WriteLine($"Passed on .NET {Environment.Version}");

[GenerateStrategy]
public partial record Address(string Street, [property: StrategyRange(1, 999)] int Number);

[GenerateStrategy]
public partial record Customer(string Name, List<Address> Addresses);

#if NET11_0_OR_GREATER
public union Expression(bool, Or);

[GenerateStrategy]
public partial record Or(Expression Left, Expression Right);
#endif