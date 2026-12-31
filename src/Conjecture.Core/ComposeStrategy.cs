// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class GenerationContext(ConjectureData data) : IGenerationContext
{
    /// <summary>Whether an assumption failed, also when the factory caught that exception.</summary>
    internal bool IsRejected { get; private set; }

    public T Generate<T>(Strategy<T> strategy)
    {
        return data.DrawPart(strategy);
    }

    // Does NOT call MarkInvalid — ComposeStrategy owns the retry budget.
    public void Assume(bool condition)
    {
        if (!condition)
        {
            IsRejected = true;
            throw new UnsatisfiedAssumptionException();
        }
    }

    public void Maximize(double observation, string label = "default")
    {
        data.RecordObservation(label, observation);
    }

    public void Minimize(double observation, string label = "default")
    {
        Maximize(-observation, label);
    }
}

internal sealed class ComposeStrategy<T>(Func<IGenerationContext, T> factory) : Strategy<T>
{
    private const int MaxAttempts = 200;

    internal override T Generate(ConjectureData data)
    {
        for (var i = 0; i < MaxAttempts; i++)
        {
            GenerationContext context = new(data);
            var start = data.StartValue();
            try
            {
                var value = data.Experiment is null ? factory(context) : DrawObject(data, context);
                if (!context.IsRejected && data.Status != Status.Invalid)
                {
                    data.EndValue(start, factory);
                    return value;
                }
            }
            catch (Exception ex) when (ex is UnsatisfiedAssumptionException || context.IsRejected || data.Status == Status.Invalid)
            {
                // The factory can wrap the exception in another one.
            }

            // A strategy in the factory already tried often enough, and nothing can be drawn after it gave up.
            data.ThrowIfRejected();
        }

        throw data.Reject("The assumptions in Compose() rejected too many values.");
    }

    // On its own, because a lambda in Generate would cost memory for each example.
    private T DrawObject(ConjectureData data, GenerationContext context)
    {
        return data.DrawObject(() => factory(context));
    }
}