// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class TupleNamesTests
{
    // The attribute has the names of all tuples in the type, also of those in a list and of the hidden one for the eighth item.
    [Fact]
    public void Of_LongAndNestedTuple_FindsEachName()
    {
        var names = Of(static ((List<(int Hidden, int)> A, int, (int Inner, int)? C, int D, int E, int F, int G, int H, (int Last, int) I) x) => { })!;

        Assert.Equal(["A", "Item2", "C", "D", "E", "F", "G", "H", "I"], Enumerable.Range(1, 9).Select(i => names.Find($"Item{i}")!.Value.Name));
        Assert.Null(names.Find("Item1")!.Value.Names);
        Assert.Equal("Inner", names.Find("Item3")!.Value.Names!.Find("Item1")!.Value.Name);
        Assert.Equal("Last", names.Find("Item9")!.Value.Names!.Find("Item1")!.Value.Name);
        Assert.Null(names.Find("Item10"));
    }

    [Fact]
    public void Of_NoTupleOrNoNames_IsNull()
    {
        Assert.Null(Of(static (int x) => { }));
        Assert.Null(Of(static ((int, int) x) => { }));
        Assert.Null(Of(static (List<(int A, int B)> x) => { }));
    }

    private static TupleNames? Of(Delegate test)
    {
        var parameter = test.Method.GetParameters()[^1];
        return TupleNames.Of(parameter, parameter.ParameterType);
    }
}
