// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Playground;

internal sealed record CompileError(int Line, int Column, string Id, string Message);

internal sealed record CompileResult(IReadOnlyList<CompileError> Errors, IReadOnlyList<string> Properties);

internal sealed record FailingValue(string Name, string Value, string? Remark);

/// <summary>The smallest failing example, and why it fails. <c>FoundAfter</c> is null for an <c>[Example]</c>.</summary>
internal sealed record FailingExample(IReadOnlyList<FailingValue> Values, string? Remark, string Reason, long? FoundAfter);

internal sealed record PropertyResult(
    string Name,
    bool Passed,
    long ExampleCount,
    IReadOnlyList<string> FailingExamples,
    FailingExample? Smallest,
    string? Message,
    string Output,
    double Milliseconds);
