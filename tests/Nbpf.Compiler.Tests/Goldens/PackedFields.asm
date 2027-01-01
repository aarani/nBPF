object Nbpf.Compiler.Fixtures.PackedFields

PackedFields.FoldsOddFields:  ; 28 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xc
   14: w1 = *(u8 *)(r6 + 0x0)
   15: w2 = *(u16 *)(r6 + 0x1)
   16: r2 <<= 0x8
   17: r1 += r2
   18: w2 = *(u32 *)(r6 + 0x3)
   19: r2 *= 0x1f
   20: r3 = *(u64 *)(r6 + 0x7)
   21: r2 += r3
   22: r1 ^= r2
   23: *(u64 *)(r0 + 0x0) = r1
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 8: MapFd folded

PackedFields.FetchesTheOldValue:  ; 16 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[tally] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x7
    7: r1 = 0x3
    8: r1 = atomic_fetch_add((u64 *)(r0 + 0x0), r1)
    9: if r1 > 0x5 goto +0x2
   10: w0 = 0x2
   11: exit
   12: w0 = 0x1
   13: exit
   14: w0 = 0x0
   15: exit
        ; insn 1: MapFd tally

PackedFields.AddsToAThirtyTwoBitValue:  ; 18 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[small] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x9
    7: w1 = 0x1
    8: lock *(u32 *)(r0 + 0x0) += w1
    9: w1 = 0x2
   10: w1 = atomic_fetch_add((u32 *)(r0 + 0x0), w1)
   11: if w1 > 0x4 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w0 = 0x1
   15: exit
   16: w0 = 0x0
   17: exit
        ; insn 1: MapFd small

PackedFields.FillsAStructFieldByField:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x7
    2: *(u16 *)(r10 - 0x4) = 0x50
    3: *(u8 *)(r10 - 0x2) = 0x1
    4: r1 = r10
    5: r1 += -0x8
    6: call PackedFields.Weigh
    7: if w0 s> 0x64 goto +0x2
    8: w0 = 0x2
    9: exit
   10: w0 = 0x1
   11: exit
        ; insn 6: Call PackedFields.Weigh

PackedFields.Weigh:  ; 7 slots, stack 0 bytes (0 spilled)
    0: w0 = *(u32 *)(r1 + 0x0)
    1: w2 = *(u16 *)(r1 + 0x4)
    2: w2 *= 0x3
    3: w0 += w2
    4: w1 = *(u8 *)(r1 + 0x6)
    5: w0 += w1
    6: exit
