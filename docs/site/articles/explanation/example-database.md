# Understanding the example database

Each run of a property uses new random input. So a test that fails today might pass tomorrow, although the bug is still there. To avoid that, Conjecture saves the example that failed, and tries it first in the next run.

## What is saved

The smallest failing example goes into a text file next to the test:

```text
# The smallest example that Conjecture found for a failing test. It is deleted when the test passes.
Integer 12 0 4294967295
```

The file has the random choices behind the value, not the value itself. Here that is the number 12, from the range 0 to 4,294,967,295, which the strategy turns into the `int` 6. This way it works for every type, also for types that can't be serialized.

When a run finds [several failures](../how-to/find-several-bugs.md), the file has an example of each.

## What happens in the next run

1. Conjecture tries the saved examples before it generates new ones.
2. If one still fails, the test fails, and Conjecture tries to shrink it further.
3. An example that passes is removed. When none is left, the file is deleted.

So a file means that a failure is still open. To make sure that a fixed bug doesn't come back, add its input as an [`[Example]`](../reference/attributes.md#example).

## When an example gets lost

After you update Conjecture or change the strategy, the same choices can give another value. If that one passes, the file is deleted although the bug may still be there. If you can't fix a failure right away, add it as an `[Example]`.

A test project with several target frameworks has one file for all of them. If a test fails on only one, a run on another can delete the example.

## With a seed

A test with a `Seed` always generates the same examples. It doesn't read or save any.

## See also

- [How to manage the example database](../how-to/manage-example-database.md), also for whether to commit the files
- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [Reference: Settings](../reference/settings.md)
