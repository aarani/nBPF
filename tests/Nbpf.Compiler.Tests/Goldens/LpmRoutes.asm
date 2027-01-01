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

LpmRoutes.Add:  ; 34 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x5
    5: r6 = r2
    6: w3 = *(u32 *)(r1 + 0x4)
    7: r4 = r6
    8: r4 += 0x2
    9: if r4 <= r3 goto +0x2
   10: w0 = 0x2
   11: exit
   12: *(u64 *)(r10 - 0x8) = 0x0
   13: w2 = *(u8 *)(r2 + 0x0)
   14: r3 = r10
   15: r3 += -0x8
   16: call LpmRoutes.KeyOf
   17: r1 = r0
   18: if w1 != 0x0 goto +0x2
   19: w0 = 0x2
   20: exit
   21: w1 = *(u8 *)(r6 + 0x1)
   22: *(u32 *)(r10 - 0x10) = w1
   23: r1 = 0x0
   24: r4 = r1
   25: r1 = map[routes] ll
   27: r2 = r10
   28: r2 += -0x8
   29: r3 = r10
   30: r3 += -0x10
   31: call 0x2
   32: w0 = 0x1
   33: exit
        ; insn 16: Call LpmRoutes.KeyOf
        ; insn 25: MapFd routes

LpmRoutes.Remove:  ; 23 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 <= r3 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u8 *)(r2 + 0x0)
    9: r3 = r10
   10: r3 += -0x8
   11: call LpmRoutes.KeyOf
   12: r1 = r0
   13: if w1 != 0x0 goto +0x2
   14: w0 = 0x2
   15: exit
   16: r1 = map[routes] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x3
   21: w0 = 0x1
   22: exit
        ; insn 11: Call LpmRoutes.KeyOf
        ; insn 16: MapFd routes

LpmRoutes.KeyOf:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: *(u32 *)(r3 + 0x0) = w1
    4: w1 = *(u32 *)(r2 + 0x0)
    5: w2 = *(u32 *)(r2 + 0x4)
    6: r4 = r1
    7: r4 += 0x22
    8: if r4 <= r2 goto +0x2
    9: w0 = 0x0
   10: exit
   11: w1 = *(u32 *)(r1 + 0x1e)
   12: *(u32 *)(r3 + 0x4) = w1
   13: w0 = 0x1
   14: exit
