object Nbpf.Compiler.Fixtures.MapResults

MapResults.Insert:  ; 45 slots, stack 24 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0x5
    5: r7 = r6
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r2 = r7
    8: r2 += 0x2
    9: if r2 <= r1 goto +0x2
   10: w0 = 0x2
   11: exit
   12: *(u32 *)(r10 - 0x18) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x18
   17: call 0x1
   18: r8 = r0
   19: if r8 == 0x0 goto +0x17
   20: *(u32 *)(r8 + 0x0) = 0x1
   21: w1 = *(u8 *)(r6 + 0x0)
   22: *(u32 *)(r10 - 0x8) = w1
   23: *(u32 *)(r10 - 0x10) = 0x1
   24: w1 = *(u8 *)(r7 + 0x1)
   25: if w1 == 0x1 goto +0x2
   26: r1 = 0x0
   27: goto +0x2
   28: r2 = 0x1
   29: r1 = r2
   30: r4 = r1
   31: r1 = map[counts] ll
   33: r2 = r10
   34: r2 += -0x8
   35: r3 = r10
   36: r3 += -0x10
   37: call 0x2
   38: r1 = r0
   39: if w1 == 0x0 goto +0x1
   40: *(u32 *)(r8 + 0x0) = 0x0
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 13: MapFd seen
        ; insn 31: MapFd counts

MapResults.Remove:  ; 34 slots, stack 16 bytes (0 spilled)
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
   14: if r7 == 0x0 goto +0x11
   15: w1 = *(u8 *)(r6 + 0x0)
   16: *(u32 *)(r10 - 0x8) = w1
   17: r1 = map[counts] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x3
   22: r1 = r0
   23: w2 = 0x1
   24: if w1 == 0x0 goto +0x1
   25: w2 = 0x0
   26: w1 = 0x1
   27: if w2 > 0x0 goto +0x1
   28: w1 = 0x0
   29: *(u32 *)(r7 + 0x0) = w1
   30: w0 = 0x1
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 8: MapFd seen
        ; insn 17: MapFd counts

MapResults.Forget:  ; 18 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: *(u32 *)(r10 - 0x10) = 0x1
    2: r1 = 0x0
    3: r4 = r1
    4: r1 = map[counts] ll
    6: r2 = r10
    7: r2 += -0x8
    8: r3 = r10
    9: r3 += -0x10
   10: call 0x2
   11: r1 = map[counts] ll
   13: r2 = r10
   14: r2 += -0x8
   15: call 0x3
   16: w0 = 0x1
   17: exit
        ; insn 4: MapFd counts
        ; insn 11: MapFd counts
