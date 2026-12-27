// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Fails an example because no order of its commands explains their answers. The message shows them.</summary>
internal sealed class RaceFoundException(string message) : Exception(message);
