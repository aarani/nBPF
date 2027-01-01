object Nbpf.Compiler.Fixtures.PackedFields

PackedFields.FoldsOddFields:  ; 33 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0xf
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[folded] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: r1 = r0
   14: if r1 == 0x0 goto +0x10
   15: w2 = *(u8 *)(r6 + 0x0)
   16: w2 = w2
   17: w3 = *(u16 *)(r6 + 0x1)
   18: w3 = w3
   19: r3 <<= 0x8
   20: r2 += r3
   21: w3 = *(u32 *)(r6 + 0x3)
   22: w3 = w3
   23: r4 = 0x1f
   24: r3 *= r4
   25: r4 = *(u64 *)(r6 + 0x7)
   26: r3 += r4
   27: r2 ^= r3
   28: *(u64 *)(r1 + 0x0) = r2
   29: w0 = 0x1
   30: exit
   31: w0 = 0x0
   32: exit
        ; insn 8: MapFd folded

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
