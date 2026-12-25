// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class EmailAddressStringStrategy : Strategy<string>
{
    private readonly IdentifierStringStrategy localPart = new(1, 6, 1, 4);
    private readonly HostNameStringStrategy hostPart = new(2, 2);

    internal override string Generate(ConjectureData data)
    {
        var local = localPart.Generate(data);
        var host = hostPart.Generate(data);
        return local + "@" + host;
    }
}