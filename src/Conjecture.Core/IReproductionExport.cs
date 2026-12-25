// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Optional interface for <c>[PropertyTest]</c> attributes that support exporting
/// reproduction files on test failure. Implement alongside <see cref="IPropertyTest"/>
/// to opt in to this capability.
/// </summary>
internal interface IReproductionExport
{
    /// <summary>Whether to export a reproduction file when the test fails.</summary>
    bool ExportReproduction { get; }

    /// <summary>Output path for exported reproduction files.</summary>
    string ReproductionPath { get; }
}
