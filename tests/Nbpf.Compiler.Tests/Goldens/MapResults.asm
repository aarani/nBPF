object Nbpf.Compiler.Fixtures.MapResults

MapResults.Insert:  ; 41 slots, stack 24 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r2 = r6
    7: r2 += 0x2
    8: if r2 <= r1 goto +0x2
    9: w0 = 0x2
   10: exit
   11: *(u32 *)(r10 - 0x18) = 0x0
   12: r1 = map[seen] ll
   14: r2 = r10
   15: r2 += -0x18
   16: call 0x1
   17: r7 = r0
   18: if r7 == 0x0 goto +0x14
   19: *(u32 *)(r7 + 0x0) = 0x1
   20: w1 = *(u8 *)(r6 + 0x0)
   21: *(u32 *)(r10 - 0x8) = w1
   22: *(u32 *)(r10 - 0x10) = 0x1
   23: w1 = *(u8 *)(r6 + 0x1)
   24: if w1 == 0x1 goto +0x2
   25: r4 = 0x0
   26: goto +0x1
   27: r4 = 0x1
   28: r1 = map[counts] ll
   30: r2 = r10
   31: r2 += -0x8
   32: r3 = r10
   33: r3 += -0x10
   34: call 0x2
   35: if w0 == 0x0 goto +0x1
   36: *(u32 *)(r7 + 0x0) = 0x0
   37: w0 = 0x1
   38: exit
   39: w0 = 0x0
   40: exit
        ; insn 12: MapFd seen
        ; insn 28: MapFd counts

MapResults.Remove:  ; 33 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x1
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x10) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x10
   12: call 0x1
   13: r7 = r0
   14: if r7 == 0x0 goto +0x10
   15: w1 = *(u8 *)(r6 + 0x0)
   16: *(u32 *)(r10 - 0x8) = w1
   17: r1 = map[counts] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x3
   22: w1 = 0x1
   23: if w0 == 0x0 goto +0x1
   24: w1 = 0x0
   25: w2 = 0x1
   26: if w1 > 0x0 goto +0x1
   27: w2 = 0x0
   28: *(u32 *)(r7 + 0x0) = w2
   29: w0 = 0x1
   30: exit
   31: w0 = 0x0
   32: exit
        ; insn 8: MapFd seen
        ; insn 17: MapFd counts

MapResults.Forget:  ; 17 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: *(u32 *)(r10 - 0x10) = 0x1
    2: r1 = map[counts] ll
    4: r2 = r10
    5: r2 += -0x8
    6: r3 = r10
    7: r3 += -0x10
    8: r4 = 0x0
    9: call 0x2
   10: r1 = map[counts] ll
   12: r2 = r10
   13: r2 += -0x8
   14: call 0x3
   15: w0 = 0x1
   16: exit
        ; insn 2: MapFd counts
        ; insn 10: MapFd counts
