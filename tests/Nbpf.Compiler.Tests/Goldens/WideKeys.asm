object Nbpf.Compiler.Fixtures.WideKeys

WideKeys.Count:  ; 60 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: w2 = *(u32 *)(r1 + 0x0)
    3: w3 = *(u32 *)(r1 + 0x4)
    4: r4 = r2
    5: r4 += 0x4
    6: if r4 > r3 goto +0x13
    7: w3 = *(u32 *)(r1 + 0x4)
    8: r4 = r2
    9: r4 += 0x8
   10: if r4 > r3 goto +0xf
   11: r3 = r2
   12: w4 = *(u32 *)(r1 + 0x4)
   13: r5 = r3
   14: r5 += 0xa
   15: if r5 > r4 goto +0xa
   16: r4 = r2
   17: w5 = *(u32 *)(r1 + 0x4)
   18: r0 = r4
   19: r0 += 0xc
   20: if r0 > r5 goto +0x5
   21: r5 = r2
   22: w1 = *(u32 *)(r1 + 0x4)
   23: r0 = r5
   24: r0 += 0xd
   25: if r0 <= r1 goto +0x2
   26: w1 = 0x0
   27: goto +0xb
   28: w0 = *(u32 *)(r2 + 0x0)
   29: *(u32 *)(r10 - 0x10) = w0
   30: w2 = *(u32 *)(r2 + 0x4)
   31: *(u32 *)(r10 - 0xc) = w2
   32: w2 = *(u16 *)(r3 + 0x8)
   33: *(u16 *)(r10 - 0x8) = w2
   34: w2 = *(u16 *)(r4 + 0xa)
   35: *(u16 *)(r10 - 0x6) = w2
   36: w2 = *(u8 *)(r5 + 0xc)
   37: *(u8 *)(r10 - 0x4) = w2
   38: w1 = 0x1
   39: if w1 == 0x0 goto +0x12
   40: r1 = map[flows] ll
   42: r2 = r10
   43: r2 += -0x10
   44: call 0x1
   45: if r0 == 0x0 goto +0x3
   46: r1 = 0x1
   47: lock *(u64 *)(r0 + 0x0) += r1
   48: goto +0x9
   49: *(u64 *)(r10 - 0x18) = 0x1
   50: r1 = map[flows] ll
   52: r2 = r10
   53: r2 += -0x10
   54: r3 = r10
   55: r3 += -0x18
   56: r4 = 0x1
   57: call 0x2
   58: w0 = 0x2
   59: exit
        ; insn 40: MapFd flows
        ; insn 50: MapFd flows

WideKeys.Forget:  ; 48 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: w2 = *(u32 *)(r1 + 0x0)
    3: w3 = *(u32 *)(r1 + 0x4)
    4: r4 = r2
    5: r4 += 0x4
    6: if r4 > r3 goto +0x13
    7: w3 = *(u32 *)(r1 + 0x4)
    8: r4 = r2
    9: r4 += 0x8
   10: if r4 > r3 goto +0xf
   11: r3 = r2
   12: w4 = *(u32 *)(r1 + 0x4)
   13: r5 = r3
   14: r5 += 0xa
   15: if r5 > r4 goto +0xa
   16: r4 = r2
   17: w5 = *(u32 *)(r1 + 0x4)
   18: r0 = r4
   19: r0 += 0xc
   20: if r0 > r5 goto +0x5
   21: r5 = r2
   22: w1 = *(u32 *)(r1 + 0x4)
   23: r0 = r5
   24: r0 += 0xd
   25: if r0 <= r1 goto +0x2
   26: w1 = 0x0
   27: goto +0xb
   28: w0 = *(u32 *)(r2 + 0x0)
   29: *(u32 *)(r10 - 0x10) = w0
   30: w2 = *(u32 *)(r2 + 0x4)
   31: *(u32 *)(r10 - 0xc) = w2
   32: w2 = *(u16 *)(r3 + 0x8)
   33: *(u16 *)(r10 - 0x8) = w2
   34: w2 = *(u16 *)(r4 + 0xa)
   35: *(u16 *)(r10 - 0x6) = w2
   36: w2 = *(u8 *)(r5 + 0xc)
   37: *(u8 *)(r10 - 0x4) = w2
   38: w1 = 0x1
   39: if w1 != 0x0 goto +0x2
   40: w0 = 0x2
   41: exit
   42: r1 = map[flows] ll
   44: r2 = r10
   45: r2 += -0x10
   46: call 0x3
   47: goto -0x8
        ; insn 42: MapFd flows

