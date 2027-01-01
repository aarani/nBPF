object Nbpf.Compiler.Fixtures.MapFlags

MapFlags.Store:  ; 31 slots, stack 16 bytes (0 spilled)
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
   14: if w1 == 0x1 goto +0x5
   15: if w1 == 0x2 goto +0x2
   16: r4 = 0x0
   17: goto +0x3
   18: r4 = 0x2
   19: goto +0x1
   20: r4 = 0x1
   21: *(u32 *)(r10 - 0x10) = 0x7
   22: r1 = map[table] ll
   24: r2 = r10
   25: r2 += -0x10
   26: r3 = r10
   27: r3 += -0x8
   28: call 0x2
   29: w0 = 0x1
   30: exit
        ; insn 22: MapFd table

MapFlags.Emit:  ; 28 slots, stack 8 bytes (0 spilled)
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
   10: if w1 == 0x1 goto +0x8
   11: if w1 == 0x2 goto +0x5
   12: if w1 == 0x3 goto +0x2
   13: r4 = 0x0
   14: goto +0x5
   15: r4 = 0x8000
   16: goto +0x3
   17: r4 = 0x2
   18: goto +0x1
   19: r4 = 0x1
   20: r1 = map[events] ll
   22: r2 = r10
   23: r2 += -0x8
   24: r3 = 0x4
   25: call 0x82
   26: w0 = 0x1
   27: exit
        ; insn 20: MapFd events
