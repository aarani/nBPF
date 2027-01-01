object Nbpf.Compiler.Fixtures.MapFlags

MapFlags.Store:  ; 32 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r3 = r2
    7: r3 += 0x2
    8: if r3 <= r1 goto +0x2
    9: w0 = 0x2
   10: exit
   11: w1 = *(u8 *)(r2 + 0x1)
   12: *(u64 *)(r10 - 0x8) = r1
   13: w1 = *(u8 *)(r2 + 0x0)
   14: if w1 == 0x1 goto +0x6
   15: w1 = *(u8 *)(r2 + 0x0)
   16: if w1 == 0x2 goto +0x2
   17: r4 = 0x0
   18: goto +0x3
   19: r4 = 0x2
   20: goto +0x1
   21: r4 = 0x1
   22: *(u32 *)(r10 - 0x10) = 0x7
   23: r1 = map[table] ll
   25: r2 = r10
   26: r2 += -0x10
   27: r3 = r10
   28: r3 += -0x8
   29: call 0x2
   30: w0 = 0x1
   31: exit
        ; insn 23: MapFd table

MapFlags.Emit:  ; 30 slots, stack 8 bytes (0 spilled)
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
   10: if w1 == 0x1 goto +0xa
   11: w1 = *(u8 *)(r2 + 0x0)
   12: if w1 == 0x2 goto +0x6
   13: w1 = *(u8 *)(r2 + 0x0)
   14: if w1 == 0x3 goto +0x2
   15: r4 = 0x0
   16: goto +0x5
   17: r4 = 0x8000
   18: goto +0x3
   19: r4 = 0x2
   20: goto +0x1
   21: r4 = 0x1
   22: r1 = map[events] ll
   24: r2 = r10
   25: r2 += -0x8
   26: r3 = 0x4
   27: call 0x82
   28: w0 = 0x1
   29: exit
        ; insn 22: MapFd events
