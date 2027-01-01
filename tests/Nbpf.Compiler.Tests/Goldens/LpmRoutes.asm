object Nbpf.Compiler.Fixtures.LpmRoutes

LpmRoutes.Route:  ; 38 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x1b
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: *(u32 *)(r10 - 0x8) = 0x20
   11: w1 = *(u32 *)(r6 + 0x0)
   12: w2 = *(u32 *)(r6 + 0x4)
   13: r3 = r1
   14: r3 += 0x22
   15: if r3 <= r2 goto +0x2
   16: w2 = 0x0
   17: goto +0x3
   18: w1 = *(u32 *)(r1 + 0x1e)
   19: *(u32 *)(r10 - 0x4) = w1
   20: w2 = 0x1
   21: if w2 != 0x0 goto +0x2
   22: w0 = 0x2
   23: exit
   24: r1 = map[routes] ll
   26: r2 = r10
   27: r2 += -0x8
   28: call 0x1
   29: if r0 == 0x0 goto +0x2
   30: w1 = *(u32 *)(r0 + 0x0)
   31: goto +0x1
   32: w1 = 0xffff
   33: *(u32 *)(r7 + 0x0) = w1
   34: w0 = 0x1
   35: exit
   36: w0 = 0x0
   37: exit
        ; insn 2: MapFd routed
        ; insn 24: MapFd routes

LpmRoutes.Add:  ; 35 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x10
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r4 = r2
    7: r4 += 0x2
    8: if r4 > r1 goto +0xc
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: w1 = *(u8 *)(r2 + 0x0)
   11: *(u32 *)(r10 - 0x8) = w1
   12: r1 = r2
   13: r1 += 0x22
   14: if r1 <= r3 goto +0x2
   15: w1 = 0x0
   16: goto +0x3
   17: w3 = *(u32 *)(r2 + 0x1e)
   18: *(u32 *)(r10 - 0x4) = w3
   19: w1 = 0x1
   20: if w1 != 0x0 goto +0x2
   21: w0 = 0x2
   22: exit
   23: w1 = *(u8 *)(r2 + 0x1)
   24: *(u32 *)(r10 - 0x10) = w1
   25: r1 = map[routes] ll
   27: r2 = r10
   28: r2 += -0x8
   29: r3 = r10
   30: r3 += -0x10
   31: r4 = 0x0
   32: call 0x2
   33: w0 = 0x1
   34: exit
        ; insn 25: MapFd routes

LpmRoutes.Remove:  ; 26 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 > r1 goto +0xc
    5: *(u64 *)(r10 - 0x8) = 0x0
    6: w3 = *(u8 *)(r2 + 0x0)
    7: *(u32 *)(r10 - 0x8) = w3
    8: r3 = r2
    9: r3 += 0x22
   10: if r3 <= r1 goto +0x2
   11: w1 = 0x0
   12: goto +0x3
   13: w2 = *(u32 *)(r2 + 0x1e)
   14: *(u32 *)(r10 - 0x4) = w2
   15: w1 = 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x2
   18: exit
   19: r1 = map[routes] ll
   21: r2 = r10
   22: r2 += -0x8
   23: call 0x3
   24: w0 = 0x1
   25: exit
        ; insn 19: MapFd routes
