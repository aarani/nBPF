object Nbpf.Compiler.Fixtures.MapFlags

MapFlags.Store:  ; 47 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x26
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
    8: w1 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r3 = r2
   11: r3 += 0x1
   12: if r3 > r1 goto +0x20
   13: w1 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w1
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: w1 = *(u8 *)(r10 - 0x10)
   19: w1 = w1
   20: *(u64 *)(r10 - 0x18) = r1
   21: w1 = *(u8 *)(r10 - 0x8)
   22: if w1 == 0x1 goto +0x7
   23: w1 = *(u8 *)(r10 - 0x8)
   24: if w1 == 0x2 goto +0x2
   25: r1 = 0x0
   26: goto +0x5
   27: r2 = 0x2
   28: r1 = r2
   29: goto +0x2
   30: r2 = 0x1
   31: r1 = r2
   32: *(u32 *)(r10 - 0x20) = 0x7
   33: r4 = r1
   34: r1 = map[table] ll
   36: r2 = r10
   37: r2 += -0x20
   38: r3 = r10
   39: r3 += -0x18
   40: call 0x2
   41: w0 = 0x1
   42: exit
   43: *(u8 *)(r10 - 0x8) = 0x0
   44: goto -0x1d
   45: *(u8 *)(r10 - 0x10) = 0x0
   46: goto -0x1f
        ; insn 34: MapFd table

MapFlags.Emit:  ; 41 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 > r1 goto +0x22
    5: w1 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w1
    7: goto +0x2
    8: w0 = 0x2
    9: exit
   10: w1 = *(u8 *)(r10 - 0x8)
   11: *(u32 *)(r10 - 0x10) = w1
   12: w1 = *(u8 *)(r10 - 0x8)
   13: if w1 == 0x1 goto +0xc
   14: w1 = *(u8 *)(r10 - 0x8)
   15: if w1 == 0x2 goto +0x7
   16: w1 = *(u8 *)(r10 - 0x8)
   17: if w1 == 0x3 goto +0x2
   18: r1 = 0x0
   19: goto +0x8
   20: r2 = 0x8000
   21: r1 = r2
   22: goto +0x5
   23: r2 = 0x2
   24: r1 = r2
   25: goto +0x2
   26: r2 = 0x1
   27: r1 = r2
   28: r4 = r1
   29: r1 = map[events] ll
   31: r2 = r10
   32: r2 += -0x10
   33: r3 = 0x4
   34: call 0x82
   35: r1 = r0
   36: if r1 == 0x0 goto +0x0
   37: w0 = 0x1
   38: exit
   39: *(u8 *)(r10 - 0x8) = 0x0
   40: goto -0x21
        ; insn 29: MapFd events
