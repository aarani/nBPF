object Nbpf.Compiler.Fixtures.PackedFields

PackedFields.FoldsOddFields:  ; 80 slots, stack 24 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0xf
    4: if r3 > r1 goto +0x46
    5: r1 = *(u64 *)(r2 + 0x0)
    6: *(u64 *)(r10 - 0x10) = r1
    7: w1 = *(u32 *)(r2 + 0x8)
    8: *(u32 *)(r10 - 0x8) = w1
    9: w1 = *(u16 *)(r2 + 0xc)
   10: *(u16 *)(r10 - 0x4) = w1
   11: w1 = *(u8 *)(r2 + 0xe)
   12: *(u8 *)(r10 - 0x2) = w1
   13: goto +0x2
   14: w0 = 0x2
   15: exit
   16: *(u32 *)(r10 - 0x18) = 0x0
   17: r1 = map[folded] ll
   19: r2 = r10
   20: r2 += -0x18
   21: call 0x1
   22: r1 = r0
   23: if r1 == 0x0 goto +0x31
   24: w2 = *(u8 *)(r10 - 0x10)
   25: w2 = w2
   26: w3 = *(u8 *)(r10 - 0xf)
   27: w4 = *(u8 *)(r10 - 0xe)
   28: w4 <<= 0x8
   29: w3 |= w4
   30: w3 = w3
   31: r3 <<= 0x8
   32: r2 += r3
   33: w3 = *(u8 *)(r10 - 0xd)
   34: w4 = *(u8 *)(r10 - 0xc)
   35: w4 <<= 0x8
   36: w3 |= w4
   37: w4 = *(u8 *)(r10 - 0xb)
   38: w6 = *(u8 *)(r10 - 0xa)
   39: w6 <<= 0x8
   40: w4 |= w6
   41: w4 <<= 0x10
   42: w3 |= w4
   43: w3 = w3
   44: r4 = 0x1f
   45: r3 *= r4
   46: w4 = *(u8 *)(r10 - 0x9)
   47: w6 = *(u8 *)(r10 - 0x8)
   48: w6 <<= 0x8
   49: w4 |= w6
   50: w6 = *(u8 *)(r10 - 0x7)
   51: w7 = *(u8 *)(r10 - 0x6)
   52: w7 <<= 0x8
   53: w6 |= w7
   54: w6 <<= 0x10
   55: w4 |= w6
   56: w6 = *(u8 *)(r10 - 0x5)
   57: w7 = *(u8 *)(r10 - 0x4)
   58: w7 <<= 0x8
   59: w6 |= w7
   60: w7 = *(u8 *)(r10 - 0x3)
   61: w8 = *(u8 *)(r10 - 0x2)
   62: w8 <<= 0x8
   63: w7 |= w8
   64: w7 <<= 0x10
   65: w6 |= w7
   66: r6 <<= 0x20
   67: r4 |= r6
   68: r3 += r4
   69: r2 ^= r3
   70: *(u64 *)(r1 + 0x0) = r2
   71: w0 = 0x1
   72: exit
   73: w0 = 0x0
   74: exit
   75: *(u64 *)(r10 - 0x10) = 0x0
   76: *(u32 *)(r10 - 0x8) = 0x0
   77: *(u16 *)(r10 - 0x4) = 0x0
   78: *(u8 *)(r10 - 0x2) = 0x0
   79: goto -0x42
        ; insn 17: MapFd folded

PackedFields.FetchesTheOldValue:  ; 19 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[tally] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x9
    8: r2 = 0x3
    9: r2 = atomic_fetch_add((u64 *)(r1 + 0x0), r2)
   10: r1 = r2
   11: r2 = 0x5
   12: if r1 > r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w0 = 0x1
   16: exit
   17: w0 = 0x0
   18: exit
        ; insn 1: MapFd tally

PackedFields.AddsToAThirtyTwoBitValue:  ; 20 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[small] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0xa
    8: w2 = 0x1
    9: lock *(u32 *)(r1 + 0x0) += w2
   10: w2 = 0x2
   11: w2 = atomic_fetch_add((u32 *)(r1 + 0x0), w2)
   12: w1 = w2
   13: if w1 > 0x4 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w0 = 0x1
   17: exit
   18: w0 = 0x0
   19: exit
        ; insn 1: MapFd small

PackedFields.FillsAStructFieldByField:  ; 13 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x7
    2: *(u16 *)(r10 - 0x4) = 0x50
    3: *(u8 *)(r10 - 0x2) = 0x1
    4: r1 = r10
    5: r1 += -0x8
    6: call PackedFields.Weigh
    7: r1 = r0
    8: if w1 s> 0x64 goto +0x2
    9: w0 = 0x2
   10: exit
   11: w0 = 0x1
   12: exit
        ; insn 6: Call PackedFields.Weigh

PackedFields.Weigh:  ; 8 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w3 = *(u16 *)(r1 + 0x4)
    2: w3 *= 0x3
    3: w2 += w3
    4: w1 = *(u8 *)(r1 + 0x6)
    5: w2 += w1
    6: w0 = w2
    7: exit
