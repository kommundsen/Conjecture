# Tutorial 4: Shrinking Explained

The first input that fails is often large:

```text
items = [847, -29341, 0, 5, 1024, -7, 42, 331, 0, -88, 16]
```

It's hard to see what matters here. So Conjecture looks for a smaller input that also fails:

```text
items = [0]
```

Now you can see that the code fails for a list with one item. This is called shrinking. It works for every strategy, also your own, and you don't write any code for it.

## Examples

Numbers shrink toward zero:

```csharp
[PropertyTest]
public bool Ints_are_small(int value) => value is > -100 and < 100;
```

This gives `-100`, one of the two failing values closest to zero.

Strings get shorter, with simpler characters:

```csharp
[PropertyTest]
public bool Strings_are_short(string value) => value.Length < 5;
```

This gives five spaces.

Collections lose the items that don't matter:

```csharp
[PropertyTest]
public bool Lists_are_sorted(List<int> items)
{
    for (int i = 1; i < items.Count; i++)
        if (items[i] < items[i - 1]) return false;
    return true;
}
```

This gives `[0, -1]`.

## Which other values fail

Conjecture then tries other values, and says which of them fail too:

```text
name = ""     // every value tried fails
count = 1001  // fails from 1001 up
```

Here the name doesn't matter, and the bug starts at 1001. See [Which other values fail](../explanation/shrinking.md#which-other-values-fail).

[Understanding shrinking](../explanation/shrinking.md) says how it works.

## Next

[Tutorial 5: Framework Adapters](05-framework-adapters.md)
