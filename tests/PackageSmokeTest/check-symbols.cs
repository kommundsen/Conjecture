// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Usage: dotnet run check-symbols.cs -- <folder with packages>
// Checks that every assembly in the packages has its debug symbols inside, and that they say where to get the source.
// Without them, users can't step into Conjecture in a debugger.

using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

Guid sourceLink = new("CC110556-A091-4D38-9FEC-25AB9A351A6A");
Guid embeddedSource = new("0E8A571B-6926-466E-B4AD-8AB04611F5FE");
var failures = 0;
var assemblies = 0;

foreach (var package in Directory.GetFiles(args[0], "*.nupkg"))
{
    using var zip = ZipFile.OpenRead(package);
    foreach (var entry in zip.Entries.Where(e => e.FullName.EndsWith(".dll", StringComparison.Ordinal)))
    {
        assemblies++;
        using MemoryStream dll = new();
        using (var stream = entry.Open())
        {
            stream.CopyTo(dll);
        }

        dll.Position = 0;
        if (Problem(dll) is { } problem)
        {
            Console.WriteLine($"{Path.GetFileName(package)}: {entry.FullName} {problem}");
            failures++;
        }
    }
}

if (assemblies == 0)
{
    Console.WriteLine($"No assemblies in the packages in {args[0]}");
    return 1;
}

if (failures > 0)
{
    return 1;
}

Console.WriteLine($"All {assemblies} assemblies in the packages have debug symbols and source links");
return 0;

string? Problem(Stream dll)
{
    using PEReader pe = new(dll);
    var embedded = pe.ReadDebugDirectory().Where(e => e.Type == DebugDirectoryEntryType.EmbeddedPortablePdb).ToList();
    if (embedded.Count == 0)
    {
        return "has no debug symbols";
    }

    using var provider = pe.ReadEmbeddedPortablePdbDebugDirectoryData(embedded[0]);
    var pdb = provider.GetMetadataReader();
    var link = pdb.CustomDebugInformation
        .Select(pdb.GetCustomDebugInformation)
        .Where(i => pdb.GetGuid(i.Kind) == sourceLink)
        .Select(i => System.Text.Encoding.UTF8.GetString(pdb.GetBlobBytes(i.Value)))
        .FirstOrDefault();
    if (link is null || !link.Contains("https://raw.githubusercontent.com/kommundsen/Conjecture/", StringComparison.Ordinal))
    {
        return "has no link to the source on GitHub";
    }

    // Generated files aren't on GitHub, so they must be inside.
    var missing = pdb.Documents
        .Where(d => !pdb.GetCustomDebugInformation(d).Any(h => pdb.GetGuid(pdb.GetCustomDebugInformation(h).Kind) == embeddedSource))
        .Select(d => pdb.GetString(pdb.GetDocument(d).Name))
        .Where(name => name.Contains("/obj/", StringComparison.Ordinal) || name.Contains("\\obj\\", StringComparison.Ordinal))
        .ToList();
    return missing.Count > 0 ? $"has generated files without their source: {string.Join(", ", missing)}" : null;
}
