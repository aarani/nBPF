object Nbpf.Compiler.Fixtures.MessageHelpers

MessageHelpers.Reshape:  ; 59 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x0
    2: r4 = r1
    3: r1 = r6
    4: r2 = 0x0
    5: r3 = 0x2
    6: call 0x5b
    7: r1 = r0
    8: if r1 != 0x0 goto +0x30
    9: r1 = 0x0
   10: r4 = r1
   11: r1 = r6
   12: r2 = 0x0
   13: r3 = 0x2
   14: call 0x5a
   15: r1 = r0
   16: if r1 != 0x0 goto +0x26
   17: r1 = 0x0
   18: r4 = r1
   19: r1 = r6
   20: r2 = 0x0
   21: r3 = 0x4
   22: call 0x3f
   23: r1 = r0
   24: if r1 != 0x0 goto +0x1c
   25: r1 = *(u64 *)(r6 + 0x0)
   26: r2 = *(u64 *)(r6 + 0x8)
   27: r3 = r1
   28: r3 += 0x2
   29: if r3 <= r2 goto +0x2
   30: w0 = 0x0
   31: exit
   32: *(u16 *)(r1 + 0x0) = 0x3e3e
   33: r1 = 0x0
   34: r4 = r1
   35: r1 = r6
   36: r2 = 0x4
   37: r3 = 0x5
   38: call 0x3f
   39: r1 = r0
   40: if r1 != 0x0 goto +0xa
   41: r1 = *(u64 *)(r6 + 0x0)
   42: r2 = *(u64 *)(r6 + 0x8)
   43: r3 = r1
   44: r3 += 0x1
   45: if r3 <= r2 goto +0x2
   46: w0 = 0x0
   47: exit
   48: *(u8 *)(r1 + 0x0) = 0x21
   49: w0 = 0x1
   50: exit
   51: w0 = 0x0
   52: exit
   53: w0 = 0x0
   54: exit
   55: w0 = 0x0
   56: exit
   57: w0 = 0x0
   58: exit

MessageHelpers.FourAtATime:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x44)
    2: call MessageHelpers.Note
    3: r1 = r6
    4: r2 = 0x4
    5: call 0x3d
    6: w0 = 0x1
    7: exit
        ; insn 2: Call MessageHelpers.Note

MessageHelpers.WaitForEight:  ; 10 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x44)
    2: call MessageHelpers.Note
    3: w1 = *(u32 *)(r6 + 0x44)
    4: if w1 >= 0x8 goto +0x3
    5: r1 = r6
    6: r2 = 0x8
    7: call 0x3e
    8: w0 = 0x1
    9: exit
        ; insn 2: Call MessageHelpers.Note

MessageHelpers.Note:  ; 31 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x14
    9: r2 = *(u64 *)(r1 + 0x0)
   10: w2 = w2
   11: r3 = r2
   12: w3 += 0x1
   13: w3 = w3
   14: *(u64 *)(r1 + 0x0) = r3
   15: r1 = r2
   16: w1 += 0x1
   17: *(u32 *)(r10 - 0x8) = w1
   18: r1 = map[seen] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x1
   23: r1 = r0
   24: if r1 == 0x0 goto +0x2
   25: w2 = w6
   26: *(u64 *)(r1 + 0x0) = r2
   27: r0 = 0x0
   28: exit
   29: r0 = 0x0
   30: exit
        ; insn 2: MapFd seen
        ; insn 18: MapFd seen
