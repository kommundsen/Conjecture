// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class ExampleLocatorTests
{
    private static readonly string ThisFile = GetThisFile();
    private static readonly string ThisFolder = Path.GetDirectoryName(ThisFile)!;

    private static string GetThisFile([CallerFilePath] string path = "")
    {
        return Path.GetFullPath(ExampleLocator.FindSourceFile(path, typeof(ExampleLocatorTests).Assembly.Location)!);
    }

    private static (string Folder, string TestId) Locate(Type type, string method, Type[]? parameters = null, string? sourceFile = null, string? databasePath = null)
    {
        var testMethod = parameters is null ? type.GetMethod(method)! : type.GetMethod(method, parameters)!;
        return ExampleLocator.Locate(testMethod, sourceFile ?? ThisFile, databasePath);
    }

    [Fact]
    public void Locate_ClassNamedLikeItsFile_IsNextToTheFile()
    {
        var location = Locate(typeof(ExampleLocatorTests), nameof(Locate_ClassNamedLikeItsFile_IsNextToTheFile));

        Assert.Equal((ThisFolder, "ExampleLocatorTests.Locate_ClassNamedLikeItsFile_IsNextToTheFile"), location);
    }

    [Fact]
    public void Locate_InheritedMethod_NamesTheClassThatRuns()
    {
        var (folder, testId) = Locate(typeof(Derived), nameof(Base.Inherited));
        var other = Locate(typeof(Base), nameof(Base.Inherited)).TestId;

        Assert.Equal(ThisFolder, folder);
        Assert.Matches(@"^ExampleLocatorTests\.ExampleLocatorTests_Derived\.Inherited-[0-9a-f]{8}$", testId);
        Assert.NotEqual(other, testId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("db")]
    public void Locate_Overloads_GetOtherNames(string? databasePath)
    {
        Type[] types = [typeof(int), typeof(List<int>), typeof(List<string>)];

        var ids = types.Select(type => Locate(typeof(Base), nameof(Base.Overloaded), [type], databasePath: databasePath).TestId);

        Assert.Equal(types.Length, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("db")]
    public void Locate_LongGenericName_IsAShortFileName(string? databasePath)
    {
        var testId = Locate(
            typeof(Generic<Dictionary<string, List<Generic<int>>>>),
            nameof(Generic<>.AMethodWithSuchALongNameThatItsFileWouldNotFitInAPathOnEveryOperatingSystem),
            databasePath: databasePath).TestId;

        Assert.True(testId.Length <= 170, testId);
        Assert.Matches("^([A-Za-z0-9_.]+/)?[A-Za-z0-9_.]+-[0-9a-f]{8}$", testId);
    }

    [Theory]
    [InlineData("db", "db")]
    [InlineData(null, ".conjecture/examples/")]
    public void Locate_ExamplesPathOrNoSourceFile_IsAFolderPerClassInTheProjectFolder(string? databasePath, string expected)
    {
        var (folder, testId) = Locate(
            typeof(ExampleLocatorTests),
            nameof(Locate_ClassNamedLikeItsFile_IsNextToTheFile),
            sourceFile: "/elsewhere/ExampleLocatorTests.cs",
            databasePath: databasePath);

        Assert.Equal(Path.Combine(Path.GetDirectoryName(ThisFolder)!, expected), folder);
        Assert.Matches(@"^Conjecture\.Core\.Tests\.Internal\.ExampleLocatorTests/Locate_\w+-[0-9a-f]{8}$", testId);
    }

    [Fact]
    public void Locate_AbsoluteExamplesPath_KeepsIt()
    {
        var path = Path.GetTempPath();

        Assert.Equal(path, Locate(typeof(Base), nameof(Base.Inherited), databasePath: path).Folder);
    }

    [Theory]
    [InlineData("/_/src/Conjecture.Core.Tests/Internal/ExampleLocatorTests.cs")]
    [InlineData("/_1/src/Conjecture.Core.Tests/Internal/ExampleLocatorTests.cs")]
    [InlineData(@"/_/src\Conjecture.Core.Tests\Internal\ExampleLocatorTests.cs")]
    public void FindSourceFile_PathShortenedByCiBuild_FindsTheFile(string path)
    {
        var file = ExampleLocator.FindSourceFile(path, typeof(ExampleLocatorTests).Assembly.Location);

        Assert.NotNull(file);
        Assert.Equal(ThisFile, Path.GetFullPath(file));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/_/src/NoSuchFile.cs")]
    [InlineData("/elsewhere/NoSuchFile.cs")]
    public void FindSourceFile_NoSuchFile_ReturnsNull(string? path)
    {
        Assert.Null(ExampleLocator.FindSourceFile(path, typeof(ExampleLocatorTests).Assembly.Location));
    }

    [Fact]
    public void FindProjectFolder_NoProjectFile_ReturnsWorkingDirectory()
    {
        Assert.Equal(Directory.GetCurrentDirectory(), ExampleLocator.FindProjectFolder(Path.Combine(Path.GetTempPath(), "Tests.dll")));
        Assert.Equal(Directory.GetCurrentDirectory(), ExampleLocator.FindProjectFolder(""));
    }

#pragma warning disable IDE0060
    private class Base
    {
        public void Inherited()
        {
        }

        public void Overloaded(int x)
        {
        }

        public void Overloaded(List<int> x)
        {
        }

        public void Overloaded(List<string> x)
        {
        }
    }
#pragma warning restore IDE0060

    private sealed class Derived : Base;

    private sealed class Generic<T>
    {
        public void AMethodWithSuchALongNameThatItsFileWouldNotFitInAPathOnEveryOperatingSystem()
        {
        }
    }
}