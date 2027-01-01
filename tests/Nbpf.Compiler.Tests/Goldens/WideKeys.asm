object Nbpf.Compiler.Fixtures.WideKeys

WideKeys.Count:  ; 26 slots, stack 24 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = r10
    3: r2 += -0x10
    4: call WideKeys.TupleOf
    5: if w0 == 0x0 goto +0x12
    6: r1 = map[flows] ll
    8: r2 = r10
    9: r2 += -0x10
   10: call 0x1
   11: if r0 == 0x0 goto +0x3
   12: r1 = 0x1
   13: lock *(u64 *)(r0 + 0x0) += r1
   14: goto +0x9
   15: *(u64 *)(r10 - 0x18) = 0x1
   16: r1 = map[flows] ll
   18: r2 = r10
   19: r2 += -0x10
   20: r3 = r10
   21: r3 += -0x18
   22: r4 = 0x1
   23: call 0x2
   24: w0 = 0x2
   25: exit
        ; insn 4: Call WideKeys.TupleOf
        ; insn 6: MapFd flows
        ; insn 16: MapFd flows

WideKeys.Forget:  ; 14 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = r10
    3: r2 += -0x10
    4: call WideKeys.TupleOf
    5: if w0 != 0x0 goto +0x2
    6: w0 = 0x2
    7: exit
    8: r1 = map[flows] ll
   10: r2 = r10
   11: r2 += -0x10
   12: call 0x3
   13: goto -0x8
        ; insn 4: Call WideKeys.TupleOf
        ; insn 8: MapFd flows

WideKeys.Route:  ; 34 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x20) = 0x0
    2: r1 = map[routed] ll
    4: r2 = r10
    5: r2 += -0x20
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x17
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: r1 = r6
   13: r2 = 0x80
   14: r3 = r10
   15: r3 += -0x18
   16: call WideKeys.PrefixOf
   17: if w0 != 0x0 goto +0x2
   18: w0 = 0x2
   19: exit
   20: r1 = map[routes] ll
   22: r2 = r10
   23: r2 += -0x18
   24: call 0x1
   25: if r0 == 0x0 goto +0x2
   26: w1 = *(u32 *)(r0 + 0x0)
   27: goto +0x1
   28: w1 = 0xffff
   29: *(u32 *)(r7 + 0x0) = w1
   30: w0 = 0x1
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 2: MapFd routed
        ; insn 16: Call WideKeys.PrefixOf
        ; insn 20: MapFd routes

WideKeys.Add:  ; 31 slots, stack 32 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u32 *)(r1 + 0x4)
    2: r3 = r6
    3: r3 += 0x1
    4: if r3 > r2 goto +0xc
    5: w2 = *(u32 *)(r1 + 0x4)
    6: r3 = r6
    7: r3 += 0x2
    8: if r3 > r2 goto +0x8
    9: *(u64 *)(r10 - 0x18) = 0x0
   10: *(u64 *)(r10 - 0x10) = 0x0
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: w2 = *(u8 *)(r6 + 0x0)
   13: r3 = r10
   14: r3 += -0x18
   15: call WideKeys.PrefixOf
   16: if w0 != 0x0 goto +0x2
   17: w0 = 0x2
   18: exit
   19: w1 = *(u8 *)(r6 + 0x1)
   20: *(u32 *)(r10 - 0x20) = w1
   21: r1 = map[routes] ll
   23: r2 = r10
   24: r2 += -0x18
   25: r3 = r10
   26: r3 += -0x20
   27: r4 = 0x0
   28: call 0x2
   29: w0 = 0x1
   30: exit
        ; insn 15: Call WideKeys.PrefixOf
        ; insn 21: MapFd routes

WideKeys.Remove:  ; 22 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 > r3 goto +0x8
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: w2 = *(u8 *)(r2 + 0x0)
    9: r3 = r10
   10: r3 += -0x18
   11: call WideKeys.PrefixOf
   12: if w0 != 0x0 goto +0x2
   13: w0 = 0x2
   14: exit
   15: r1 = map[routes] ll
   17: r2 = r10
   18: r2 += -0x18
   19: call 0x3
   20: w0 = 0x1
   21: exit
        ; insn 11: Call WideKeys.PrefixOf
        ; insn 15: MapFd routes

WideKeys.TupleOf:  ; 38 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u32 *)(r1 + 0x0)
    1: w4 = *(u32 *)(r1 + 0x4)
    2: r5 = r3
    3: r5 += 0x4
    4: if r5 > r4 goto +0x13
    5: w4 = *(u32 *)(r1 + 0x4)
    6: r5 = r3
    7: r5 += 0x8
    8: if r5 > r4 goto +0xf
    9: r4 = r3
   10: w5 = *(u32 *)(r1 + 0x4)
   11: r0 = r4
   12: r0 += 0xa
   13: if r0 > r5 goto +0xa
   14: r5 = r3
   15: w0 = *(u32 *)(r1 + 0x4)
   16: r6 = r5
   17: r6 += 0xc
   18: if r6 > r0 goto +0x5
   19: r0 = r3
   20: w1 = *(u32 *)(r1 + 0x4)
   21: r6 = r0
   22: r6 += 0xd
   23: if r6 <= r1 goto +0x2
   24: w0 = 0x0
   25: exit
   26: w1 = *(u32 *)(r3 + 0x0)
   27: *(u32 *)(r2 + 0x0) = w1
   28: w1 = *(u32 *)(r3 + 0x4)
   29: *(u32 *)(r2 + 0x4) = w1
   30: w1 = *(u16 *)(r4 + 0x8)
   31: *(u16 *)(r2 + 0x8) = w1
   32: w1 = *(u16 *)(r5 + 0xa)
   33: *(u16 *)(r2 + 0xa) = w1
   34: w1 = *(u8 *)(r0 + 0xc)
   35: *(u8 *)(r2 + 0xc) = w1
   36: w0 = 0x1
   37: exit

WideKeys.PrefixOf:  ; 24 slots, stack 0 bytes (0 spilled)
    0: w4 = *(u32 *)(r1 + 0x0)
    1: w5 = *(u32 *)(r1 + 0x4)
    2: r0 = r4
    3: r0 += 0x2e
    4: if r0 > r5 goto +0x4
    5: w1 = *(u32 *)(r1 + 0x4)
    6: r5 = r4
    7: r5 += 0x36
    8: if r5 <= r1 goto +0x2
    9: w0 = 0x0
   10: exit
   11: *(u32 *)(r3 + 0x0) = w2
   12: r1 = *(u64 *)(r4 + 0x26)
   13: r2 = r1
   14: r2 >>= 0x20
   15: *(u32 *)(r3 + 0x4) = w1
   16: *(u32 *)(r3 + 0x8) = w2
   17: r1 = *(u64 *)(r4 + 0x2e)
   18: r2 = r1
   19: r2 >>= 0x20
   20: *(u32 *)(r3 + 0xc) = w1
   21: *(u32 *)(r3 + 0x10) = w2
   22: w0 = 0x1
   23: exit
