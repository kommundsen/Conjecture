// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;

namespace Conjecture.Internal;

/// <summary>
/// Remembers which example each test runs, in files next to the test assembly. When the process ends during one, the next run of the
/// test finds it there (ADR-0081).
/// </summary>
internal sealed class UnfinishedExamples
{
    // A note about a test that is gone would stay forever.
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(7);

    /// <summary>
    /// The file for people. VSTest doesn't show what an xUnit test process wrote before it crashed, so this is the only place where
    /// they can see the input then.
    /// </summary>
    internal const string ReportName = "crash.txt";

    private readonly string folder;
    private readonly ConcurrentBag<ExampleNote> free = [];
    private readonly ConcurrentBag<ExampleNote> all = [];
    private readonly ConditionalWeakTable<MemberInfo, byte[]> tests = [];
    private readonly Lazy<Dictionary<string, List<(string Path, UnfinishedExample Example)>>> found;
    private volatile bool isBroken;

    internal UnfinishedExamples(string folder)
    {
        this.folder = folder;
        found = new(Find);
    }

    internal static UnfinishedExamples Shared { get; } = CreateShared();

    /// <summary>Gets a note for the examples of a test, or <see langword="null"/> when they can't or needn't be noted.</summary>
    internal ExampleNote? Rent()
    {
        // Stopping the debugger kills the process, and that is no crash.
        if (isBroken || OperatingSystem.IsBrowser() || Debugger.IsAttached)
        {
            return null;
        }

        if (free.TryTake(out var note))
        {
            return note;
        }

        try
        {
            // The notes of the last run have to be found before there are new ones.
            _ = found.Value;
            Directory.CreateDirectory(folder);
            note = new(Path.Combine(folder, $"{Guid.NewGuid():N}.note"));
            all.Add(note);
            return note;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // A test must not fail because its folder is read-only.
            isBroken = true;
            return null;
        }
    }

    internal void Return(ExampleNote note)
    {
        note.End();
        free.Add(note);
    }

    /// <summary>Returns the examples of <paramref name="test"/> that were running when an earlier process ended, and forgets them.</summary>
    internal IReadOnlyList<UnfinishedExample> Take(MemberInfo test)
    {
        if (OperatingSystem.IsBrowser() || found.Value.Count == 0)
        {
            return [];
        }

        List<(string Path, UnfinishedExample Example)>? examples;
        lock (found.Value)
        {
            if (!found.Value.Remove(Convert.ToHexString(IdOf(test)), out examples))
            {
                return [];
            }
        }

        foreach (var (path, _) in examples)
        {
            TryDelete(path);
        }

        return [.. examples.Select(static found => found.Example)];
    }

    internal byte[] IdOf(MemberInfo test)
    {
        return tests.GetValue(test, static test => SHA256.HashData(Encoding.UTF8.GetBytes(
            test is Type type ? type.ToString() : $"{test.ReflectedType} {test.DeclaringType} {test}")));
    }

    /// <summary>Writes the input that is tried again to a file, in case the process ends.</summary>
    internal void WriteReport(string text, bool append)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, ReportName);
            if (append)
            {
                File.AppendAllText(path, Environment.NewLine + text);
            }
            else
            {
                File.WriteAllText(path, text);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The error output has it too.
        }
    }

    internal void DeleteReport()
    {
        TryDelete(Path.Combine(folder, ReportName));
    }

    /// <summary>Closes all notes, when the process ends normally.</summary>
    internal void Stop()
    {
        foreach (var note in all)
        {
            try
            {
                note.Stop();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The next run finds a note without an example, and deletes it.
            }
        }
    }

    private static UnfinishedExamples CreateShared()
    {
        UnfinishedExamples shared = new(Path.Combine(AppContext.BaseDirectory, ".conjecture", "running"));
        AppDomain.CurrentDomain.ProcessExit += (_, _) => shared.Stop();
        return shared;
    }

    private Dictionary<string, List<(string Path, UnfinishedExample Example)>> Find()
    {
        Dictionary<string, List<(string Path, UnfinishedExample Example)>> examples = [];
        try
        {
            if (!Directory.Exists(folder))
            {
                return examples;
            }

            foreach (var path in Directory.EnumerateFiles(folder, "*.note"))
            {
                Add(path);
            }

            if (examples.Count == 0)
            {
                // It is about a crash that is over.
                DeleteReport();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Then there is nothing to try again.
        }

        return examples;

        void Add(string path)
        {
            try
            {
                if (ExampleNote.Read(path, out var test) is not { } example || DateTime.UtcNow - File.GetLastWriteTimeUtc(path) > MaxAge)
                {
                    TryDelete(path);
                    return;
                }

                var id = Convert.ToHexString(test);
                if (!examples.TryGetValue(id, out var ofTest))
                {
                    examples.Add(id, ofTest = []);
                }

                ofTest.Add((path, example));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Another process that is alive has it.
            }
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It is tried again next time.
        }
    }
}