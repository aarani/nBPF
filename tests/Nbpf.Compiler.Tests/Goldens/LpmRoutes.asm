object Nbpf.Compiler.Fixtures.LpmRoutes

LpmRoutes.Route:  ; 32 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x15
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: r1 = r6
   11: r2 = 0x20
   12: r3 = r10
   13: r3 += -0x8
   14: call LpmRoutes.KeyOf
   15: if w0 != 0x0 goto +0x2
   16: w0 = 0x2
   17: exit
   18: r1 = map[routes] ll
   20: r2 = r10
   21: r2 += -0x8
   22: call 0x1
   23: if r0 == 0x0 goto +0x2
   24: w1 = *(u32 *)(r0 + 0x0)
   25: goto +0x1
   26: w1 = 0xffff
   27: *(u32 *)(r7 + 0x0) = w1
   28: w0 = 0x1
   29: exit
   30: w0 = 0x0
   31: exit
        ; insn 2: MapFd routed
        ; insn 14: Call LpmRoutes.KeyOf
        ; insn 18: MapFd routes

LpmRoutes.Add:  ; 29 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0xa
    5: w2 = *(u32 *)(r1 + 0x4)
    6: r3 = r6
    7: r3 += 0x2
    8: if r3 > r2 goto +0x6
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: w2 = *(u8 *)(r6 + 0x0)
   11: r3 = r10
   12: r3 += -0x8
   13: call LpmRoutes.KeyOf
   14: if w0 != 0x0 goto +0x2
   15: w0 = 0x2
   16: exit
   17: w1 = *(u8 *)(r6 + 0x1)
   18: *(u32 *)(r10 - 0x10) = w1
   19: r1 = map[routes] ll
   21: r2 = r10
   22: r2 += -0x8
   23: r3 = r10
   24: r3 += -0x10
   25: r4 = 0x0
   26: call 0x2
   27: w0 = 0x1
   28: exit
        ; insn 13: Call LpmRoutes.KeyOf
        ; insn 19: MapFd routes

LpmRoutes.Remove:  ; 20 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x6
    5: *(u64 *)(r10 - 0x8) = 0x0
    6: w2 = *(u8 *)(r2 + 0x0)
    7: r3 = r10
    8: r3 += -0x8
    9: call LpmRoutes.KeyOf
   10: if w0 != 0x0 goto +0x2
   11: w0 = 0x2
   12: exit
   13: r1 = map[routes] ll
   15: r2 = r10
   16: r2 += -0x8
   17: call 0x3
   18: w0 = 0x1
   19: exit
        ; insn 9: Call LpmRoutes.KeyOf
        ; insn 13: MapFd routes

LpmRoutes.KeyOf:  ; 12 slots, stack 0 bytes (0 spilled)
    0: *(u32 *)(r3 + 0x0) = w2
    1: w2 = *(u32 *)(r1 + 0x0)
    2: w1 = *(u32 *)(r1 + 0x4)
    3: r4 = r2
    4: r4 += 0x22
    5: if r4 <= r1 goto +0x2
    6: w0 = 0x0
    7: exit
    8: w1 = *(u32 *)(r2 + 0x1e)
    9: *(u32 *)(r3 + 0x4) = w1
   10: w0 = 0x1
   11: exit
