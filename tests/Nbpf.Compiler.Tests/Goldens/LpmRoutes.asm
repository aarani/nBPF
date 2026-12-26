object Nbpf.Compiler.Fixtures.LpmRoutes

LpmRoutes.Route:  ; 35 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x18
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: r1 = r6
   11: r2 = 0x20
   12: r3 = r10
   13: r3 += -0x8
   14: call LpmRoutes.KeyOf
   15: r1 = r0
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x2
   18: exit
   19: r1 = map[routes] ll
   21: r2 = r10
   22: r2 += -0x8
   23: call 0x1
   24: r1 = r0
   25: if r1 == 0x0 goto +0x2
   26: w1 = *(u32 *)(r1 + 0x0)
   27: goto +0x2
   28: w2 = 0xffff
   29: r1 = r2
   30: *(u32 *)(r7 + 0x0) = w1
   31: w0 = 0x1
   32: exit
   33: w0 = 0x0
   34: exit
        ; insn 2: MapFd routed
        ; insn 14: Call LpmRoutes.KeyOf
        ; insn 19: MapFd routes

LpmRoutes.Add:  ; 44 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x23
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
    8: w3 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r4 = r2
   11: r4 += 0x1
   12: if r4 > r3 goto +0x1d
   13: w2 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w2
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: *(u64 *)(r10 - 0x18) = 0x0
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = r10
   21: r3 += -0x18
   22: call LpmRoutes.KeyOf
   23: r1 = r0
   24: if w1 != 0x0 goto +0x2
   25: w0 = 0x2
   26: exit
   27: w1 = *(u8 *)(r10 - 0x10)
   28: *(u32 *)(r10 - 0x20) = w1
   29: r1 = 0x0
   30: r4 = r1
   31: r1 = map[routes] ll
   33: r2 = r10
   34: r2 += -0x18
   35: r3 = r10
   36: r3 += -0x20
   37: call 0x2
   38: w0 = 0x1
   39: exit
   40: *(u8 *)(r10 - 0x8) = 0x0
   41: goto -0x1a
   42: *(u8 *)(r10 - 0x10) = 0x0
   43: goto -0x1c
        ; insn 22: Call LpmRoutes.KeyOf
        ; insn 31: MapFd routes

LpmRoutes.Remove:  ; 28 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x15
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: goto +0x2
    8: w0 = 0x2
    9: exit
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: w2 = *(u8 *)(r10 - 0x8)
   12: r3 = r10
   13: r3 += -0x10
   14: call LpmRoutes.KeyOf
   15: r1 = r0
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x2
   18: exit
   19: r1 = map[routes] ll
   21: r2 = r10
   22: r2 += -0x10
   23: call 0x3
   24: w0 = 0x1
   25: exit
   26: *(u8 *)(r10 - 0x8) = 0x0
   27: goto -0x14
        ; insn 14: Call LpmRoutes.KeyOf
        ; insn 19: MapFd routes

LpmRoutes.KeyOf:  ; 21 slots, stack 8 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: *(u32 *)(r3 + 0x0) = w1
    4: w1 = *(u32 *)(r2 + 0x0)
    5: w2 = *(u32 *)(r2 + 0x4)
    6: r1 += 0x1e
    7: r4 = r1
    8: r4 += 0x4
    9: if r4 > r2 goto +0x9
   10: w1 = *(u32 *)(r1 + 0x0)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x0
   14: exit
   15: w1 = *(u32 *)(r10 - 0x8)
   16: *(u32 *)(r3 + 0x4) = w1
   17: w0 = 0x1
   18: exit
   19: *(u32 *)(r10 - 0x8) = 0x0
   20: goto -0x8
