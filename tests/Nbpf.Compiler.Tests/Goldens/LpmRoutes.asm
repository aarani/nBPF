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

LpmRoutes.Add:  ; 37 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x12
    5: w3 = *(u32 *)(r1 + 0x4)
    6: r4 = r2
    7: r4 += 0x2
    8: if r4 > r3 goto +0xe
    9: *(u64 *)(r10 - 0x8) = 0x0
   10: w3 = *(u8 *)(r2 + 0x0)
   11: *(u32 *)(r10 - 0x8) = w3
   12: w3 = *(u32 *)(r1 + 0x0)
   13: w1 = *(u32 *)(r1 + 0x4)
   14: r4 = r3
   15: r4 += 0x22
   16: if r4 <= r1 goto +0x2
   17: w1 = 0x0
   18: goto +0x3
   19: w3 = *(u32 *)(r3 + 0x1e)
   20: *(u32 *)(r10 - 0x4) = w3
   21: w1 = 0x1
   22: if w1 != 0x0 goto +0x2
   23: w0 = 0x2
   24: exit
   25: w1 = *(u8 *)(r2 + 0x1)
   26: *(u32 *)(r10 - 0x10) = w1
   27: r1 = map[routes] ll
   29: r2 = r10
   30: r2 += -0x8
   31: r3 = r10
   32: r3 += -0x10
   33: r4 = 0x0
   34: call 0x2
   35: w0 = 0x1
   36: exit
        ; insn 27: MapFd routes

LpmRoutes.Remove:  ; 28 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0xe
    5: *(u64 *)(r10 - 0x8) = 0x0
    6: w2 = *(u8 *)(r2 + 0x0)
    7: *(u32 *)(r10 - 0x8) = w2
    8: w2 = *(u32 *)(r1 + 0x0)
    9: w1 = *(u32 *)(r1 + 0x4)
   10: r3 = r2
   11: r3 += 0x22
   12: if r3 <= r1 goto +0x2
   13: w1 = 0x0
   14: goto +0x3
   15: w2 = *(u32 *)(r2 + 0x1e)
   16: *(u32 *)(r10 - 0x4) = w2
   17: w1 = 0x1
   18: if w1 != 0x0 goto +0x2
   19: w0 = 0x2
   20: exit
   21: r1 = map[routes] ll
   23: r2 = r10
   24: r2 += -0x8
   25: call 0x3
   26: w0 = 0x1
   27: exit
        ; insn 21: MapFd routes
