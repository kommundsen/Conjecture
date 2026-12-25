// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Net;

using Conjecture.Generated;

namespace Conjecture.Core;

internal static class IPEndPointStrategyRegistration
{
    internal static void Register()
    {
        StrategyRegistry.Register(
            typeof(IPEndPoint),
            static () => new IPEndPointProvider());
    }

    private sealed class IPEndPointProvider : IStrategyProvider<IPEndPoint>
    {
        public Strategy<IPEndPoint> Create() => Strategy.IPEndPoints();
    }
}