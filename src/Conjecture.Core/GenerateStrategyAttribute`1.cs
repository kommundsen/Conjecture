// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Generates a strategy for <typeparamref name="T"/> in this project. Only needed when no test names the type, for example because it is
/// the type argument of a generic base class.
/// </summary>
/// <typeparam name="T">The type to generate, which can be in another project.</typeparam>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class GenerateStrategyAttribute<T> : Attribute { }