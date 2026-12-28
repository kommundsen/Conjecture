// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;

namespace Conjecture;

public static partial class Strategy
{
    private const string ParentsTellApart = "The first arguments tell the overloads apart.";

    /// <summary>
    /// Returns a strategy that generates <see cref="List{T}"/> with size in [<paramref name="minSize"/>, <paramref name="maxSize"/>],
    /// in which no two items have the same <paramref name="distinctBy"/>, such as customers with different ids.
    /// When there are too few different values, the list has fewer items, but at least <paramref name="minSize"/>.
    /// </summary>
    /// <param name="elements">The strategy for the items.</param>
    /// <param name="distinctBy">What has to be different, such as <c>c => c.Id</c>. For several members, return a tuple of them.</param>
    /// <param name="minSize">Smallest number of items.</param>
    /// <param name="maxSize">Largest number of items.</param>
    /// <example><code>Strategy.Lists(Strategy.For&lt;Customer&gt;(), distinctBy: c =&gt; c.Id, minSize: 1)</code></example>
    [SuppressMessage("ApiDesign", "RS0026", Justification = "The second argument tells the overloads apart.")]
    public static Strategy<List<T>> Lists<T>(Strategy<T> elements, Func<T, object?> distinctBy, int minSize = 0, int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(distinctBy);
        ThrowIfInvalidSize(minSize, maxSize);
        return new DependentListStrategy<T>(_ => elements, distinctBy, minSize, maxSize);
    }

    /// <summary>
    /// Returns a strategy that generates a <see cref="List{T}"/> of items that each belong to one of <paramref name="parents"/>,
    /// such as orders that belong to a customer. Without parents, the list is empty.
    /// Use it in <see cref="Compose{T}"/>, after the parents were generated.
    /// </summary>
    /// <param name="parents">What the items can belong to. An item gets a random one, so some get several items and others none.</param>
    /// <param name="create">Returns the strategy for an item that belongs to the given parent.</param>
    /// <param name="distinctBy">What has to be different in all items, such as <c>o => o.Id</c>. For several members, return a tuple of them.</param>
    /// <param name="minSize">Smallest number of items.</param>
    /// <param name="maxSize">Largest number of items.</param>
    /// <exception cref="ArgumentException">Thrown when there are no parents, but <paramref name="minSize"/> asks for items.</exception>
    /// <example>
    /// <code>
    /// Strategy&lt;Shop&gt; shops = Strategy.Compose(ctx =&gt;
    /// {
    ///     var customers = ctx.Generate(Strategy.Lists(Strategy.For&lt;Customer&gt;(), distinctBy: c =&gt; c.Id));
    ///     var orders = ctx.Generate(Strategy.ListsLinkedTo(
    ///         customers,
    ///         customer =&gt; Strategy.Decimals(0, 1000, scale: 2).Select(total =&gt; new Order(customer.Id, total))));
    ///     return new Shop(customers, orders);
    /// });
    /// </code>
    /// </example>
    [SuppressMessage("ApiDesign", "RS0026", Justification = ParentsTellApart)]
    public static Strategy<List<T>> ListsLinkedTo<TParent, T>(
        IReadOnlyList<TParent> parents,
        Func<TParent, Strategy<T>> create,
        Func<T, object?>? distinctBy = null,
        int minSize = 0,
        int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(parents);
        ArgumentNullException.ThrowIfNull(create);
        ThrowIfInvalidSize(minSize, maxSize);
        ThrowIfNoParents(parents, minSize, nameof(parents));
        return parents.Count == 0 ? EmptyLists<T>()
            : ListsOf(new LinkStrategy<TParent>(parents).SelectMany(create), distinctBy, minSize, maxSize);
    }

