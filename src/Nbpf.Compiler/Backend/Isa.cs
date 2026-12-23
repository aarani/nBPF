namespace Nbpf.Compiler.Backend;

/// <summary>
/// The eBPF instruction encoding, from the kernel's instruction-set specification. These are the
/// compiler's own constants, written from the spec rather than borrowed from the loader, so the
/// emitter and the loader cannot share a mistake.
/// </summary>
internal static class Isa
{
    // Instruction classes (low 3 bits).
    internal const byte LD = 0x00, LDX = 0x01, ST = 0x02, STX = 0x03, ALU = 0x04, JMP = 0x05, JMP32 = 0x06, ALU64 = 0x07;

    // ALU and ALU64 operations (high 4 bits).
    internal const byte ADD = 0x00, SUB = 0x10, MUL = 0x20, DIV = 0x30, OR = 0x40, AND = 0x50, LSH = 0x60, RSH = 0x70,
        NEG = 0x80, MOD = 0x90, XOR = 0xa0, MOV = 0xb0, ARSH = 0xc0, END = 0xd0;

    // Source operand: the immediate, or the src register. For END, X selects big-endian.
    internal const byte K = 0x00, X = 0x08;

    // Jump operations.
    internal const byte JA = 0x00, JEQ = 0x10, JGT = 0x20, JGE = 0x30, JSET = 0x40, JNE = 0x50, JSGT = 0x60, JSGE = 0x70,
        CALL = 0x80, EXIT = 0x90, JLT = 0xa0, JLE = 0xb0, JSLT = 0xc0, JSLE = 0xd0;

    // Memory access sizes and modes.
    internal const byte W = 0x00, H = 0x08, B = 0x10, DW = 0x18;
    internal const byte IMM = 0x00, MEM = 0x60, ATOMIC = 0xc0;

    internal const byte LdImm64 = LD | IMM | DW;

    /// <summary>The offset of a 64-bit register mov that casts between address spaces (<c>BPF_ADDR_SPACE_CAST</c>), and the immediate of the cast from an arena's (1) to the kernel's (0).</summary>
    internal const int AddrSpaceCast = 1, ArenaToKernel = 1;

    /// <summary>The atomic operation field (in imm) of an atomic add, and the flag that makes it return the old value.</summary>
    internal const int AtomicAdd = 0x00, AtomicFetch = 0x01;

    /// <summary>src_reg of a call that is a BPF-to-BPF call, and of an LD_IMM64 holding a map or a pointer into one.</summary>
    internal const byte PseudoCall = 1, PseudoMapFd = 1, PseudoMapValue = 2, PseudoKfuncCall = 2, PseudoFunc = 4;

    internal static byte Alu64(byte op, byte source) => (byte)(ALU64 | op | source);
    internal static byte Alu32(byte op, byte source) => (byte)(ALU | op | source);
    internal static byte Jmp(byte op, byte source, bool is32) => (byte)((is32 ? JMP32 : JMP) | op | source);

    internal static byte Size(int bytes) => bytes switch
    {
        1 => B,
        2 => H,
        4 => W,
        8 => DW,
        _ => throw new ArgumentOutOfRangeException(nameof(bytes), bytes, "a BPF memory access is 1, 2, 4 or 8 bytes"),
    };

    internal static byte Load(int bytes) => (byte)(LDX | MEM | Size(bytes));
    internal static byte Store(int bytes) => (byte)(STX | MEM | Size(bytes));
    internal static byte StoreImm(int bytes) => (byte)(ST | MEM | Size(bytes));
    internal static byte Atomic(int bytes) => (byte)(STX | ATOMIC | Size(bytes));

    internal static byte Class(byte opcode) => (byte)(opcode & 0x07);

    internal static bool IsAlu(byte opcode) => Class(opcode) is ALU or ALU64;

    internal static bool IsConditionalJump(byte opcode) =>
        Class(opcode) is JMP or JMP32 && (opcode & 0xF0) is not (JA or CALL or EXIT);

    /// <summary>The jump that is taken exactly when <paramref name="jump"/> is not, or null (JSET has no inverse).</summary>
    internal static byte? Invert(byte jump) => (jump & 0xF0) switch
    {
        JEQ => (byte)((jump & 0x0F) | JNE),
        JNE => (byte)((jump & 0x0F) | JEQ),
        JGT => (byte)((jump & 0x0F) | JLE),
        JLE => (byte)((jump & 0x0F) | JGT),
        JGE => (byte)((jump & 0x0F) | JLT),
        JLT => (byte)((jump & 0x0F) | JGE),
        JSGT => (byte)((jump & 0x0F) | JSLE),
        JSLE => (byte)((jump & 0x0F) | JSGT),
        JSGE => (byte)((jump & 0x0F) | JSLT),
        JSLT => (byte)((jump & 0x0F) | JSGE),
        _ => null,
    };

    /// <summary>The same comparison with its operands swapped: <c>a &lt; b</c> is <c>b &gt; a</c>.</summary>
    internal static byte Swap(byte jump) => (jump & 0xF0) switch
    {
        JGT => (byte)((jump & 0x0F) | JLT),
        JLT => (byte)((jump & 0x0F) | JGT),
        JGE => (byte)((jump & 0x0F) | JLE),
        JLE => (byte)((jump & 0x0F) | JGE),
        JSGT => (byte)((jump & 0x0F) | JSLT),
        JSLT => (byte)((jump & 0x0F) | JSGT),
        JSGE => (byte)((jump & 0x0F) | JSLE),
        JSLE => (byte)((jump & 0x0F) | JSGE),
        _ => jump,
    };
}
