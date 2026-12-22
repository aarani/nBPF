using System.Reflection.Emit;
using Nbpf.Compiler.IL;

namespace Nbpf.Compiler.Frontend;

/// <summary>A straight-line run of IL: control enters at the first instruction and leaves at the last.</summary>
public sealed class IlBlock
{
    internal IlBlock(int index, int startOffset)
    {
        Index = index;
        StartOffset = startOffset;
    }

    public int Index { get; }
    public int StartOffset { get; }
    public List<Instruction> Instructions { get; } = [];

    /// <summary>In branch order for a conditional (target first, then fall-through), and in case order for a switch (default last).</summary>
    public List<IlBlock> Successors { get; } = [];

    public List<IlBlock> Predecessors { get; } = [];

    /// <summary>How many values the evaluation stack holds on entry. Every path into the block agrees.</summary>
    public int EntryDepth { get; internal set; }

    public Instruction Last => Instructions[^1];

    public override string ToString() => $"IL_{StartOffset:X4}";
}

/// <summary>
/// The control-flow graph of one method's IL, with the evaluation stack depth at every
/// block entry. The stack depth is what lets the SSA builder treat each stack position as
/// a variable that flows through the graph like a local does, which handles the stack
/// being non-empty across a branch (<c>a ? b : c</c> is IL that does exactly that).
/// </summary>
public sealed class IlCfg
{
    private IlCfg(IReadOnlyList<IlBlock> blocks, List<IlBlock> reversePostorder)
    {
        Blocks = blocks;
        ReversePostorder = reversePostorder;
    }

    /// <summary>Every block, reachable or not, in offset order.</summary>
    public IReadOnlyList<IlBlock> Blocks { get; }

    public IlBlock Entry => Blocks[0];

    /// <summary>Reachable blocks in reverse postorder: every block comes after its predecessors, except along back edges.</summary>
    public IReadOnlyList<IlBlock> ReversePostorder { get; }

    /// <summary>Whether control can reach the block from the method entry.</summary>
    public bool IsReachable(IlBlock block) => _reachable.Contains(block);

    private HashSet<IlBlock> _reachable = [];

    /// <summary>Whether a back edge enters the block.</summary>
    internal bool IsLoopHeader(IlBlock block)
    {
        // A predecessor that does not come before the block in reverse postorder.
        var earlier = ReversePostorder.TakeWhile(b => b != block).ToHashSet();
        return block.Predecessors.Any(p => IsReachable(p) && !earlier.Contains(p));
    }

    public static IlCfg Build(ClrMethod method)
    {
        var body = method.Body ?? throw new InvalidOperationException($"{method} has no body.");
        var instructions = body.Instructions;
        if (instructions.Count == 0)
            throw new BadImageFormatException($"{method}: empty method body.");

        // Leaders: the entry, every jump target, and whatever follows a jump or a method exit.
        var leaders = new SortedSet<int> { 0 };
        foreach (var instruction in instructions)
        {
            foreach (var target in instruction.BranchTargets)
                leaders.Add(target);
            if (EndsBlock(instruction) && instruction.End < body.CodeSize)
                leaders.Add(instruction.End);
        }

        var blocks = new List<IlBlock>();
        var byOffset = new Dictionary<int, IlBlock>();
        IlBlock? current = null;
        foreach (var instruction in instructions)
        {
            if (leaders.Contains(instruction.Offset))
            {
                current = new IlBlock(blocks.Count, instruction.Offset);
                blocks.Add(current);
                byOffset[instruction.Offset] = current;
            }

            current!.Instructions.Add(instruction);
        }

        foreach (var block in blocks)
        {
            var last = block.Last;
            foreach (var target in last.BranchTargets)
                Link(block, byOffset[target]);
            if (FallsThrough(last) && last.End < body.CodeSize)
                Link(block, byOffset[last.End]);
        }

        var order = ReversePostorderFrom(blocks[0]);
        var cfg = new IlCfg(blocks, order) { _reachable = [.. order] };
        cfg.ComputeStackDepths(method);
        return cfg;
    }

