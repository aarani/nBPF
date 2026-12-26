object Nbpf.Compiler.Fixtures.MapResults

MapResults.Insert:  ; 55 slots, stack 40 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x2e
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
    8: w1 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r3 = r2
   11: r3 += 0x1
   12: if r3 > r1 goto +0x28
   13: w1 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w1
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: *(u32 *)(r10 - 0x28) = 0x0
   19: r1 = map[seen] ll
   21: r2 = r10
   22: r2 += -0x28
   23: call 0x1
   24: r6 = r0
   25: if r6 == 0x0 goto +0x17
   26: *(u32 *)(r6 + 0x0) = 0x1
   27: w1 = *(u8 *)(r10 - 0x8)
   28: *(u32 *)(r10 - 0x18) = w1
   29: *(u32 *)(r10 - 0x20) = 0x1
   30: w1 = *(u8 *)(r10 - 0x10)
   31: if w1 == 0x1 goto +0x2
   32: r1 = 0x0
   33: goto +0x2
   34: r2 = 0x1
   35: r1 = r2
   36: r4 = r1
   37: r1 = map[counts] ll
   39: r2 = r10
   40: r2 += -0x18
   41: r3 = r10
   42: r3 += -0x20
   43: call 0x2
   44: r1 = r0
   45: if w1 == 0x0 goto +0x1
   46: *(u32 *)(r6 + 0x0) = 0x0
   47: w0 = 0x1
   48: exit
   49: w0 = 0x0
   50: exit
   51: *(u8 *)(r10 - 0x8) = 0x0
   52: goto -0x25
   53: *(u8 *)(r10 - 0x10) = 0x0
   54: goto -0x27
        ; insn 19: MapFd seen
        ; insn 37: MapFd counts

MapResults.Remove:  ; 39 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 > r1 goto +0x20
    5: w1 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w1
    7: goto +0x2
    8: w0 = 0x2
    9: exit
   10: *(u32 *)(r10 - 0x18) = 0x0
   11: r1 = map[seen] ll
   13: r2 = r10
   14: r2 += -0x18
   15: call 0x1
   16: r6 = r0
   17: if r6 == 0x0 goto +0x11
   18: w1 = *(u8 *)(r10 - 0x8)
   19: *(u32 *)(r10 - 0x10) = w1
   20: r1 = map[counts] ll
   22: r2 = r10
   23: r2 += -0x10
   24: call 0x3
   25: r1 = r0
   26: w2 = 0x1
   27: if w1 == 0x0 goto +0x1
   28: w2 = 0x0
   29: w1 = 0x1
   30: if w2 > 0x0 goto +0x1
   31: w1 = 0x0
   32: *(u32 *)(r6 + 0x0) = w1
   33: w0 = 0x1
   34: exit
   35: w0 = 0x0
   36: exit
   37: *(u8 *)(r10 - 0x8) = 0x0
   38: goto -0x1f
        ; insn 11: MapFd seen
        ; insn 20: MapFd counts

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
