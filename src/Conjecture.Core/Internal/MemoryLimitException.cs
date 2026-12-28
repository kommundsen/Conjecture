// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;

namespace Conjecture.Internal;

/// <summary>An example allocated more memory than it may. A failure like any other, so that the example is shrunk and saved.</summary>
internal sealed class MemoryLimitException(long bytes, int limitMegabytes) : Exception(string.Create(
    CultureInfo.InvariantCulture,
    $"The example allocated {bytes / 1048576.0:N1} MB of memory, more than the limit of {limitMegabytes:N0} MB."));