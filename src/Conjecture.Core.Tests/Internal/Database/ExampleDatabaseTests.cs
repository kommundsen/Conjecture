// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Database;

public sealed class ExampleDatabaseTests : IDisposable
{
    private readonly string tempDir = Directory.CreateTempSubdirectory("conjecture").FullName;
    private readonly ExampleDatabase db;

    public ExampleDatabaseTests()
    {
        db = new(Path.Combine(tempDir, ".conjecture", "examples"));
    }

    public void Dispose()
    {
        Directory.Delete(tempDir, recursive: true);
    }

    [Fact]
    public void Load_NothingSaved_ReturnsNullAndCreatesNoFolder()
    {
        Assert.Null(db.Load("Tests/Test"));
        Assert.Empty(Directory.EnumerateFileSystemEntries(tempDir));
    }

    [Fact]
    public void Save_EveryKindOfNode_LoadReturnsThem()
    {
        IRNode[] nodes =
        [
            IRNode.ForInteger(5, 0, ulong.MaxValue),
            IRNode.ForBoolean(true),
            IRNode.ForBytes(3, [1, 2, 255]),
            IRNode.ForBytes(0, []),
            IRNode.ForFloat64(1, 0, 2),
            IRNode.ForFloat32(1, 0, 2),
            IRNode.ForStringLength(1, 0, 20),
            IRNode.ForStringChar(97, 32, 126),
            IRNode.ForCommandStart(),
        ];

        db.Save("Tests/Test", nodes);

        Assert.Equal(nodes.Select(Describe), db.Load("Tests/Test")!.Select(Describe));

        static string Describe(IRNode node)
        {
            return $"{node.Kind} {node.Value} {node.Min} {node.Max} {Convert.ToHexString(node.RawBytes ?? [])}";
        }
    }

    [Fact]
    public void Save_NoNodes_LoadReturnsNoNodes()
    {
        db.Save("Tests/Test", []);

        Assert.Empty(db.Load("Tests/Test")!);
    }

    [Fact]
    public void Save_Twice_KeepsOnlyTheLastInOneFile()
    {
        db.Save("Tests/Test", [IRNode.ForInteger(5, 0, 10)]);
        db.Save("Tests/Test", [IRNode.ForInteger(3, 0, 10)]);

        Assert.Equal(3UL, Assert.Single(db.Load("Tests/Test")!).Value);
        Assert.Single(Directory.GetFiles(tempDir, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Save_WritesALinePerNode()
    {
        db.Save("Tests/Test", [IRNode.ForInteger(5, 0, 10), IRNode.ForBytes(2, [1, 255])]);

        var lines = File.ReadAllLines(Path.Combine(tempDir, ".conjecture", "examples", "Tests", "Test.conjecture.txt"));

        Assert.StartsWith("# ", lines[0]);
        Assert.Equal(["Integer 5 0 10", "Bytes 01FF"], lines[1..]);
    }

    [Fact]
    public void Load_WindowsLineEndings_ReturnsTheNodes()
    {
        db.Save("Tests/Test", [IRNode.ForInteger(5, 0, 10), IRNode.ForBytes(2, [1, 255])]);
        var path = Path.Combine(tempDir, ".conjecture", "examples", "Tests", "Test.conjecture.txt");
        File.WriteAllText(path, File.ReadAllText(path).Replace("\n", "\r\n"));

        Assert.Equal(2, db.Load("Tests/Test")!.Count);
    }

    [Fact]
    public void Delete_RemovesOnlyThatTest()
    {
        db.Save("Tests/Remove", [IRNode.ForBoolean(true)]);
        db.Save("Tests/Keep", [IRNode.ForBoolean(true)]);

        db.Delete("Tests/Remove");

        Assert.Null(db.Load("Tests/Remove"));
        Assert.NotNull(db.Load("Tests/Keep"));
    }

    [Fact]
    public void Delete_NothingSaved_DoesNotThrow()
    {
        db.Delete("Tests/Test");
    }
}