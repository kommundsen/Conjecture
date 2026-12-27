// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Extension methods on <see cref="Strategy{T}"/> for <see cref="RecurringEventSeries"/>.</summary>
public static class RecurringEventExtensions
{
    extension(Strategy<RecurringEventSeries> source)
    {
        /// <summary>
        /// Returns a strategy biased toward windows that overlap a DST transition in <see cref="RecurringEventSeries.Zone"/>.
        /// Places the window start just before a randomly chosen transition between 2020 and 2030 and regenerates
        /// <see cref="RecurringEventSeries.Occurrences"/> for the new window.
        /// Falls back to the base strategy when no transitions are available.
        /// </summary>
        public Strategy<RecurringEventSeries> NearDstTransition()
        {
            return Strategy.Compose<RecurringEventSeries>(ctx =>
            {
                var sample = ctx.Generate(source);
                var transitions = ZoneTransitions.Of(sample.Zone);

                if (transitions.Length == 0)
                {
                    return sample;
                }

                var index = ctx.Generate(Strategy.Integers<int>(0, transitions.Length - 1));
                var transition = transitions[index];
                var windowDuration = sample.WindowEnd - sample.WindowStart;

                // Jitter so the transition lands somewhere inside the window.
                var jitterTicks = ctx.Generate(Strategy.Integers<long>(-windowDuration.Ticks, 0));
                var newWindowStart = transition.AddTicks(jitterTicks);
                var newWindowEnd = newWindowStart + windowDuration;

                // Re-walk nextOccurrence so Occurrences reflects the new window.
                List<DateTimeOffset> occurrences = [];
                var current = sample.NextOccurrence(newWindowStart);
                var steps = 0;
                while (current is not null && current.Value <= newWindowEnd)
                {
                    if (++steps > 10_000)
                    {
                        throw new InvalidOperationException(
                            "nextOccurrence did not advance past the window after 10 000 steps. " +
                            "Ensure the delegate always returns a value strictly after its input.");
                    }

                    if (current.Value >= newWindowStart)
                    {
                        occurrences.Add(current.Value);
                    }

                    current = sample.NextOccurrence(current.Value);
                }

                return sample with
                {
                    WindowStart = newWindowStart,
                    WindowEnd = newWindowEnd,
                    Occurrences = occurrences.AsReadOnly(),
                };
            });
        }
    }
}