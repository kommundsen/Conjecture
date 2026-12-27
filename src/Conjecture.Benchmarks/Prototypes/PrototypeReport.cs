// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Benchmarks.Prototypes;

/// <summary>Measures the prototypes: <c>dotnet run -c Release -- prototype explain constants</c>.</summary>
internal static class PrototypeReport
{
    private static readonly Dictionary<string, Func<Task>> Reports = new()
    {
        ["explain"] = Explain,
        ["constants"] = Constants,
        ["scan"] = Scan,
        ["tested"] = TestedReport.Tested,
        ["labels"] = TestedReport.Labels,
        ["growth"] = GrowthReport.Growth,
        ["maximize"] = GrowthReport.Maximize,
    };

    private static readonly (string Name, Delegate Test)[] ExplainCases =
    [
        ("limit on one of two", (string name, int count) => Check(count <= 1000)),
        ("limit on a double", (double price) => Check(!(price > 1000))),
        ("window", (int age) => Check(age is < 13 or > 19)),
        ("one value", (int x) => Check(x != 4096)),
        ("two arguments equal", (int a, int b) => Check(a == b)),
        ("sum", (int a, int b) => Check((long)a + b <= 1000)),
        ("text length", (string name) => Check(name.Length <= 5)),
        ("empty list", (List<int> items) => Check(items.Count > 0)),
        ("item in a list", (List<int> items, bool flag) => Check(items.TrueForAll(i => i < 1000))),
        ("odd and above 10", (int x) => Check(!(x > 10 && x % 2 != 0))),
        ("passes only together", (int a, int b) => Check(a != 0 && b != 0)),
        ("three, none matters", (int a, string b, bool c) => Check(false)),
        ("another exception", (int divisor, int x) => Check(100 / divisor < 0)),
        ("even numbers only", EvenLimit),
        ("range on the parameter", ([StrategyRange(0, 100)] int percent) => Check(percent < 90)),
        ("one passing value", (int x) => Check(CodeUnderTest.IsSerial(x))),
        ("one passing value, with constants", (int x) => Check(CodeUnderTest.IsSerial(x))),
    ];

    private static readonly (string Name, Delegate Test)[] ConstantCases =
    [
        ("int == 4096", (int bytes) => Check(CodeUnderTest.PagesFor(bytes) > 0)),
        ("status 404 in a switch", (int status) => Check(CodeUnderTest.Describe(status).Length > 0)),
        ("decimal == 249.95", (decimal total) => Check(CodeUnderTest.Discount(total) >= 0)),
        ("double == 37.5", (double t) => Check(double.IsNaN(t) || !double.IsNaN(CodeUnderTest.Correct(t)))),
        ("gap at 10,000", (int amount) => Check(CodeUnderTest.Fee(amount) > 0)),
        ("text == \"REFUND\"", (string text) => Check(CodeUnderTest.IsKnownCommand(text) || text.Length == 0)),
        ("long, async method", async (long id) => Check(await CodeUnderTest.LimitAsync(id) > 0)),
        ("two constants at once", (int region, int amount) => Check(CodeUnderTest.Allows(region, amount))),
        ("behind an interface", (int grams) => Check(CodeUnderTest.ShippingCost(new HeavyShippingRule(), grams) > 0)),
        ("4096, next to a parser", (string pattern, int bytes) => Check(CodeUnderTest.PagesAndPattern(pattern, bytes) > 0)),
        ("404, behind a parser", (string pattern, int status) => Check(CodeUnderTest.DescribeLater(pattern, status).Length > 0)),
        ("control: int.MinValue", (int x) => Check(CodeUnderTest.Fee(1) == 1 && x != int.MinValue && CodeUnderTest.PagesFor(1) == 1)),
        ("control: count > 1000", (int x) => Check(CodeUnderTest.Fee(1) == 1 && x <= 1000)),
        ("control: a == b", (int a, int b) => Check(CodeUnderTest.Fee(1) == 1 && (a != b || a == 0))),
    ];

    internal static async Task Run(string[] names)
    {
        foreach (var name in names.Length > 0 ? names : [.. Reports.Keys])
        {
            await Reports[name]();
        }
    }

    internal static Strategy<int> EvenNumbers()
    {
        return Strategy.Integers<int>().Where(x => x % 2 == 0);
    }

    private static void EvenLimit([FromMethod(nameof(EvenNumbers))] int x)
    {
        Check(x <= 1000);
    }

