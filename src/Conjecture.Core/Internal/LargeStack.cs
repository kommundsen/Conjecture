// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Runs work on a thread with a large stack. A method that calls itself for each level of a deep tree would overflow a normal one,
/// and that ends the whole test run.
/// </summary>
internal static class LargeStack
{
    /// <summary>The size for a 64-bit process.</summary>
    internal const int Bytes64 = 512 * 1024 * 1024;

    /// <summary>
    /// 8 KB for each of 65,536 levels. The system only uses the memory that the calls need, but a 32-bit process has few addresses.
    /// </summary>
    private static readonly int Bytes = Environment.Is64BitProcess ? Bytes64 : 64 * 1024 * 1024;

    internal static Task Run(Action work)
    {
        // A browser can't give a thread more.
        if (OperatingSystem.IsBrowser())
        {
            work();
            return Task.CompletedTask;
        }

        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread thread = new(() =>
        {
            try
            {
                work();
                finished.SetResult();
            }
            catch (Exception e)
            {
                finished.SetException(e);
            }
        }, Bytes)
        {
            IsBackground = true,
            Name = "Conjecture sizes",
        };
        thread.Start();
        return finished.Task;
    }
}