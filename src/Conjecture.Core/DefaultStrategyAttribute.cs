// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Makes an <see cref="IStrategyProvider{T}"/> the default for its type: for test parameters, in <see cref="Strategy.For{T}()"/> and inside
/// other types. Inside its <c>Create</c> method, <see cref="Strategy.For{T}()"/> returns the generated strategy.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DefaultStrategyAttribute : Attribute { }