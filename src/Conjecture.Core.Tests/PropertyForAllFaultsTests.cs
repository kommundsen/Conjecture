// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class PropertyForAllFaultsTests
{
    internal interface IStore
    {
        int Count { get; }

        Task Add(int item, CancellationToken cancellationToken = default);

        Task Remove(int item, CancellationToken cancellationToken = default);
    }

    internal interface IServer
    {
        IConnection Current { get; }

        IConnection Open();

        Task<IConnection> OpenAsync();

        ValueTask<int> Ping();

        ValueTask Reset();

        Stream Download();

        IEnumerable<int> List();

        IAsyncEnumerable<int> Read();

        bool TryFind(int id, out string name);
    }

    internal interface IConnection : IDisposable
    {
        ITransaction Begin();

        void Execute(ITransaction transaction);
    }

    internal interface ITransaction : IDisposable
    {
        void Commit();
    }

    [Fact]
    public async Task ForAllFaults_EveryRunPasses_FailsEachCallOnceInEachWay()
    {
        List<string> runs = [];

        await Property.ForAllFaults(async faults =>
        {
            Store store = new();
            var wrapped = faults.Wrap<IStore>(store);
            var finished = await faults.Run(async () =>
            {
                await wrapped.Add(1, faults.CancellationToken);
                await wrapped.Add(2, faults.CancellationToken);
            });
            runs.Add($"{store.Count} {finished} {faults.Injected}");
        });

        Assert.Equal(
            [
                "2 True False",
                "0 False True", "1 False True", "2 True False",
                "0 False True", "1 False True", "2 True False",
                "1 False True", "2 True True", "2 True False",
            ],
            runs);
    }

    public static TheoryData<string, Func<Faults, Task>> ForgottenAwaits => new()
    {
        {
            "assigned later",
            static faults =>
            {
                Task<bool> run;
                run = faults.Run(Fail);
                return Task.CompletedTask;
            }
        },
        {
            "list",
            static faults =>
            {
                List<Task> runs = [faults.Run(Fail)];
                return Task.CompletedTask;
            }
        },
        {
            "only the status",
            static faults =>
            {
                var run = faults.Run(Fail);
                Assert.True(run.IsCompleted);
                return Task.CompletedTask;
            }
        },
        {
            "discarded WhenAll",
            static faults =>
            {
                _ = Task.WhenAll(faults.Run(Fail), Task.CompletedTask);
                return Task.CompletedTask;
            }
        },
        {
            "ValueTask",
            static faults =>
            {
                _ = Task.WhenAll(faults.Run(static () => ValueTask.FromException(new FormatException("lost"))));
                return Task.CompletedTask;
            }
        },
    };

    private static Task Fail()
    {
        throw new FormatException("lost");
    }

    [Theory]
    [MemberData(nameof(ForgottenAwaits))]
    public async Task ForAllFaults_FailureOfRunIsLost_Throws(string name, Func<Faults, Task> test)
    {
        _ = name;

        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllFaults(test));

        Assert.StartsWith("faults.Run threw FormatException, but the test passed. If the exception is expected, catch it inside of faults.Run. If not, await faults.Run", ex.Message);
        Assert.EndsWith("System.FormatException: lost", ex.Message);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllFaults_AwaitedRunFails_ThrowsItsException()
    {
        await Assert.ThrowsAsync<FormatException>(() => Property.ForAllFaults(static faults => faults.Run(Fail)));
    }

    [Fact]
    public async Task ForAllFaults_ExpectedExceptionIsCaughtInsideOfRun_Passes()
    {
        await Property.ForAllFaults(static async faults =>
        {
            var store = faults.Wrap<IStore>(new Store());
            await faults.Run(async () =>
            {
                await store.Add(1);
                await Assert.ThrowsAsync<FormatException>(Fail);
            });
        });
    }

    [Fact]
    public async Task ForAllFaults_HalfIsSaved_ShowsTheCallThatFailed()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(async faults =>
        {
            Store store = new();
            var wrapped = faults.Wrap<IStore>(store);
            var saved = await faults.Run(async () =>
            {
                await wrapped.Add(1);
                await wrapped.Add(2);
            });
            Assert.Equal(saved ? 2 : 0, store.Count);
        }));

        Assert.Equal(
            """
            Fails when IStore.Add throws:
            Calls:
              1. IStore.Add
              2. IStore.Add  <-- throws
            """,
            ex.Message,
            ignoreLineEndingDifferences: true);
        Assert.IsType<Xunit.Sdk.EqualException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllFaults_UndoWithTheCancelledToken_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Undo(static token => token));
        await Undo(static _ => CancellationToken.None);

        Assert.StartsWith("Fails when cancelled right before IStore.Add:", ex.Message);

        static Task Undo(Func<CancellationToken, CancellationToken> tokenForUndo)
        {
            return Property.ForAllFaults(async faults =>
            {
                Store store = new();
                var wrapped = faults.Wrap<IStore>(store);
                var token = faults.CancellationToken;
                var saved = await faults.Run(async () =>
                {
                    await wrapped.Add(1, token);
                    try
                    {
                        await wrapped.Add(2, token);
                    }
                    catch
                    {
                        await wrapped.Remove(1, tokenForUndo(token));
                        throw;
                    }
                });
                Assert.Equal(saved ? 2 : 0, store.Count);
            });
        }
    }

    [Fact]
    public async Task ForAllFaults_ReleasesASemaphoreItNeverGot_IsFoundByCancellingAfterACall()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(async faults =>
        {
            var store = faults.Wrap<IStore>(new Store());
            using SemaphoreSlim gate = new(1);
            await faults.Run(async () =>
            {
                await store.Add(1, faults.CancellationToken);
                try
                {
                    await gate.WaitAsync(faults.CancellationToken);
                }
                finally
                {
                    gate.Release();
                }
            });
            Assert.Equal(1, gate.CurrentCount);
        }));

        Assert.Contains("1. IStore.Add  <-- cancelled after it", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_TokenIsNotUsed_CancelsNothing()
    {
        var runs = 0;

        await Property.ForAllFaults(faults =>
        {
            runs++;
            faults.Run(() => faults.Point("a"));
        });

        Assert.Equal(3, runs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForAllFaults_ConnectionIsNotDisposedAfterAFault_Fails(bool isAsync)
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(async faults =>
        {
            var server = faults.Wrap<IServer>(new Server());
            await faults.Run(async () =>
            {
                var connection = isAsync ? await server.OpenAsync() : server.Open();
                using var transaction = connection.Begin();
                connection.Dispose();
            });
        }));

        Assert.StartsWith("Fails when IConnection.Begin throws:", ex.Message);
        Assert.Contains($"The IConnection from IServer.{(isAsync ? "OpenAsync" : "Open")} was never disposed. Without the fault, it is.", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public async Task ForAllFaults_NothingIsDisposedWithoutAFaultEither_Passes()
    {
        await Property.ForAllFaults(static faults =>
        {
            var server = faults.Wrap<IServer>(new Server());
            faults.Run(() =>
            {
                server.Open().Begin();
                server.Download().ReadByte();
            });
        });
    }

    [Fact]
    public async Task ForAllFaults_ConnectionFromAProperty_NeedsNoDispose()
    {
        await Property.ForAllFaults(static faults =>
        {
            var server = faults.Wrap<IServer>(new Server());
            faults.Run(() =>
            {
                try
                {
                    server.Open().Dispose();
                }
                catch (IOException)
                {
                    _ = server.Current;
                    throw;
                }
            });
        });
    }

    [Fact]
    public async Task ForAllFaults_StreamIsNotDisposedAfterAFault_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(static faults =>
        {
            var server = faults.Wrap<IServer>(new Server());
            faults.Run(() =>
            {
                var stream = server.Download();
                stream.ReadByte();
                stream.Dispose();
            });
        }));

        Assert.StartsWith("Fails when Stream.Read throws:", ex.Message);
        Assert.Contains("The Stream from IServer.Download was never disposed.", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_CleanUpThrowsNullReferenceException_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(static faults =>
        {
            var server = faults.Wrap<IServer>(new Server());
            faults.Run(() =>
            {
                IConnection? connection = null;
                try
                {
                    connection = server.Open();
                }
                finally
                {
                    connection!.Dispose();
                }
            });
        }));

        Assert.IsType<NullReferenceException>(ex.InnerException);
    }

    [Fact]
    public async Task ForAllFaults_CodeThrowsItsOwnException_Passes()
    {
        await Property.ForAllFaults(static faults => faults.Run(() =>
        {
            try
            {
                faults.Point("a");
            }
            catch (IOException)
            {
                throw new InvalidOperationException();
            }
        }));
    }

    [Fact]
    public async Task ForAllFaults_FailsWithoutAFault_ThrowsTheFailureItself()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Property.ForAllFaults(static faults => faults.Run(static () => throw new InvalidOperationException())));
    }

    [Fact]
    public async Task ForAllFaults_Assume_RejectsTheExample()
    {
        var ran = 0;

        await Property.ForAll(Strategy.Integers<int>(0, 9), value => Property.ForAllFaults(faults =>
        {
            faults.Run(() => faults.Point("a"));
            Property.Assume(!faults.Injected || value > 4);
            ran++;
        }));

        Assert.NotEqual(0, ran);
    }

    [Fact]
    public async Task ForAllFaults_OtherException_IsThrown()
    {
        await Property.ForAllFaults(
            static faults => faults.Run(() =>
            {
                try
                {
                    faults.Point("a");
                }
                catch (TimeoutException)
                {
                }
            }),
            new() { Exception = static () => new TimeoutException() });
    }

    [Theory]
    [InlineData(FaultKinds.Default, "1 0")]
    [InlineData(FaultKinds.Exceptions, "1 0")]
    [InlineData(FaultKinds.LostAnswers, "1 1")]
    [InlineData(FaultKinds.Exceptions | FaultKinds.LostAnswers, "1 0 1 1")]
    public async Task ForAllFaults_LostAnswers_OnlyWhenAskedFor(FaultKinds kinds, string counts)
    {
        List<int> found = [];

        await Property.ForAllFaults(
            async faults =>
            {
                Store store = new();
                await faults.Run(() => faults.Wrap<IStore>(store).Add(1));
                found.Add(store.Count);
            },
            new() { Kinds = kinds });

        // The last run of each kind has no fault.
        List<int> expected = [1];
        foreach (var afterFault in counts.Split(' ').Skip(1).Where((_, i) => i % 2 == 0))
        {
            expected.AddRange([int.Parse(afterFault, System.Globalization.CultureInfo.InvariantCulture), 1]);
        }

        Assert.Equal(expected, found);
    }

    [Fact]
    public async Task ForAllFaults_DefaultAndLostAnswers_TriesAllKinds()
    {
        var runs = 0;

        await Property.ForAllFaults(
            async faults =>
            {
                runs++;
                await faults.Run(() => faults.Wrap<IStore>(new Store()).Add(1, faults.CancellationToken));
            },
            new() { Kinds = FaultKinds.Default | FaultKinds.LostAnswers });

        // One without a fault, and then two for each kind, because the last run of a kind has no fault.
        Assert.Equal(9, runs);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task ForAllFaults_UnknownKind_Throws(int kinds)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Property.ForAllFaults(static _ => { }, new() { Kinds = (FaultKinds)kinds }));
    }

    [Fact]
    public async Task ForAllFaults_CallsOutsideOfRun_NeverFail()
    {
        await Property.ForAllFaults(static async faults =>
        {
            Store store = new();
            var wrapped = faults.Wrap<IStore>(store);
            await wrapped.Add(1);
            using SemaphoreSlim gate = new(1);

            await faults.Run(Save);
            Assert.True(gate.Wait(0, TestContext.Current.CancellationToken));
            gate.Release();
            await Save();

            Assert.InRange(store.Count, 2, 3);

            async Task Save()
            {
                await gate.WaitAsync(TestContext.Current.CancellationToken);
                try
                {
                    await wrapped.Add(2);
                }
                finally
                {
                    gate.Release();
                }
            }
        });
    }

    [Fact]
    public async Task ForAllFaults_SeveralRuns_FailsTheCallsOfEach()
    {
        List<string> results = [];

        await Property.ForAllFaults(faults =>
        {
            var first = faults.Run(() => faults.Point("a"));
            var second = faults.Run(() => faults.Point("b"));
            results.Add($"{first} {second}");
        });

        Assert.Equal(["True True", "False True", "True False", "True True"], results);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ForAllFaults_NoCallCanFail_FailsInsteadOfPassing(bool callsOutsideOfRun)
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllFaults(faults =>
        {
            if (callsOutsideOfRun)
            {
                faults.Point("a");
            }

            faults.Run(static () => { });
        }));

        Assert.StartsWith("No call could fail in Property.ForAllFaults, so nothing was tested.", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_OnlyCancellationWithoutTheToken_FailsInsteadOfPassing()
    {
        await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllFaults(
            static faults => faults.Run(() => faults.Point("a")), new() { Kinds = FaultKinds.Cancellation }));
    }

    [Fact]
    public async Task ForAllFaults_NoCallCanFailInAnyExample_Fails()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            Strategy.Integers<int>(), static _ => Property.ForAllFaults(static faults => faults.Run(static () => { }))));

        Assert.StartsWith("No call could fail", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_NoCallInSomeExamples_Passes()
    {
        await Property.ForAll(
            Strategy.Lists(Strategy.Integers<int>()),
            static items => Property.ForAllFaults(faults => faults.Run(() => items.ForEach(_ => faults.Point("a")))));
    }

    [Fact]
    public async Task ForAllFaults_RunIsNotAwaited_FailsInsteadOfPassing()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAllFaults(static faults =>
        {
            _ = faults.Run(async () =>
            {
                faults.Point("a");
                await Task.Delay(100, TestContext.Current.CancellationToken);
                throw new InvalidOperationException();
            });
        }));

        Assert.StartsWith("The test ended before faults.Run did", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_Cancelled_Stops()
    {
        using CancellationTokenSource source = new();
        var runs = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Property.ForAllFaults(
            faults =>
            {
                runs++;
                source.Cancel();
                faults.Run(() => faults.Point("a"));
            },
            cancellationToken: source.Token));

        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task ForAllFaults_ManyCalls_SkipsSomeOfTheLaterOnes()
    {
        var runs = 0;

        await Property.ForAllFaults(faults =>
        {
            runs++;
            faults.Run(() =>
            {
                for (var i = 0; i < 10_000; i++)
                {
                    faults.Point("a");
                }
            });
        });

        Assert.InRange(runs, 300, 700);
    }

    [Fact]
    public async Task ForAllFaults_LongList_ShowsTheCallsAroundTheFault()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(static faults => Assert.True(faults.Run(() =>
        {
            for (var i = 1; i <= 40; i++)
            {
                try
                {
                    faults.Point($"call {i}");
                }
                catch (IOException) when (i != 20)
                {
                }
            }
        }))));

        Assert.Contains("  ...\n  9. call 9\n", ex.Message.ReplaceLineEndings("\n"));
        Assert.EndsWith("20. call 20  <-- throws", ex.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FaultRunner_LockIsNeverReleased_FailsInsteadOfHanging(bool blocks)
    {
        FaultRunner runner = new(
            async faults =>
            {
                using SemaphoreSlim gate = new(1);
                for (var i = 0; i < 2; i++)
                {
                    await faults.Run(async () =>
                    {
                        if (blocks)
                        {
                            gate.Wait(TestContext.Current.CancellationToken);
                        }
                        else
                        {
                            await gate.WaitAsync(TestContext.Current.CancellationToken);
                        }

                        faults.Point("work");
                        gate.Release();
                    });
                }
            },
            static () => new IOException(),
            FaultKinds.Default,
            TestContext.Current.CancellationToken)
        {
            ShortestLimit = TimeSpan.FromMilliseconds(200),
        };

        var ex = await Assert.ThrowsAsync<PropertyFailedException>(runner.Run);

        Assert.Contains("The test didn't finish within", ex.Message);
        Assert.Contains("1. work  <-- throws", ex.Message);
    }

    [Fact]
    public async Task ForAllFaults_InsideForAll_ShrinksTheValue()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Lists(Strategy.Integers<int>()),
            static items => Property.ForAllFaults(async faults =>
            {
                Store store = new();
                var wrapped = faults.Wrap<IStore>(store);
                var saved = await faults.Run(async () =>
                {
                    foreach (var item in items)
                    {
                        await wrapped.Add(item);
                    }
                });
                Assert.Equal(saved ? items.Count : 0, store.Count);
            }),
            new() { Seed = 1 }));

        Assert.Contains("value = [0, 0]", ex.Message);
        Assert.StartsWith("Fails when IStore.Add throws:", ex.InnerException!.Message);
    }

    [Fact]
    public async Task ForAllFaults_ValueTask_ReportsTheFailure()
    {
        await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAllFaults(static faults => Test(faults)));

        static async ValueTask Test(Faults faults)
        {
            await Task.Yield();
            Assert.True(await faults.Run(() => Work(faults)));
        }

        static async ValueTask Work(Faults faults)
        {
            await Task.Yield();
            faults.Point("a");
        }
    }

    [Fact]
    public async Task Wrap_AllKindsOfMembers_PassTheCallsOn()
    {
        Server server = new();
        var faults = NoFault();
        var wrapped = faults.Wrap<IServer>(server);

        Assert.Equal(7, await wrapped.Ping());
        await wrapped.Reset();
        Assert.True(wrapped.TryFind(3, out var name));
        Assert.Equal("item 3", name);
        Assert.Same(Server.Items, wrapped.List());
        Assert.Equal(1, wrapped.Download().ReadByte());

        List<int> read = [];
        await foreach (var item in wrapped.Read())
        {
            read.Add(item);
        }

        Assert.Equal([1, 2], read);
        Assert.Equal(
            ["IServer.Ping", "IServer.Reset", "IServer.TryFind", "IServer.List", "IServer.Download", "Stream.Read", "IServer.Read"],
            faults.CopyCalls().Take(7));
        Assert.Contains("IAsyncEnumerator<int>.MoveNextAsync", faults.CopyCalls());
    }

    [Fact]
    public void Wrap_ArgumentIsAWrapper_TheObjectGetsTheRealOne()
    {
        var faults = NoFault();
        using var connection = faults.Wrap<IServer>(new Server()).Open();
        using var transaction = connection.Begin();

        // Casts the transaction to its own class.
        connection.Execute(transaction);
    }

    [Fact]
    public void Wrap_SameObjectTwice_GivesTheSameWrapper()
    {
        var faults = NoFault();
        Store store = new();

        Assert.Same(faults.Wrap<IStore>(store), faults.Wrap<IStore>(store));
    }

    [Fact]
    public void Wrap_Sequence_CountsEachStep()
    {
        var faults = NoFault();

        Assert.Equal([1, 2], faults.Wrap<IEnumerable<int>>([1, 2]).Select(static x => x));
        Assert.Equal(3, faults.CopyCalls().Count(static call => call == "IEnumerator.MoveNext"));
        Assert.Empty(faults.FindUndisposed());
    }

    [Fact]
    public async Task Wrap_MethodThrows_KeepsTheException()
    {
        var wrapped = NoFault().Wrap<IStore>(new Store());
        using CancellationTokenSource source = new();
        source.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => wrapped.Add(1, source.Token));
    }

    [Fact]
    public void Wrap_Class_ExplainsWhatToDo()
    {
        var ex = Assert.Throws<ArgumentException>(static () => NoFault().Wrap(new Store()));

        Assert.Contains("Store is not an interface", ex.Message);
    }

    [Fact]
    public void Wrap_InterfaceThatCantBeImplemented_NamesTheMember()
    {
        AssertRefused<ITakesSpan>("ITakesSpan can't be wrapped, because its method Write uses ReadOnlySpan<byte>, which is a ref struct. "
            + "Write a class that implements ITakesSpan, and call faults.Point in its methods.");
        AssertRefused<IInheritsSpan>("because its method Write uses ReadOnlySpan<byte>");
        AssertRefused<IReturnsSpan>("because its method Read uses Span<byte>");
        AssertRefused<ITakesSpanByReference>("because its method Skip uses Span<byte>");
        AssertRefused<IHasSpanProperty>("because its property Data uses ReadOnlySpan<char>");
        AssertRefused<IReturnsReference>("because its method Find returns a reference");
        AssertRefused<IReturnsReadOnlyReference>("because its method Find returns a reference");
        AssertRefused<IAllowsRefStruct>("because its method Add allows a ref struct");
        AssertRefused<IHasInit>("because its property Name has init");

        static void AssertRefused<T>(string message)
            where T : class
        {
            var ex = Assert.Throws<ArgumentException>(static () => NoFault().Wrap((T)(object)new Awkward()));
            Assert.Contains(message, ex.Message);
        }
    }

    [Fact]
    public void Wrap_ReferenceParametersAndEvents_PassTheCallsOn()
    {
        var wrapped = NoFault().Wrap<IUnusual>(new Unusual());
        var number = 1;
        var changes = 0;

        wrapped.Changed += () => changes++;
        wrapped.Add(ref number, 2, out var before);

        Assert.Equal((3, 1, 1), (number, before, changes));
        Assert.Equal("a", wrapped.Echo("a"));
    }

    [Fact]
    public void Wrap_AnswerThatCantBeWrapped_IsPassedOn()
    {
        var faults = NoFault();
        var file = faults.Wrap<IFiles>(new Files()).Open();

        file.Write([1, 2]);

        Assert.IsType<Awkward>(file);
        Assert.Equal(["IFiles.Open"], faults.CopyCalls());
    }

    [Fact]
    public async Task Wrap_Stream_EveryMethodCanFail()
    {
        List<string> failed = [];

        await Property.ForAllFaults(async faults =>
        {
            using var stream = faults.Wrap<Stream>(new MemoryStream());
            var buffer = new byte[1];
            await Try(() => stream.WriteAsync(buffer, 0, 1));
            await Try(async () => await stream.WriteAsync(buffer.AsMemory()));
            await Try(() => { stream.Write(buffer, 0, 1); return Task.CompletedTask; });
            await Try(() => stream.FlushAsync());
            await Try(() => { stream.Flush(); return Task.CompletedTask; });
            await Try(() => stream.ReadAsync(buffer, 0, 1));
            await Try(() => { _ = stream.Read(buffer, 0, 1); return Task.CompletedTask; });
            await Try(() => { stream.SetLength(0); return Task.CompletedTask; });

            async Task Try(Func<Task> call)
            {
                if (!await faults.Run(call))
                {
                    failed.Add(faults.CopyCalls()[^1].Split(' ')[0]);
                }
            }
        });

        Assert.Equal(
            ["Stream.WriteAsync", "Stream.WriteAsync", "Stream.Write", "Stream.FlushAsync", "Stream.Flush", "Stream.ReadAsync", "Stream.Read", "Stream.SetLength"],
            failed);
    }

    internal interface ITakesSpan
    {
        void Write(ReadOnlySpan<byte> data);
    }

    internal interface IInheritsSpan : ITakesSpan;

    internal interface IReturnsSpan
    {
        Span<byte> Read();
    }

    internal interface ITakesSpanByReference
    {
        void Skip(ref Span<byte> data);
    }

    internal interface IHasSpanProperty
    {
        ReadOnlySpan<char> Data { get; }
    }

    internal interface IReturnsReference
    {
        ref int Find();
    }

    internal interface IReturnsReadOnlyReference
    {
        ref readonly long Find();
    }

    internal interface IAllowsRefStruct
    {
        void Add<T>(T item)
            where T : allows ref struct;
    }

    internal interface IHasInit
    {
        string Name { get; init; }
    }

    internal interface IUnusual
    {
        event Action Changed;

        void Add(ref int number, in int other, out int before);

        T Echo<T>(T value);
    }

    internal interface IFiles
    {
        ITakesSpan Open();
    }

    private static Faults NoFault()
    {
        Faults faults = new(new(0, FaultKind.Throws, static () => new IOException()));
        faults.Start();
        return faults;
    }

    private sealed class Awkward : IInheritsSpan, IReturnsSpan, ITakesSpanByReference, IHasSpanProperty, IReturnsReference, IReturnsReadOnlyReference, IAllowsRefStruct, IHasInit
    {
        private readonly long found = 1;
        private int number;

        public ReadOnlySpan<char> Data => "a";

        public string Name { get; init; } = "";

        public void Write(ReadOnlySpan<byte> data)
        {
        }

        public Span<byte> Read()
        {
            return default;
        }

        public void Skip(ref Span<byte> data)
        {
        }

        public ref int Find()
        {
            return ref number;
        }

        ref readonly long IReturnsReadOnlyReference.Find()
        {
            return ref found;
        }

        public void Add<T>(T item)
            where T : allows ref struct
        {
        }
    }

    private sealed class Unusual : IUnusual
    {
        public event Action? Changed;

        public void Add(ref int number, in int other, out int before)
        {
            before = number;
            number += other;
            Changed?.Invoke();
        }

        public T Echo<T>(T value)
        {
            return value;
        }
    }

    private sealed class Files : IFiles
    {
        public ITakesSpan Open()
        {
            return new Awkward();
        }
    }

    private sealed class Store : IStore
    {
        private readonly List<int> items = [];

        public int Count => items.Count;

        public async Task Add(int item, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            items.Add(item);
        }

        public async Task Remove(int item, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            items.Remove(item);
        }
    }

    private sealed class Server : IServer
    {
        internal static readonly List<int> Items = [1, 2];

        public IConnection Current { get; } = new Connection();

        public IConnection Open()
        {
            return new Connection();
        }

        public Task<IConnection> OpenAsync()
        {
            return Task.FromResult(Open());
        }

        public ValueTask<int> Ping()
        {
            return new(7);
        }

        public ValueTask Reset()
        {
            return default;
        }

        public Stream Download()
        {
            return new MemoryStream([1]);
        }

        public IEnumerable<int> List()
        {
            return Items;
        }

        public async IAsyncEnumerable<int> Read()
        {
            foreach (var item in Items)
            {
                await Task.Yield();
                yield return item;
            }
        }

        public bool TryFind(int id, out string name)
        {
            name = $"item {id}";
            return true;
        }

        private sealed class Connection : IConnection
        {
            public ITransaction Begin()
            {
                return new Transaction();
            }

            public void Execute(ITransaction transaction)
            {
                ((Transaction)transaction).Commit();
            }

            public void Dispose()
            {
            }
        }

        private sealed class Transaction : ITransaction
        {
            public void Commit()
            {
            }

            public void Dispose()
            {
            }
        }
    }
}