object Nbpf.Compiler.Fixtures.MapFlags

MapFlags.Store:  ; 37 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x5
    5: r3 = r2
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r4 = r3
    8: r4 += 0x2
    9: if r4 <= r1 goto +0x2
   10: w0 = 0x2
   11: exit
   12: w1 = *(u8 *)(r3 + 0x1)
   13: w1 = w1
   14: *(u64 *)(r10 - 0x8) = r1
   15: w1 = *(u8 *)(r2 + 0x0)
   16: if w1 == 0x1 goto +0x7
   17: w1 = *(u8 *)(r2 + 0x0)
   18: if w1 == 0x2 goto +0x2
   19: r1 = 0x0
   20: goto +0x5
   21: r2 = 0x2
   22: r1 = r2
   23: goto +0x2
   24: r2 = 0x1
   25: r1 = r2
   26: *(u32 *)(r10 - 0x10) = 0x7
   27: r4 = r1
   28: r1 = map[table] ll
   30: r2 = r10
   31: r2 += -0x10
   32: r3 = r10
   33: r3 += -0x8
   34: call 0x2
   35: w0 = 0x1
   36: exit
        ; insn 28: MapFd table

MapFlags.Emit:  ; 36 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u8 *)(r2 + 0x0)
    8: *(u32 *)(r10 - 0x8) = w1
    9: w1 = *(u8 *)(r2 + 0x0)
   10: if w1 == 0x1 goto +0xc
   11: w1 = *(u8 *)(r2 + 0x0)
   12: if w1 == 0x2 goto +0x7
   13: w1 = *(u8 *)(r2 + 0x0)
   14: if w1 == 0x3 goto +0x2
   15: r1 = 0x0
   16: goto +0x8
   17: r2 = 0x8000
   18: r1 = r2
   19: goto +0x5
   20: r2 = 0x2
   21: r1 = r2
   22: goto +0x2
   23: r2 = 0x1
   24: r1 = r2
   25: r4 = r1
   26: r1 = map[events] ll
   28: r2 = r10
   29: r2 += -0x8
   30: r3 = 0x4
   31: call 0x82
   32: r1 = r0
   33: if r1 == 0x0 goto +0x0
   34: w0 = 0x1
   35: exit
        ; insn 26: MapFd events
