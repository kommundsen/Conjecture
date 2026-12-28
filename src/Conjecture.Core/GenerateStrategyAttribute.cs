// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Marks a type for automatic <c>IStrategyProvider</c> derivation by the source generator. A type that a test uses doesn't need it, so
/// production code can do without Conjecture. Meant for exploration and for types in a test project.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
public sealed class GenerateStrategyAttribute : Attribute { }