WideKeys.Route:  ; 52 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x20) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x20
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x29
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: w1 = *(u32 *)(r6 + 0x0)
   13: w2 = *(u32 *)(r6 + 0x4)
   14: r3 = r1
   15: r3 += 0x2e
   16: if r3 > r2 goto +0x4
   17: w2 = *(u32 *)(r6 + 0x4)
   18: r3 = r1
   19: r3 += 0x36
   20: if r3 <= r2 goto +0x2
   21: w2 = 0x0
   22: goto +0xc
   23: *(u32 *)(r10 - 0x18) = 0x80
   24: r3 = *(u64 *)(r1 + 0x26)
   25: r4 = r3
   26: r4 >>= 0x20
   27: *(u32 *)(r10 - 0x14) = w3
   28: *(u32 *)(r10 - 0x10) = w4
   29: r1 = *(u64 *)(r1 + 0x2e)
   30: r3 = r1
   31: r3 >>= 0x20
   32: *(u32 *)(r10 - 0xc) = w1
   33: *(u32 *)(r10 - 0x8) = w3
   34: w2 = 0x1
   35: if w2 != 0x0 goto +0x2
   36: w0 = 0x2
   37: exit
   38: r1 = map[routes] ll
   40: r2 = r10
   41: r2 += -0x18
   42: call 0x1
   43: if r0 == 0x0 goto +0x2
   44: w1 = *(u32 *)(r0 + 0x0)
   45: goto +0x1
   46: w1 = 0xffff
   47: *(u32 *)(r7 + 0x0) = w1
   48: w0 = 0x1
   49: exit
   50: w0 = 0x0
   51: exit
        ; insn 2: MapFd routed
        ; insn 38: MapFd routes

WideKeys.Add:  ; 50 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x1f
    5: w4 = *(u32 *)(r1 + 0x4)
    6: r5 = r2
    7: r5 += 0x2
    8: if r5 > r4 goto +0x1b
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: w4 = *(u8 *)(r2 + 0x0)
   13: r5 = r2
   14: r5 += 0x2e
   15: if r5 > r3 goto +0x5
   16: r3 = r2
   17: w1 = *(u32 *)(r1 + 0x4)
   18: r5 = r3
   19: r5 += 0x36
   20: if r5 <= r1 goto +0x2
   21: w1 = 0x0
   22: goto +0xc
   23: *(u32 *)(r10 - 0x18) = w4
   24: r4 = *(u64 *)(r2 + 0x26)
   25: r5 = r4
   26: r5 >>= 0x20
   27: *(u32 *)(r10 - 0x14) = w4
   28: *(u32 *)(r10 - 0x10) = w5
   29: r3 = *(u64 *)(r3 + 0x2e)
   30: r4 = r3
   31: r4 >>= 0x20
   32: *(u32 *)(r10 - 0xc) = w3
   33: *(u32 *)(r10 - 0x8) = w4
   34: w1 = 0x1
   35: if w1 != 0x0 goto +0x2
   36: w0 = 0x2
   37: exit
   38: w1 = *(u8 *)(r2 + 0x1)
   39: *(u32 *)(r10 - 0x20) = w1
   40: r1 = map[routes] ll
   42: r2 = r10
   43: r2 += -0x18
   44: r3 = r10
   45: r3 += -0x20
   46: r4 = 0x0
   47: call 0x2
   48: w0 = 0x1
   49: exit
        ; insn 40: MapFd routes

WideKeys.Remove:  ; 40 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x1a
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: w4 = *(u8 *)(r2 + 0x0)
    9: r5 = r2
   10: r5 += 0x2e
   11: if r5 > r3 goto +0x4
   12: w1 = *(u32 *)(r1 + 0x4)
   13: r3 = r2
   14: r3 += 0x36
   15: if r3 <= r1 goto +0x2
   16: w1 = 0x0
   17: goto +0xc
   18: *(u32 *)(r10 - 0x18) = w4
   19: r3 = *(u64 *)(r2 + 0x26)
   20: r4 = r3
   21: r4 >>= 0x20
   22: *(u32 *)(r10 - 0x14) = w3
   23: *(u32 *)(r10 - 0x10) = w4
   24: r2 = *(u64 *)(r2 + 0x2e)
   25: r3 = r2
   26: r3 >>= 0x20
   27: *(u32 *)(r10 - 0xc) = w2
   28: *(u32 *)(r10 - 0x8) = w3
   29: w1 = 0x1
   30: if w1 != 0x0 goto +0x2
   31: w0 = 0x2
   32: exit
   33: r1 = map[routes] ll
   35: r2 = r10
   36: r2 += -0x18
   37: call 0x3
   38: w0 = 0x1
   39: exit
        ; insn 33: MapFd routes
