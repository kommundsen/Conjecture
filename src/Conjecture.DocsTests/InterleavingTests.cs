// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.DocsTests;

/// <summary>
/// Runs the helper class of the how-to page about timing bugs against correct code of each kind, so that it doesn't blame it.
/// </summary>
public sealed class InterleavingTests
{
    private const string Page = "docs/site/articles/how-to/find-timing-bugs.md";

    /// <summary>Orders of up to 11 numbers, the same in each run.</summary>
    private static IEnumerable<int[]> Orders()
    {
        Random random = new(1);
        return Enumerable.Range(0, 200).Select(i => Enumerable.Range(0, i % 12).Select(_ => random.Next(10)).ToArray()).ToList();
    }

    [Fact]
    public void Class_IsTheOneOnThePage()
    {
        var file = DocsPage.ReadText("src/Conjecture.DocsTests/Interleaving.cs").ReplaceLineEndings("\n");
        var page = DocsPage.ReadText(Page).ReplaceLineEndings("\n");

        // The page leaves out the license header.
        Assert.Contains("```csharp\n" + file[(file.IndexOf("\n\n", StringComparison.Ordinal) + 2)..] + "```\n", page);
    }

    [Fact]
    public void ConfigureAwaitFalse_RunsBeforeTheNextPlaceGoesOn()
    {
        foreach (var order in Orders())
        {
            Interleaving net = new(order, configureAwaitFalse: true);
            var answered = false;
            bool? answeredBeforeLater = null;
            async Task StandIn() => await net.Point("answer");
            async Task Library()
            {
                await StandIn().ConfigureAwait(false);
                answered = true;
            }

            net.Run(Library, async () =>
            {
                await net.Point("later");
                answeredBeforeLater = net.Log[0] == "later" || answered;
            });

            Assert.True(answeredBeforeLater, string.Join(", ", net.Log));
        }
    }

    [Fact]
    public void RunContinuationsAsynchronously_RunsBeforeTheNextPlaceGoesOn()
    {
        foreach (var order in Orders())
        {
            Interleaving net = new(order);
            TaskCompletionSource signal = new(TaskCreationOptions.RunContinuationsAsynchronously);
            var answered = false;
            var answeredBeforeLater = false;

            net.Run(
                async () =>
                {
                    await net.Point("first");
                    await signal.Task;
                    answered = true;
                },
                async () =>
                {
                    await net.Point("answer");
                    signal.SetResult();
                    await net.Point("later");
                    answeredBeforeLater = answered || !net.Log.Contains("first");
                });

            Assert.True(answeredBeforeLater, string.Join(", ", net.Log));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SemaphoreSlim_LetsOneInAtATime(bool configureAwaitFalse)
    {
        foreach (var order in Orders())
        {
            Interleaving net = new(order, configureAwaitFalse);
            using SemaphoreSlim gate = new(1);
            var count = 0;
            async Task Add()
            {
                await gate.WaitAsync().ConfigureAwait(!configureAwaitFalse);
                var seen = count;
                await net.Point("send").ConfigureAwait(!configureAwaitFalse);
                count = seen + 1;
                gate.Release();
            }

            net.Run(Add, Add, Add);

            Assert.Equal(3, count);
        }
    }

    [Fact]
    public void HttpClient_ShowsTheLastPage()
    {
        foreach (var order in Orders())
        {
            Interleaving net = new(order, configureAwaitFalse: true);
            using HttpClient http = new(new Server(net)) { BaseAddress = new("http://test") };
            var shown = "";
            async Task Load(string page) => shown = await http.GetStringAsync(page);

            net.Run(() => Load("/a"), () => Load("/b"));
            net.Run(() => Load("/c"));

            Assert.Equal("/c", shown);
        }
    }

    [Fact]
    public void CodeThatNeverEnds_ShowsTheOrderSoFar()
    {
        Interleaving net = new([]);

        var error = Assert.Throws<InvalidOperationException>(() => net.Run(async () =>
        {
            await net.Point("sent");
            await new TaskCompletionSource().Task;
        }));

        Assert.Equal("Something waits for more than Point. Order so far: sent", error.Message);
    }

    [Fact]
    public void Run_TakesAList()
    {
        Interleaving net = new([]);
        List<Func<Task>> work = [() => net.Point("a"), () => net.Point("b")];

        net.Run(work);

        Assert.Equal(["a", "b"], net.Log);
    }

    [Fact]
    public void WorkThatStaysOnOneThread_HasNoLineAboutAnotherOne()
    {
        for (var i = 0; i < 2000; i++)
        {
            Interleaving net = new([]);

            net.Run(() => net.Point("a"), () => net.Point("b"));

            Assert.Equal(["a", "b"], net.Log);
        }
    }

    [Fact]
    public void AnotherThread_IsSaidInTheLog()
    {
        Interleaving net = new([]);

        net.Run(async () =>
        {
            await net.Point("a");
            await Task.Run(static () => { });
        });

        Assert.Equal("(some code went on in another thread: try configureAwaitFalse: true)", net.Log[^1]);
    }

    [Fact]
    public void AnotherThreadWithConfigureAwaitFalse_SaysThatBothKindsCantBeControlled()
    {
        Interleaving net = new([], configureAwaitFalse: true);

        net.Run(async () =>
        {
            await net.Point("a");
            await Task.Run(static () => { });
        });

        Assert.Equal(
            "(some code went on in another thread: try configureAwaitFalse: false. If that says to try true, the code can't be fully controlled)",
            net.Log[^1]);
    }

    [Fact]
    public void CodeThatNeverEndsAfterAnotherThread_SaysTheSettingInTheError()
    {
        Interleaving net = new([]);

        var error = Assert.Throws<InvalidOperationException>(() => net.Run(async () =>
        {
            await net.Point("sent");
            await Task.Run(static () => { }).ConfigureAwait(false);
            await new TaskCompletionSource().Task;
        }));

        Assert.EndsWith("Order so far: sent (some code went on in another thread: try configureAwaitFalse: true)", error.Message);
    }

    private sealed class Server(Interleaving net) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await net.Point("request arrives");
            HttpResponseMessage response = new() { Content = new StringContent(request.RequestUri!.AbsolutePath) };
            await net.Point("response arrives");
            return response;
        }
    }
}