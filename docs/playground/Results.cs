// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Playground;

internal sealed record CompileError(int Line, int Column, string Id, string Message);

internal sealed record CompileResult(IReadOnlyList<CompileError> Errors, IReadOnlyList<string> Properties);

internal sealed record PropertyResult(
    string Name,
    bool Passed,
    int ExampleCount,
    IReadOnlyList<string> FailingExamples,
    string? Message,
    string Output,
    double Milliseconds);
