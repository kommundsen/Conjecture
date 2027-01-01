---
name: conjecture-plant-mistakes
description: >
  Checks whether property tests written with Conjecture are good enough: plants realistic mistakes in a copy of the code, counts
  which ones the tests find, and improves the tests for the others. Use when asked whether tests or properties are strong enough,
  what they miss, or after writing properties for important code.
---

# Check your properties with planted mistakes

Passing tests don't say what they would miss. Put mistakes in the code, one at a time, and see which ones the tests find.

## 1. Make a copy

Copy the repository to a folder outside of it, with the changes that aren't committed. `git ls-files -co --exclude-standard` lists the files, without build output. Plant only in the copy, never in the user's files.

Run the tests in the copy. They must pass before you start.

## 2. Choose the mistakes

Read the code under test, not its tests: knowing the tests makes you choose what they find. If you wrote or read them, let an agent that hasn't seen them write the list, if you can. Write the list before you run anything, 8 to 12 mistakes for a class and up to 30 for something that must never be wrong.

A good mistake:

- is one that a person could make and a reviewer could miss
- gives a wrong answer that matters to a user. Finish the sentence "then a user would see ..."
- is small, in one place, and compiles
- is not obvious from the first input. If everything breaks, every test finds it

Look for:

- a check that is missing, or checks only the first or last part
- a special case that is forgotten: empty, zero, negative, equal items, the last item
- a limit that is off by one
- two things taken for the same: two fields, two keys that differ only in case, an item and its copy
- an answer that is remembered and then used for other input
- an error that is swallowed, or a wrong answer instead of an error
- a step left out that is rarely needed, such as a carry, an escape or a rounding
- in text for people: the wrong number or name, a plural, a missing unit, or a sentence that says the opposite

Leave out changes to speed and to texts that nobody relies on. Don't just swap operators: a tool can do that, and most of those mistakes are easy to find.

## 3. Plant them with a switch

Build once and choose the mistake when the tests start. Add this to the code under test, in the copy:

```csharp
internal static class Planted
{
    private static readonly string? Mistake = Environment.GetEnvironmentVariable("PLANTED");

    public static bool Is(int number) => Mistake == number.ToString();
}
```

To plant in several projects, make the class `public` in one that the others reference, or add one to each.

Each mistake is then one condition:

```csharp
public static class Shipping
{
    public static decimal Cost(decimal total)
    {
        // 1: an order of exactly 50 isn't free
        return (Planted.Is(1) ? total > 50 : total >= 50) ? 0 : 4.95m;
    }
}
```

Also turn off saved examples, in the test project of the copy. Otherwise an input that found one mistake is tried on the next one, and the result looks better than it is:

```csharp
[assembly: Conjecture.ConjectureSettings(SaveExamples = false)]
```

If the project already has this attribute, add `SaveExamples = false` to it. Delete `*.conjecture.txt` files in the copy.

Read the diff of the copy before you run: without a mistake chosen, each changed line must do what it did before.

## 4. Run

Build, and run once without a mistake. All tests must pass. Note how many ran. Then run the tests for each mistake, in Bash:

```bash
dotnet build -p:EnforceCodeStyleInBuild=false -p:TreatWarningsAsErrors=false
for i in $(seq 1 12); do
  if PLANTED=$i timeout 300 dotnet test --no-build > "planted-$i.txt" 2>&1; then result=missed; else result=found; fi
  echo "$i $result $(grep -ioE 'total( tests)?: *[0-9]+' "planted-$i.txt" | tr '\n' ' ')"
done
```

or in PowerShell:

```powershell
dotnet build -p:EnforceCodeStyleInBuild=false -p:TreatWarningsAsErrors=false
foreach ($i in 1..12) {
  $env:PLANTED = $i
  dotnet test --no-build *> "planted-$i.txt"
  $result = if ($LASTEXITCODE -eq 0) { "missed" } else { "found" }
  $ran = (Select-String "planted-$i.txt" -Pattern 'total( tests)?: *\d+' -AllMatches).Matches.Value
  "$i $result $ran"
}
Remove-Item Env:PLANTED
```

**Each line must show as many tests as the run without a mistake.** With no count, or another one, the line means nothing. A filter that matches no tests gives "missed" with VSTest, and "found" with Microsoft.Testing.Platform.

- Measure one run first, and multiply it by the number of mistakes. If that is too long, run only the properties of this code for every mistake, and the other tests only for those that the properties missed. `ReportMultipleBugs = false` in the attribute above saves up to 5 seconds for each property that fails. Don't lower `MaxExamples`, because that changes what the tests find.
- Run only the tests of this code, if the project has many.
- Read the output of each one that was found. A failed build or a crash while starting also looks like "found".
- If the failure has nothing to do with the mistake, run that test alone, with and without the mistake. It can be a test that sometimes fails by itself.
- A mistake can make the code hang. Add `DeadlineMilliseconds = 5000` to the attribute above, well over what an example takes, so that a property fails after seconds. `timeout` is for the other tests, and PowerShell has none in this loop. A hang counts as found, but say how.
- Don't run many at the same time if the tests depend on time.
- Run the missed ones 3 times, because the input is random. One that is found only sometimes counts as weak.
- Note which tests found it: the properties, the tests that were there before, or both. If only normal tests did, the properties still miss it. That is fine if no rule fits better than a known answer, as for much of the exact wording of a text. Say so.

## 5. Explain each miss

Find an input by hand for which the mistake gives a wrong answer. Then:

| Reason | What to do |
|---|---|
| There is no such input | The mistake is harmless. Take it out of the count, and say so |
| The tests never make such an input | Change the strategy. `Property.Label` shows how often it comes up |
| The input comes up, but no rule notices | Write a rule that does |
| It comes up too rarely | Make it more likely in the strategy. Raise `MaxExamples` only if that isn't possible |

Write rules about what the code promises, not about the mistake. A test that only finds the one you planted is no use for the next one. The skill `conjecture-write-properties` says how.

## 6. Improve the tests

Change the tests in the user's repository, and copy them to the copy. They must pass on the real code. If one fails there, you may have found a real bug: show it to the user before anything else.

Run all mistakes again, because a new strategy can lose what the old one found.

Then plant 5 to 10 new mistakes of other kinds or in other places, which you didn't think of while you improved the tests. How many of these are found says more than the first list, which the tests now fit. If some are missed, go back to step 5, and then make another new list. Stop when a new list is all found, or after three new lists.

## 7. Report

| # | Mistake | Tests before | After |
|---|---|---|---|
| 1 | An order of exactly 50 isn't free | missed | found by `Cost_IsFreeFrom50` |

Say how many were found before and after, how many of each new list in step 6 were found the first time, which are still missed and why, and which were harmless. The rate of the last new list is the best guess for the next mistake. The number depends on the mistakes you chose, so don't present it as a grade. Make sure that nothing planted is in the user's repository, also no new `*.conjecture.txt` file, and delete the copy.
