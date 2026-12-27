// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Deletes two commands of a state machine that aren't next to each other. Without the first one, the second one often
/// makes no sense or does something else, such as opening a file and closing it again.
/// </summary>
internal sealed class DeleteCommandPairsPass : IShrinkPass
{
    public string PassName => "delete_command_pairs";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Collections.Count; i++)
        {
            while (HasCommands(state, i) && await TryDeletePair(state, i))
            {
                progress = true;
            }
        }

        return progress;
    }

    private static bool HasCommands(ShrinkState state, int index)
    {
        return index < state.Collections.Count
            && state.Collections[index] is { Count: > 2 } commands
            && commands.Starts[0] < state.Nodes.Count
            && state.Nodes[commands.Starts[0]].Kind == IRNodeKind.CommandStart;
    }

    private static async ValueTask<bool> TryDeletePair(ShrinkState state, int index)
    {
        var commands = state.Collections[index];
        for (var first = 0; first < commands.Count - 1; first++)
        {
            for (var second = first + 1; second < commands.Count; second++)
            {
                List<IRNode> candidate = [.. state.Nodes];
                Remove(candidate, commands, second);
                Remove(candidate, commands, first);
                var length = candidate[commands.SizeNode];
                candidate[commands.SizeNode] = length.WithValue(length.Value - 2);
                if (await state.TryUpdate(candidate))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Remove(List<IRNode> nodes, CollectionSpan commands, int command)
    {
        nodes.RemoveRange(commands.Starts[command], commands.Starts[command + 1] - commands.Starts[command]);
    }
}
