object Nbpf.Compiler.Fixtures.MessageHelpers

MessageHelpers.Reshape:  ; 41 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: r2 = 0x0
    3: r3 = 0x2
    4: r4 = 0x0
    5: call 0x5b
    6: if r0 != 0x0 goto +0x20
    7: r1 = r6
    8: r2 = 0x0
    9: r3 = 0x2
   10: r4 = 0x0
   11: call 0x5a
   12: if r0 != 0x0 goto +0x1a
   13: r1 = r6
   14: r2 = 0x0
   15: r3 = 0x4
   16: r4 = 0x0
   17: call 0x3f
   18: if r0 != 0x0 goto +0x14
   19: r1 = *(u64 *)(r6 + 0x0)
   20: r2 = *(u64 *)(r6 + 0x8)
   21: r3 = r1
   22: r3 += 0x2
   23: if r3 > r2 goto +0xf
   24: *(u16 *)(r1 + 0x0) = 0x3e3e
   25: r1 = r6
   26: r2 = 0x4
   27: r3 = 0x5
   28: r4 = 0x0
   29: call 0x3f
   30: if r0 != 0x0 goto +0x8
   31: r1 = *(u64 *)(r6 + 0x0)
   32: r2 = *(u64 *)(r6 + 0x8)
   33: r3 = r1
   34: r3 += 0x1
   35: if r3 > r2 goto +0x3
   36: *(u8 *)(r1 + 0x0) = 0x21
   37: w0 = 0x1
   38: exit
   39: w0 = 0x0
   40: exit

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

MessageHelpers.Note:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xe
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r2 = r1
   10: w2 += 0x1
   11: *(u64 *)(r0 + 0x0) = r2
   12: w1 += 0x1
   13: *(u32 *)(r10 - 0x8) = w1
   14: r1 = map[seen] ll
   16: r2 = r10
   17: r2 += -0x8
   18: call 0x1
   19: if r0 == 0x0 goto +0x2
   20: w1 = w6
   21: *(u64 *)(r0 + 0x0) = r1
   22: r0 = 0x0
   23: exit
        ; insn 2: MapFd seen
        ; insn 14: MapFd seen