    private static void Link(IlBlock from, IlBlock to)
    {
        from.Successors.Add(to);
        to.Predecessors.Add(from);
    }

    private static bool EndsBlock(Instruction i) =>
        i.OpCode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch or FlowControl.Return or FlowControl.Throw;

    private static bool FallsThrough(Instruction i) =>
        i.OpCode.FlowControl is not (FlowControl.Branch or FlowControl.Return or FlowControl.Throw);

    private static List<IlBlock> ReversePostorderFrom(IlBlock entry)
    {
        var postorder = new List<IlBlock>();
        var visited = new HashSet<IlBlock> { entry };
        var stack = new Stack<(IlBlock Block, int Next)>();
        stack.Push((entry, 0));
        while (stack.Count > 0)
        {
            var (block, next) = stack.Pop();
            if (next < block.Successors.Count)
            {
                stack.Push((block, next + 1));
                var successor = block.Successors[next];
                if (visited.Add(successor))
                    stack.Push((successor, 0));
            }
            else
            {
                postorder.Add(block);
            }
        }

        postorder.Reverse();
        return postorder;
    }

    private void ComputeStackDepths(ClrMethod method)
    {
        var known = new Dictionary<IlBlock, int> { [Entry] = 0 };
        var work = new Queue<IlBlock>();
        work.Enqueue(Entry);
        while (work.Count > 0)
        {
            var block = work.Dequeue();
            var depth = known[block];
            block.EntryDepth = depth;
            foreach (var instruction in block.Instructions)
            {
                var (pops, pushes) = StackEffect(instruction, method);
                depth -= pops;
                if (depth < 0)
                    throw new BadImageFormatException($"{method}: IL_{instruction.Offset:X4}: {instruction.OpCode.Name} pops an empty stack.");
                depth += pushes;
            }

            foreach (var successor in block.Successors)
            {
                if (known.TryGetValue(successor, out var existing))
                {
                    if (existing != depth)
                        throw new BadImageFormatException($"{method}: {successor} is entered with stack depth {existing} and {depth}.");
                }
                else
                {
                    known[successor] = depth;
                    work.Enqueue(successor);
                }
            }
        }
    }

    /// <summary>How many values an instruction takes off the evaluation stack and puts back.</summary>
    internal static (int Pops, int Pushes) StackEffect(Instruction instruction, ClrMethod method)
    {
        var op = instruction.OpCode;
        int pops, pushes;

        if (op.StackBehaviourPop == StackBehaviour.Varpop)
        {
            switch (instruction.Operand)
            {
                case MethodRef call:
                    pops = call.Signature.Parameters.Length + (call.Signature.HasThis && op != OpCodes.Newobj ? 1 : 0);
                    break;
                case MethodSig indirect:
                    pops = indirect.Parameters.Length + (indirect.HasThis ? 1 : 0) + 1;
                    break;
                default: // ret
                    pops = method.Signature.ReturnType.IsVoid() ? 0 : 1;
                    break;
            }
        }
        else
        {
            pops = Count(op.StackBehaviourPop.ToString());
        }

        if (op.StackBehaviourPush == StackBehaviour.Varpush)
        {
            pushes = instruction.Operand switch
            {
                MethodRef call when op == OpCodes.Newobj => 1,
                MethodRef call => call.Signature.ReturnType.IsVoid() ? 0 : 1,
                MethodSig indirect => indirect.ReturnType.IsVoid() ? 0 : 1,
                _ => 1,
            };
        }
        else
        {
            pushes = Count(op.StackBehaviourPush.ToString());
        }

        return (pops, pushes);
    }

    /// <summary>Counts the operands in a behaviour name: <c>Pop0</c> is none, <c>Popi_popi_popi</c> is three.</summary>
    private static int Count(string behaviour) => behaviour.EndsWith('0') ? 0 : behaviour.Split('_').Length;
}