    /// <summary>
    /// Returns a strategy that generates a <see cref="List{T}"/> of items that each belong to one of <paramref name="first"/> and one of
    /// <paramref name="second"/>, such as order lines with an order and a product. When one of them is empty, the list is empty too.
    /// Use it in <see cref="Compose{T}"/>, after both were generated.
    /// </summary>
    /// <param name="first">What the items can belong to. An item gets a random one.</param>
    /// <param name="second">What the items can also belong to. An item gets a random one.</param>
    /// <param name="create">Returns the strategy for an item that belongs to the given parents.</param>
    /// <param name="distinctBy">What has to be different in all items, such as <c>l => (l.OrderId, l.ProductId)</c>.</param>
    /// <param name="minSize">Smallest number of items.</param>
    /// <param name="maxSize">Largest number of items.</param>
    /// <exception cref="ArgumentException">Thrown when there are no parents, but <paramref name="minSize"/> asks for items.</exception>
    [SuppressMessage("ApiDesign", "RS0026", Justification = ParentsTellApart)]
    public static Strategy<List<T>> ListsLinkedTo<TFirst, TSecond, T>(
        IReadOnlyList<TFirst> first,
        IReadOnlyList<TSecond> second,
        Func<TFirst, TSecond, Strategy<T>> create,
        Func<T, object?>? distinctBy = null,
        int minSize = 0,
        int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(create);
        ThrowIfInvalidSize(minSize, maxSize);
        ThrowIfNoParents(first, minSize, nameof(first));
        ThrowIfNoParents(second, minSize, nameof(second));
        return first.Count == 0 || second.Count == 0 ? EmptyLists<T>()
            : ListsOf(new LinkStrategy<TFirst>(first).Zip(new LinkStrategy<TSecond>(second)).SelectMany(pair => create(pair.Item1, pair.Item2)), distinctBy, minSize, maxSize);
    }

    /// <summary>
    /// Returns a strategy that generates a <see cref="List{T}"/> of items that can refer to earlier items in the same list,
    /// such as employees with a manager. The links never form a circle.
    /// </summary>
    /// <param name="create">
    /// Returns the strategy for the next item, and gets the items before it. There are none for the first item, so use
    /// <see cref="ElementOfOrNull{T}(IReadOnlyList{T})"/> to choose one.
    /// </param>
    /// <param name="distinctBy">What has to be different in all items, such as <c>e => e.Id</c>. For several members, return a tuple of them.</param>
    /// <param name="minSize">Smallest number of items.</param>
    /// <param name="maxSize">Largest number of items.</param>
    /// <example>
    /// <code>
    /// Strategy&lt;List&lt;Employee&gt;&gt; employees = Strategy.ListsLinkedToEarlier&lt;Employee&gt;(
    ///     earlier =&gt;
    ///         from id in Strategy.Integers&lt;int&gt;(1, 1000)
    ///         from manager in Strategy.ElementOfOrNull(earlier)
    ///         select new Employee(id, manager?.Id),
    ///     distinctBy: e =&gt; e.Id);
    /// </code>
    /// </example>
    public static Strategy<List<T>> ListsLinkedToEarlier<T>(
        Func<IReadOnlyList<T>, Strategy<T>> create, Func<T, object?>? distinctBy = null, int minSize = 0, int maxSize = 100)
    {
        ArgumentNullException.ThrowIfNull(create);
        ThrowIfInvalidSize(minSize, maxSize);
        return new DependentListStrategy<T>(earlier => create([.. earlier]), distinctBy, minSize, maxSize);
    }

    /// <summary>
    /// Returns a strategy that picks from <paramref name="values"/>, and <see langword="null"/> for about 10% of the values.
    /// Without values, it is always <see langword="null"/>. Use it for a link that can be missing.
    /// </summary>
    public static Strategy<T?> ElementOfOrNull<T>(IReadOnlyList<T> values) where T : class
    {
        ArgumentNullException.ThrowIfNull(values);
        return new ElementOfOrNullStrategy<T>(values);
    }

    // C# can't overload by a constraint, so the type of the parameter differs. A list fits both, and only one constraint.
    /// <summary>
    /// Returns a strategy that picks from <paramref name="values"/>, such as ids, and <see langword="null"/> for about 10% of the values.
    /// Without values, it is always <see langword="null"/>. Use it for a link that can be missing.
    /// </summary>
    public static Strategy<T?> ElementOfOrNull<T>(IReadOnlyCollection<T> values) where T : struct
    {
        ArgumentNullException.ThrowIfNull(values);
        return new ElementOfOrNullValueStrategy<T>([.. values]);
    }

    private static Strategy<List<T>> ListsOf<T>(Strategy<T> elements, Func<T, object?>? distinctBy, int minSize, int maxSize)
    {
        return distinctBy is null ? Lists(elements, minSize, maxSize) : Lists(elements, distinctBy, minSize, maxSize);
    }

    private static Strategy<List<T>> EmptyLists<T>()
    {
        return Constant(0).Select(static _ => new List<T>());
    }

    private static void ThrowIfNoParents<T>(IReadOnlyList<T> parents, int minSize, string name)
    {
        if (parents.Count == 0 && minSize > 0)
        {
            throw new ArgumentException($"There is nothing to link to, but minSize is {minSize}. Generate at least one, or use minSize: 0.", name);
        }
    }
}
