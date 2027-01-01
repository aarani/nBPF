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

WideKeys.Add:  ; 36 slots, stack 32 bytes (0 spilled)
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
   12: *(u64 *)(r10 - 0x18) = 0x0
   13: *(u64 *)(r10 - 0x10) = 0x0
   14: *(u32 *)(r10 - 0x8) = 0x0
   15: w2 = *(u8 *)(r2 + 0x0)
   16: r3 = r10
   17: r3 += -0x18
   18: call WideKeys.PrefixOf
   19: r1 = r0
   20: if w1 != 0x0 goto +0x2
   21: w0 = 0x2
   22: exit
   23: w1 = *(u8 *)(r6 + 0x1)
   24: *(u32 *)(r10 - 0x20) = w1
   25: r1 = 0x0
   26: r4 = r1
   27: r1 = map[routes] ll
   29: r2 = r10
   30: r2 += -0x18
   31: r3 = r10
   32: r3 += -0x20
   33: call 0x2
   34: w0 = 0x1
   35: exit
        ; insn 18: Call WideKeys.PrefixOf
        ; insn 27: MapFd routes

WideKeys.Remove:  ; 25 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u32 *)(r1 + 0x4)
    2: r4 = r2
    3: r4 += 0x1
    4: if r4 <= r3 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u64 *)(r10 - 0x18) = 0x0
    8: *(u64 *)(r10 - 0x10) = 0x0
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: w2 = *(u8 *)(r2 + 0x0)
   11: r3 = r10
   12: r3 += -0x18
   13: call WideKeys.PrefixOf
   14: r1 = r0
   15: if w1 != 0x0 goto +0x2
   16: w0 = 0x2
   17: exit
   18: r1 = map[routes] ll
   20: r2 = r10
   21: r2 += -0x18
   22: call 0x3
   23: w0 = 0x1
   24: exit
        ; insn 13: Call WideKeys.PrefixOf
        ; insn 18: MapFd routes

WideKeys.TupleOf:  ; 39 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u32 *)(r1 + 0x0)
    1: w4 = *(u32 *)(r1 + 0x4)
    2: r6 = r3
    3: r6 += 0x4
    4: if r6 > r4 goto +0x14
    5: r4 = r3
    6: w6 = *(u32 *)(r1 + 0x4)
    7: r7 = r4
    8: r7 += 0x8
    9: if r7 > r6 goto +0xf
   10: r6 = r3
   11: w7 = *(u32 *)(r1 + 0x4)
   12: r8 = r6
   13: r8 += 0xa
   14: if r8 > r7 goto +0xa
   15: r7 = r3
   16: w8 = *(u32 *)(r1 + 0x4)
   17: r9 = r7
   18: r9 += 0xc
   19: if r9 > r8 goto +0x5
   20: r8 = r3
   21: w1 = *(u32 *)(r1 + 0x4)
   22: r9 = r8
   23: r9 += 0xd
   24: if r9 <= r1 goto +0x2
   25: w0 = 0x0
   26: exit
   27: w1 = *(u32 *)(r3 + 0x0)
   28: *(u32 *)(r2 + 0x0) = w1
   29: w1 = *(u32 *)(r4 + 0x4)
   30: *(u32 *)(r2 + 0x4) = w1
   31: w1 = *(u16 *)(r6 + 0x8)
   32: *(u16 *)(r2 + 0x8) = w1
   33: w1 = *(u16 *)(r7 + 0xa)
   34: *(u16 *)(r2 + 0xa) = w1
   35: w1 = *(u8 *)(r8 + 0xc)
   36: *(u8 *)(r2 + 0xc) = w1
   37: w0 = 0x1
   38: exit

WideKeys.PrefixOf:  ; 25 slots, stack 0 bytes (0 spilled)
    0: w4 = *(u32 *)(r1 + 0x0)
    1: w6 = *(u32 *)(r1 + 0x4)
    2: r7 = r4
    3: r7 += 0x2e
    4: if r7 > r6 goto +0x5
    5: r6 = r4
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r7 = r6
    8: r7 += 0x36
    9: if r7 <= r1 goto +0x2
   10: w0 = 0x0
   11: exit
   12: *(u32 *)(r3 + 0x0) = w2
   13: r1 = *(u64 *)(r4 + 0x26)
   14: r2 = r1
   15: r2 >>= 0x20
   16: *(u32 *)(r3 + 0x4) = w1
   17: *(u32 *)(r3 + 0x8) = w2
   18: r1 = *(u64 *)(r6 + 0x2e)
   19: r2 = r1
   20: r2 >>= 0x20
   21: *(u32 *)(r3 + 0xc) = w1
   22: *(u32 *)(r3 + 0x10) = w2
   23: w0 = 0x1
   24: exit
