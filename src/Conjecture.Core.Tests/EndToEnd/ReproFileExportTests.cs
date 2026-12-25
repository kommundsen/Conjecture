// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>
/// End-to-end tests for the reproduction-export feature using the public API.
/// Tests of the written file live in <c>Internal/ReproFileBuilderWriteTests.cs</c>.
/// </summary>
public sealed class ReproFileExportTests
{
    // ── ConjectureSettings public defaults ───────────────────────────────

    [Fact]
    public void ConjectureSettings_ExportReproduction_DefaultIsFalse()
    {
        ConjectureSettings settings = new();
        Assert.False(settings.ExportReproduction);
    }

    [Fact]
    public void ConjectureSettings_ReproductionPath_DefaultIsConjecturePath()
    {
        ConjectureSettings settings = new();
        Assert.Equal(".conjecture/repros/", settings.ReproductionPath);
    }

    // ── PropertyTestAttribute (xUnit v3) public defaults ─────────────────────

    [Fact]
    public void PropertyTestAttribute_ExportReproduction_DefaultIsFalse()
    {
        PropertyTestAttribute attr = new();
        Assert.False(attr.ExportReproduction);
    }

    [Fact]
    public void PropertyTestAttribute_ExportReproduction_CanBeSetToTrue()
    {
        PropertyTestAttribute attr = new() { ExportReproduction = true };
        Assert.True(attr.ExportReproduction);
    }

    [Fact]
    public void PropertyTestAttribute_ReproductionPath_DefaultIsConjecturePath()
    {
        PropertyTestAttribute attr = new();
        Assert.Equal(".conjecture/repros/", attr.ReproductionPath);
    }

    [Fact]
    public void PropertyTestAttribute_ReproductionPath_CanBeCustomised()
    {
        PropertyTestAttribute attr = new() { ReproductionPath = "/tmp/my-repros/" };
        Assert.Equal("/tmp/my-repros/", attr.ReproductionPath);
    }
}
