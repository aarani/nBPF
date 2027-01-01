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

MessageHelpers.FourAtATime:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x44)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0xb
    9: r1 = *(u64 *)(r0 + 0x0)
   10: w1 += 0x1
   11: *(u64 *)(r0 + 0x0) = r1
   12: *(u32 *)(r10 - 0x8) = w1
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: if r0 == 0x0 goto +0x1
   19: *(u64 *)(r0 + 0x0) = r7
   20: r1 = r6
   21: r2 = 0x4
   22: call 0x3d
   23: w0 = 0x1
   24: exit
        ; insn 3: MapFd seen
        ; insn 13: MapFd seen

MessageHelpers.WaitForEight:  ; 27 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x44)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0xb
    9: r1 = *(u64 *)(r0 + 0x0)
   10: w1 += 0x1
   11: *(u64 *)(r0 + 0x0) = r1
   12: *(u32 *)(r10 - 0x8) = w1
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x1
   18: if r0 == 0x0 goto +0x1
   19: *(u64 *)(r0 + 0x0) = r7
   20: w1 = *(u32 *)(r6 + 0x44)
   21: if w1 >= 0x8 goto +0x3
   22: r1 = r6
   23: r2 = 0x8
   24: call 0x3e
   25: w0 = 0x1
   26: exit
        ; insn 3: MapFd seen
        ; insn 13: MapFd seen
