// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;

namespace Conjecture.Internal;

/// <summary>
/// A file that has the input of the example that runs now. It is mapped into memory, so writing takes no system call, and the system
/// keeps what was written when the process ends without a warning, such as after a stack overflow (ADR-0080).
/// </summary>
internal sealed class ExampleNote : IDisposable
{
    internal const int TestLength = 32;

    private const int TestStart = 128;
    private const int TextStart = 256;
    private const int NodesStart = 64 * 1024;
    private const int MaxTextLength = NodesStart - TextStart;

    // 2 million values. A larger example isn't noted.
    private const int MaxNodeBytes = 64 * 1024 * 1024;
    private const int NodeSize = 32;

    /// <summary>The nodes are written as they are in memory, which another version of Conjecture may read differently.</summary>
    private static readonly Guid Version = typeof(ExampleNote).Module.ModuleVersionId;

    private readonly Lock fileLock = new();
    private readonly FileStream file;
    private MemoryMappedFile map;
    private MemoryMappedViewAccessor view;
    private int nodeCapacity = 4096;
    private int textLength;
    private bool isClosed;

    internal ExampleNote(string path)
    {
        // While this process has the file open, no other one can take it for the note of an ended process.
        file = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        (map, view) = Map();
    }

    /// <summary>Where the fields are. The rest of the file has the test, the texts of the commands and the nodes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Header
    {
        internal Guid Version;
        internal NoteState State;
        internal int NodeCount;
        internal int TextLength;
        internal int HasSeed;
        internal ulong Seed;
        internal long StartedAt;
        internal long StoppedAt;
    }

    internal void Start(ReadOnlySpan<byte> test, ulong? seed)
    {
        lock (fileLock)
        {
            if (isClosed)
            {
                return;
            }

            textLength = 0;
            view.SafeMemoryMappedViewHandle.WriteSpan((ulong)(view.PointerOffset + TestStart), test);
            WriteHeader(new()
            {
                Version = Version,
                State = NoteState.MakingValues,
                HasSeed = seed is null ? 0 : 1,
                Seed = seed ?? 0,
                StartedAt = Environment.TickCount64,
            });
        }
    }

    /// <summary>Notes the nodes from <paramref name="first"/> on. The ones before it were noted already.</summary>
    internal void Write(ReadOnlySpan<IRNode> nodes, int first)
    {
        lock (fileLock)
        {
            if (isClosed || nodes.Length > MaxNodeBytes / NodeSize)
            {
                return;
            }

            if (nodes.Length > nodeCapacity)
            {
                var header = ReadHeader(view);
                nodeCapacity = Math.Max(nodes.Length, nodeCapacity * 2);
                Unmap();
                (map, view) = Map();
                WriteHeader(header);
            }

            view.SafeMemoryMappedViewHandle.WriteSpan((ulong)(view.PointerOffset + NodesStart + ((long)first * NodeSize)), nodes[first..]);
            Update(static (ref header, count) =>
            {
                header.NodeCount = count;
                header.State = NoteState.Running;
            }, nodes.Length);
        }
    }

    /// <summary>Notes the command that runs next, because the values of a state machine can't be shown without running it.</summary>
    internal void AddCommand(string command)
    {
        lock (fileLock)
        {
            var text = Encoding.UTF8.GetBytes(textLength == 0 ? command : "\n" + command);
            if (isClosed || textLength + text.Length > MaxTextLength)
            {
                return;
            }

            view.SafeMemoryMappedViewHandle.WriteSpan<byte>((ulong)(view.PointerOffset + TextStart + textLength), text);
            textLength += text.Length;
            Update(static (ref header, length) => header.TextLength = length, textLength);
        }
    }

    /// <summary>Forgets the commands, when they have all run and the test goes on with something else.</summary>
    internal void ClearCommands()
    {
        lock (fileLock)
        {
            if (!isClosed && textLength > 0)
            {
                textLength = 0;
                Update(static (ref header, length) => header.TextLength = length, 0);
            }
        }
    }

    /// <summary>Says that the example has ended, so there is nothing to look at if the process ends now.</summary>
    internal void End()
    {
        lock (fileLock)
        {
            if (!isClosed)
            {
                Update(static (ref header, _) => header.State = NoteState.Ended, 0);
            }
        }
    }

    /// <summary>
    /// Closes the file when the process ends normally. It stays if an example still runs, with the time, because the reason can be that
    /// the example never ends.
    /// </summary>
    internal void Stop()
    {
        lock (fileLock)
        {
            if (isClosed)
            {
                return;
            }

            var isRunning = ReadHeader(view).State != NoteState.Ended;
            Update(static (ref header, _) => header.StoppedAt = Environment.TickCount64, 0);
            Dispose();
            if (!isRunning)
            {
                File.Delete(file.Name);
            }
        }
    }

    /// <summary>Closes the file and leaves it as it is, as when the process ends without a warning.</summary>
    public void Dispose()
    {
        lock (fileLock)
        {
            if (!isClosed)
            {
                isClosed = true;
                Unmap();
                file.Dispose();
            }
        }
    }

    /// <summary>Reads the note of a process that ended. Returns <see langword="null"/> if it has no example or can't be read.</summary>
    /// <param name="path">The file.</param>
    /// <param name="test">Which test it is about.</param>
    internal static UnfinishedExample? Read(string path, out byte[] test)
    {
        // Fails while the process that writes it is alive.
        using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.None);
        test = [];
        var start = new byte[NodesStart];
        if (file.ReadAtLeast(start, NodesStart, throwOnEndOfStream: false) < NodesStart)
        {
            return null;
        }

        var header = MemoryMarshal.Read<Header>(start);
        if (header.Version != Version
            || header.State is not (NoteState.MakingValues or NoteState.Running)
            || header.TextLength is < 0 or > MaxTextLength
            || header.NodeCount < 0
            || header.NodeCount > (file.Length - NodesStart) / NodeSize)
        {
            return null;
        }

        var nodes = new IRNode[header.NodeCount];
        file.ReadExactly(MemoryMarshal.AsBytes(nodes.AsSpan()));
        test = start[TestStart..(TestStart + TestLength)];
        return new(
            nodes,
            header.State == NoteState.Running,
            header.HasSeed == 0 ? null : header.Seed,
            header.TextLength == 0 ? [] : Encoding.UTF8.GetString(start, TextStart, header.TextLength).Split('\n'),
            header.StoppedAt == 0 ? null : TimeSpan.FromMilliseconds(header.StoppedAt - header.StartedAt));
    }

    private delegate void Change(ref Header header, int value);

    private void Update(Change change, int value)
    {
        var header = ReadHeader(view);
        change(ref header, value);
        WriteHeader(header);
    }

    private static Header ReadHeader(MemoryMappedViewAccessor view)
    {
        return view.SafeMemoryMappedViewHandle.Read<Header>((ulong)view.PointerOffset);
    }

    private void WriteHeader(Header header)
    {
        view.SafeMemoryMappedViewHandle.Write((ulong)view.PointerOffset, header);
    }

    private (MemoryMappedFile, MemoryMappedViewAccessor) Map()
    {
        var size = NodesStart + ((long)nodeCapacity * NodeSize);
        var newMap = MemoryMappedFile.CreateFromFile(file, null, size, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, leaveOpen: true);
        return (newMap, newMap.CreateViewAccessor(0, size));
    }

    private void Unmap()
    {
        view.Dispose();
        map.Dispose();
    }
}