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

WideKeys.Add:  ; 51 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x20
    5: w3 = *(u32 *)(r1 + 0x4)
    6: r4 = r2
    7: r4 += 0x2
    8: if r4 > r3 goto +0x1c
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: w3 = *(u8 *)(r2 + 0x0)
   13: w4 = *(u32 *)(r1 + 0x0)
   14: w5 = *(u32 *)(r1 + 0x4)
   15: r0 = r4
   16: r0 += 0x2e
   17: if r0 > r5 goto +0x4
   18: w1 = *(u32 *)(r1 + 0x4)
   19: r5 = r4
   20: r5 += 0x36
   21: if r5 <= r1 goto +0x2
   22: w1 = 0x0
   23: goto +0xc
   24: *(u32 *)(r10 - 0x18) = w3
   25: r3 = *(u64 *)(r4 + 0x26)
   26: r5 = r3
   27: r5 >>= 0x20
   28: *(u32 *)(r10 - 0x14) = w3
   29: *(u32 *)(r10 - 0x10) = w5
   30: r3 = *(u64 *)(r4 + 0x2e)
   31: r4 = r3
   32: r4 >>= 0x20
   33: *(u32 *)(r10 - 0xc) = w3
   34: *(u32 *)(r10 - 0x8) = w4
   35: w1 = 0x1
   36: if w1 != 0x0 goto +0x2
   37: w0 = 0x2
   38: exit
   39: w1 = *(u8 *)(r2 + 0x1)
   40: *(u32 *)(r10 - 0x20) = w1
   41: r1 = map[routes] ll
   43: r2 = r10
   44: r2 += -0x18
   45: r3 = r10
   46: r3 += -0x20
   47: r4 = 0x0
   48: call 0x2
   49: w0 = 0x1
   50: exit
        ; insn 41: MapFd routes

WideKeys.Remove:  ; 42 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x1c
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: w2 = *(u8 *)(r2 + 0x0)
    9: w3 = *(u32 *)(r1 + 0x0)
   10: w4 = *(u32 *)(r1 + 0x4)
   11: r5 = r3
   12: r5 += 0x2e
   13: if r5 > r4 goto +0x4
   14: w1 = *(u32 *)(r1 + 0x4)
   15: r4 = r3
   16: r4 += 0x36
   17: if r4 <= r1 goto +0x2
   18: w1 = 0x0
   19: goto +0xc
   20: *(u32 *)(r10 - 0x18) = w2
   21: r2 = *(u64 *)(r3 + 0x26)
   22: r4 = r2
   23: r4 >>= 0x20
   24: *(u32 *)(r10 - 0x14) = w2
   25: *(u32 *)(r10 - 0x10) = w4
   26: r2 = *(u64 *)(r3 + 0x2e)
   27: r3 = r2
   28: r3 >>= 0x20
   29: *(u32 *)(r10 - 0xc) = w2
   30: *(u32 *)(r10 - 0x8) = w3
   31: w1 = 0x1
   32: if w1 != 0x0 goto +0x2
   33: w0 = 0x2
   34: exit
   35: r1 = map[routes] ll
   37: r2 = r10
   38: r2 += -0x18
   39: call 0x3
   40: w0 = 0x1
   41: exit
        ; insn 35: MapFd routes
