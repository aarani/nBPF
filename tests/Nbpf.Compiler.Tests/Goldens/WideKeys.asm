object Nbpf.Compiler.Fixtures.WideKeys

WideKeys.Count:  ; 32 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = r10
    3: r2 += -0x10
    4: call WideKeys.TupleOf
    5: r1 = r0
    6: if w1 != 0x0 goto +0x2
    7: w0 = 0x2
    8: exit
    9: r1 = map[flows] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: r1 = r0
   15: if r1 == 0x0 goto +0x3
   16: r2 = 0x1
   17: lock *(u64 *)(r1 + 0x0) += r2
   18: goto +0xb
   19: r1 = 0x1
   20: *(u64 *)(r10 - 0x18) = r1
   21: r1 = 0x1
   22: r4 = r1
   23: r1 = map[flows] ll
   25: r2 = r10
   26: r2 += -0x10
   27: r3 = r10
   28: r3 += -0x18
   29: call 0x2
   30: w0 = 0x2
   31: exit
        ; insn 4: Call WideKeys.TupleOf
        ; insn 9: MapFd flows
        ; insn 23: MapFd flows

WideKeys.Forget:  ; 16 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = r10
    3: r2 += -0x10
    4: call WideKeys.TupleOf
    5: r1 = r0
    6: if w1 != 0x0 goto +0x2
    7: w0 = 0x2
    8: exit
    9: r1 = map[flows] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x3
   14: w0 = 0x2
   15: exit
        ; insn 4: Call WideKeys.TupleOf
        ; insn 9: MapFd flows

WideKeys.Route:  ; 37 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x20) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x20
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x1a
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: r1 = r6
   13: r2 = 0x80
   14: r3 = r10
   15: r3 += -0x18
   16: call WideKeys.PrefixOf
   17: r1 = r0
   18: if w1 != 0x0 goto +0x2
   19: w0 = 0x2
   20: exit
   21: r1 = map[routes] ll
   23: r2 = r10
   24: r2 += -0x18
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0x2
   28: w1 = *(u32 *)(r1 + 0x0)
   29: goto +0x2
   30: w2 = 0xffff
   31: r1 = r2
   32: *(u32 *)(r7 + 0x0) = w1
   33: w0 = 0x1
   34: exit
   35: w0 = 0x0
   36: exit
        ; insn 2: MapFd routed
        ; insn 16: Call WideKeys.PrefixOf
        ; insn 21: MapFd routes

WideKeys.Add:  ; 46 slots, stack 48 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x25
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: w2 = *(u32 *)(r1 + 0x0)
    8: w3 = *(u32 *)(r1 + 0x4)
    9: r2 += 0x1
   10: r4 = r2
   11: r4 += 0x1
   12: if r4 > r3 goto +0x1f
   13: w2 = *(u8 *)(r2 + 0x0)
   14: *(u8 *)(r10 - 0x10) = w2
   15: goto +0x2
   16: w0 = 0x2
   17: exit
   18: *(u64 *)(r10 - 0x28) = 0x0
   19: *(u64 *)(r10 - 0x20) = 0x0
   20: *(u32 *)(r10 - 0x18) = 0x0
   21: w2 = *(u8 *)(r10 - 0x8)
   22: r3 = r10
   23: r3 += -0x28
   24: call WideKeys.PrefixOf
   25: r1 = r0
   26: if w1 != 0x0 goto +0x2
   27: w0 = 0x2
   28: exit
   29: w1 = *(u8 *)(r10 - 0x10)
   30: *(u32 *)(r10 - 0x30) = w1
   31: r1 = 0x0
   32: r4 = r1
   33: r1 = map[routes] ll
   35: r2 = r10
   36: r2 += -0x28
   37: r3 = r10
   38: r3 += -0x30
   39: call 0x2
   40: w0 = 0x1
   41: exit
   42: *(u8 *)(r10 - 0x8) = 0x0
   43: goto -0x1c
   44: *(u8 *)(r10 - 0x10) = 0x0
   45: goto -0x1e
        ; insn 24: Call WideKeys.PrefixOf
        ; insn 33: MapFd routes

WideKeys.Remove:  ; 30 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x17
    5: w2 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w2
    7: goto +0x2
    8: w0 = 0x2
    9: exit
   10: *(u64 *)(r10 - 0x20) = 0x0
   11: *(u64 *)(r10 - 0x18) = 0x0
   12: *(u32 *)(r10 - 0x10) = 0x0
   13: w2 = *(u8 *)(r10 - 0x8)
   14: r3 = r10
   15: r3 += -0x20
   16: call WideKeys.PrefixOf
   17: r1 = r0
   18: if w1 != 0x0 goto +0x2
   19: w0 = 0x2
   20: exit
   21: r1 = map[routes] ll
   23: r2 = r10
   24: r2 += -0x20
   25: call 0x3
   26: w0 = 0x1
   27: exit
   28: *(u8 *)(r10 - 0x8) = 0x0
   29: goto -0x16
        ; insn 16: Call WideKeys.PrefixOf
        ; insn 21: MapFd routes

