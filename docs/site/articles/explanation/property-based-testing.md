# Understanding property-based testing

A normal test checks one input:

```csharp
[Fact]
public void Sort_empty_list_returns_empty()
{
    Assert.Equal(new List<int>(), MySort.Sort(new List<int>()));
}

[Fact]
public void Sort_single_element_returns_same()
{
    Assert.Equal(new List<int> { 1 }, MySort.Sort(new List<int> { 1 }));
}
```

It only finds bugs for the inputs that you think of. A property says what must be true for every input:

```csharp
[PropertyTest]
public bool Sort_preserves_length(List<int> items)
{
    return MySort.Sort(items).Count == items.Count;
}

[PropertyTest]
public bool Sort_output_is_ordered(List<int> items)
{
    List<int> sorted = MySort.Sort(items);
    for (int i = 1; i < sorted.Count; i++)
    {
        if (sorted[i] < sorted[i - 1]) return false;
    }
    return true;
}
```

Conjecture calls each of these with 100 lists. Some are random, and others have [values that often break code](../reference/strategies.md#edge-cases), such as empty lists, duplicates and `int.MinValue`.

## Failures are small

A random list that fails can have a hundred items when two are enough. Conjecture shrinks it, for example to `[0, -1]` for a broken sort. You don't write any code for that. See [Understanding shrinking](shrinking.md).

## When to use it

Properties work well for:

- **Code without side effects**, such as sorting, parsing and calculations
- **Writing and reading back**, such as serializers
- **A new version of old code**, which should [give the same answers](../how-to/compare-old-and-new-code.md)
- **Things with state**, such as a queue or a cache. See [How to test stateful systems](../how-to/test-stateful-systems.md)

Use a normal test when:

- You know the exact output for one input
- Each call is slow or can't be undone, such as a call to a real service

## Compared with other libraries

Conjecture works like [Hypothesis](https://hypothesis.works/) for Python. In QuickCheck and FsCheck, a generator can have a shrinker of its own. Conjecture shrinks the random choices behind a value instead, so it can shrink everything that it can generate.

## See also

- [Quick Start](../quick-start.md)
- [Tutorial 1](../tutorials/01-your-first-property-test.md)
- [Porting Guide](../porting-guide.md)