    private static void Check(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Check failed.");
        }
    }

    internal static async Task<(TestRunResult Result, int Calls)> RunTest(Delegate test, ConjectureSettings settings)
    {
        var calls = 0;
        var parameters = test.Method.GetParameters();
        var result = await TestRunner.RunAsync(settings with { TestParameters = [.. parameters.Select(p => p.Name!)] }, async data =>
        {
            var arguments = SharedParameterStrategyResolver.Resolve(parameters, data);
            calls++;
            await TestCaseHelper.InvokeAsync(test.Method, test.Target, arguments);
        });
        return (result, calls);
    }

    private static async Task Explain()
    {
        const int seeds = 100;
        foreach ((var name, var test) in ExplainCases)
        {
            Dictionary<string, int> outputs = [];
            List<int> shrinking = [];
            List<int> explaining = [];
            var time = TimeSpan.Zero;
            var message = "";
            for (var seed = 1UL; seed <= seeds; seed++)
            {
                (var result, var calls) = await RunTest(test, new() { Seed = seed, SaveExamples = false, MaxExamples = 5000, ExplainFailures = true, UseCodeConstants = name.EndsWith("with constants", StringComparison.Ordinal) });
                if (result.Passed)
                {
                    continue;
                }

                message = TestCaseHelper.BuildFailureMessage(result, test.Method.GetParameters(), withStackTrace: false);
                var lines = message.Split('\n');
                var start = Array.FindIndex(lines, line => line.StartsWith("Minimal", StringComparison.Ordinal)) + 1;
                var output = string.Join("\n", lines.Skip(start == 0 ? 1 : start).TakeWhile(line => !line.StartsWith("Reproduce", StringComparison.Ordinal)));
                outputs[output] = outputs.GetValueOrDefault(output) + 1;
                shrinking.Add(calls - result.ExampleCount - result.Explanation!.Runs);
                explaining.Add(result.Explanation.Runs);
                time += result.Explanation.Time;
            }

            Console.WriteLine($"\n== {name}: {explaining.Count} failures, median runs: shrink {Median(shrinking)}, explain {Median(explaining)} (max {explaining.DefaultIfEmpty().Max()}), {time.TotalMilliseconds / Math.Max(1, explaining.Count):0.00} ms");
            foreach ((var output, var count) in outputs.OrderByDescending(o => o.Value).Take(3))
            {
                Console.WriteLine($"[{count}x]\n{output.TrimEnd()}");
            }
        }

        // A slow test shows what the time limit does.
        Delegate slow = (int a, int b, string c) =>
        {
            Thread.Sleep(20);
            Check(a <= 1000);
        };
        (var slowResult, _) = await RunTest(slow, new() { Seed = 1, SaveExamples = false, ExplainFailures = true });
        Console.WriteLine($"\n== 20 ms per run: {slowResult.Explanation!.Runs} runs, {slowResult.Explanation.Time.TotalSeconds:0.0} s");
        Console.WriteLine(TestCaseHelper.BuildFailureMessage(slowResult, slow.Method.GetParameters(), withStackTrace: false));
    }

    private static async Task Constants()
    {
        const int seeds = 300;
        var all = CodeConstants.In(typeof(PrototypeReport).Assembly);
        var core = CodeConstants.In(typeof(Strategy).Assembly);
        Console.WriteLine($"\nFound in 100 examples, of {seeds} seeds. The whole assembly has {all.Count} constants, and that of Conjecture.Core {core.Count}.");
        Console.WriteLine($"{"",-26}{"without",9}{"assembly",10}{"reachable",11}  constants");
        foreach ((var name, var test) in ConstantCases)
        {
            var reachable = CodeConstants.Reachable(test.Method);
            var without = await FindRate(test, null);
            var assembly = await FindRate(test, all);
            var reached = await FindRate(test, reachable);
            Console.WriteLine($"{name,-26}{without,9:P0}{assembly,10:P0}{reached,11:P0}  {reachable.Count}: {(reachable.Count < 25 ? reachable : "")}");
        }

        static async Task<double> FindRate(Delegate test, CodeConstants? constants)
        {
            var found = 0;
            if (constants is not null)
            {
                CodeConstants.Set(test.Method, constants);
            }

            for (var seed = 1UL; seed <= seeds; seed++)
            {
                (var result, _) = await RunTest(test, new() { Seed = seed, SaveExamples = false, UseCodeConstants = constants is not null, ExplainFailures = false });
                found += result.Passed ? 0 : 1;
            }

            return found / (double)seeds;
        }
    }

    private static async Task Scan()
    {
        Console.WriteLine("\nScan time");
        foreach (var assembly in new[] { typeof(PrototypeReport).Assembly, typeof(Strategy).Assembly, typeof(Microsoft.CodeAnalysis.CSharp.CSharpCompilation).Assembly })
        {
            var started = Stopwatch.GetTimestamp();
            var constants = CodeConstants.In(assembly);
            var time = Stopwatch.GetElapsedTime(started);
            Console.WriteLine($"{assembly.GetName().Name}: {constants.MethodCount} methods, {time.TotalMilliseconds:0} ms, {constants.Integers.Count} integers, {constants.Doubles.Count} doubles, {constants.Decimals.Count} decimals, {constants.Strings.Count} texts ({constants.Strings.Keys.Count(s => s.Length <= 20)} up to 20 characters)");
        }

        // The parser of Conjecture for regular expressions is a larger graph, with real code.
        Delegate regex = (string pattern) => Strategy.Matching(pattern);
        var parser = typeof(Strategy).Assembly.GetTypes().First(t => t.Name == "RegexParser");
        foreach (var method in new[] { regex.Method }.Concat<MethodBase>(parser.GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly).Take(1)))
        {
            var started = Stopwatch.GetTimestamp();
            var constants = CodeConstants.Reachable(method);
            Console.WriteLine($"Reachable from {method.Name}: {constants.MethodCount} methods, {constants.Count} constants, {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
        }

        // What it costs for each example.
        Delegate passing = (int a, string b, double c) => Check(CodeUnderTest.PagesFor(1) == 1);
        foreach (var on in new[] { false, true, false, true })
        {
            var started = Stopwatch.GetTimestamp();
            await RunTest(passing, new() { Seed = 1, SaveExamples = false, UseCodeConstants = on, MaxExamples = 200_000 });
            Console.WriteLine($"200,000 passing examples, constants {(on ? "on" : "off")}: {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
        }
    }

    private static int Median(List<int> values)
    {
        return values.Count == 0 ? 0 : values.Order().ElementAt(values.Count / 2);
    }
}