WideKeys.TupleOf:  ; 64 slots, stack 40 bytes (0 spilled)
    0: w3 = *(u32 *)(r1 + 0x0)
    1: w4 = *(u32 *)(r1 + 0x4)
    2: r6 = r3
    3: r6 += 0x4
    4: if r6 > r4 goto +0x31
    5: w3 = *(u32 *)(r3 + 0x0)
    6: *(u32 *)(r10 - 0x8) = w3
    7: w3 = *(u32 *)(r1 + 0x0)
    8: w4 = *(u32 *)(r1 + 0x4)
    9: r3 += 0x4
   10: r6 = r3
   11: r6 += 0x4
   12: if r6 > r4 goto +0x2b
   13: w3 = *(u32 *)(r3 + 0x0)
   14: *(u32 *)(r10 - 0x10) = w3
   15: w3 = *(u32 *)(r1 + 0x0)
   16: w4 = *(u32 *)(r1 + 0x4)
   17: r3 += 0x8
   18: r6 = r3
   19: r6 += 0x2
   20: if r6 > r4 goto +0x25
   21: w3 = *(u16 *)(r3 + 0x0)
   22: *(u16 *)(r10 - 0x18) = w3
   23: w3 = *(u32 *)(r1 + 0x0)
   24: w4 = *(u32 *)(r1 + 0x4)
   25: r3 += 0xa
   26: r6 = r3
   27: r6 += 0x2
   28: if r6 > r4 goto +0x1f
   29: w3 = *(u16 *)(r3 + 0x0)
   30: *(u16 *)(r10 - 0x20) = w3
   31: w3 = *(u32 *)(r1 + 0x0)
   32: w1 = *(u32 *)(r1 + 0x4)
   33: r3 += 0xc
   34: r4 = r3
   35: r4 += 0x1
   36: if r4 > r1 goto +0x19
   37: w1 = *(u8 *)(r3 + 0x0)
   38: *(u8 *)(r10 - 0x28) = w1
   39: goto +0x2
   40: w0 = 0x0
   41: exit
   42: w1 = *(u32 *)(r10 - 0x8)
   43: *(u32 *)(r2 + 0x0) = w1
   44: w1 = *(u32 *)(r10 - 0x10)
   45: *(u32 *)(r2 + 0x4) = w1
   46: w1 = *(u16 *)(r10 - 0x18)
   47: *(u16 *)(r2 + 0x8) = w1
   48: w1 = *(u16 *)(r10 - 0x20)
   49: *(u16 *)(r2 + 0xa) = w1
   50: w1 = *(u8 *)(r10 - 0x28)
   51: *(u8 *)(r2 + 0xc) = w1
   52: w0 = 0x1
   53: exit
   54: *(u32 *)(r10 - 0x8) = 0x0
   55: goto -0x10
   56: *(u32 *)(r10 - 0x10) = 0x0
   57: goto -0x12
   58: *(u16 *)(r10 - 0x18) = 0x0
   59: goto -0x14
   60: *(u16 *)(r10 - 0x20) = 0x0
   61: goto -0x16
   62: *(u8 *)(r10 - 0x28) = 0x0
   63: goto -0x18

WideKeys.PrefixOf:  ; 36 slots, stack 16 bytes (0 spilled)
    0: w4 = *(u32 *)(r1 + 0x0)
    1: w6 = *(u32 *)(r1 + 0x4)
    2: r4 += 0x26
    3: r7 = r4
    4: r7 += 0x8
    5: if r7 > r6 goto +0x1a
    6: r4 = *(u64 *)(r4 + 0x0)
    7: *(u64 *)(r10 - 0x8) = r4
    8: w4 = *(u32 *)(r1 + 0x0)
    9: w1 = *(u32 *)(r1 + 0x4)
   10: r4 += 0x2e
   11: r6 = r4
   12: r6 += 0x8
   13: if r6 > r1 goto +0x14
   14: r1 = *(u64 *)(r4 + 0x0)
   15: *(u64 *)(r10 - 0x10) = r1
   16: goto +0x2
   17: w0 = 0x0
   18: exit
   19: *(u32 *)(r3 + 0x0) = w2
   20: r1 = *(u64 *)(r10 - 0x8)
   21: r2 = r1
   22: r2 >>= 0x20
   23: *(u32 *)(r3 + 0x4) = w1
   24: *(u32 *)(r3 + 0x8) = w2
   25: r1 = *(u64 *)(r10 - 0x10)
   26: r2 = r1
   27: r2 >>= 0x20
   28: *(u32 *)(r3 + 0xc) = w1
   29: *(u32 *)(r3 + 0x10) = w2
   30: w0 = 0x1
   31: exit
   32: *(u64 *)(r10 - 0x8) = 0x0
   33: goto -0x11
   34: *(u64 *)(r10 - 0x10) = 0x0
   35: goto -0x13
