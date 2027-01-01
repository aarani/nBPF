object Nbpf.Compiler.Fixtures.InlinedCalls

InlinedCalls.CalledOnce:  ; 31 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x15
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x22
   12: if r3 <= r2 goto +0x2
   13: w2 = 0x0
   14: goto +0x8
   15: w3 = *(u8 *)(r1 + 0x16)
   16: *(u32 *)(r0 + 0x0) = w3
   17: w3 = *(u8 *)(r1 + 0x17)
   18: *(u32 *)(r0 + 0x4) = w3
   19: w1 = *(u32 *)(r1 + 0x1a)
   20: r1 = be32 r1
   21: *(u32 *)(r0 + 0x8) = w1
   22: w2 = 0x1
   23: if w2 != 0x0 goto +0x2
   24: w0 = 0x2
   25: exit
   26: *(u32 *)(r0 + 0xc) = 0x1
   27: w0 = 0x1
   28: exit
   29: w0 = 0x0
   30: exit
        ; insn 2: MapFd seen

InlinedCalls.CalledOnceHereToo:  ; 34 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x18
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x22
   12: if r3 <= r2 goto +0x2
   13: w2 = 0x0
   14: goto +0x8
   15: w3 = *(u8 *)(r1 + 0x16)
   16: *(u32 *)(r0 + 0x0) = w3
   17: w3 = *(u8 *)(r1 + 0x17)
   18: *(u32 *)(r0 + 0x4) = w3
   19: w1 = *(u32 *)(r1 + 0x1a)
   20: r1 = be32 r1
   21: *(u32 *)(r0 + 0x8) = w1
   22: w2 = 0x1
   23: if w2 != 0x0 goto +0x2
   24: w0 = 0x2
   25: exit
   26: w1 = *(u32 *)(r0 + 0x0)
   27: w2 = *(u32 *)(r0 + 0x4)
   28: w1 += w2
   29: *(u32 *)(r0 + 0xc) = w1
   30: w0 = 0x3
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 2: MapFd seen

InlinedCalls.ShortEverywhere:  ; 30 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: if r0 == 0x0 goto +0xe
   14: w1 = *(u8 *)(r6 + 0x16)
   15: w1 *= 0x2
   16: *(u32 *)(r0 + 0x0) = w1
   17: w2 = *(u8 *)(r6 + 0x17)
   18: w2 *= 0x2
   19: *(u32 *)(r0 + 0x4) = w2
   20: w1 *= 0x2
   21: *(u32 *)(r0 + 0x8) = w1
   22: w1 = *(u8 *)(r6 + 0xf)
   23: w1 *= 0x2
   24: w1 *= 0x2
   25: *(u32 *)(r0 + 0xc) = w1
   26: w0 = 0x1
   27: exit
   28: w0 = 0x0
   29: exit
        ; insn 8: MapFd seen

InlinedCalls.LongTwice:  ; 29 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: r7 = r0
   14: if r7 == 0x0 goto +0xc
   15: w1 = *(u8 *)(r6 + 0x16)
   16: w2 = *(u8 *)(r6 + 0x17)
   17: call InlinedCalls.Fold
   18: *(u32 *)(r7 + 0x0) = w0
   19: w1 = *(u8 *)(r6 + 0x17)
   20: w2 = *(u8 *)(r6 + 0x16)
   21: call InlinedCalls.Fold
   22: *(u32 *)(r7 + 0x4) = w0
   23: *(u32 *)(r7 + 0x8) = 0x0
   24: *(u32 *)(r7 + 0xc) = 0x0
   25: w0 = 0x1
   26: exit
   27: w0 = 0x0
   28: exit
        ; insn 8: MapFd seen
        ; insn 17: Call InlinedCalls.Fold
        ; insn 21: Call InlinedCalls.Fold

InlinedCalls.LargeFramesInTurn:  ; 27 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: r7 = r0
   14: if r7 == 0x0 goto +0xa
   15: w1 = *(u8 *)(r6 + 0x16)
   16: call InlinedCalls.First
   17: *(u32 *)(r7 + 0x0) = w0
   18: w1 = *(u8 *)(r6 + 0x17)
   19: call InlinedCalls.Second
   20: *(u32 *)(r7 + 0x4) = w0
   21: *(u32 *)(r7 + 0x8) = 0x0
   22: *(u32 *)(r7 + 0xc) = 0x0
   23: w0 = 0x1
   24: exit
   25: w0 = 0x0
   26: exit
        ; insn 8: MapFd seen
        ; insn 16: Call InlinedCalls.First
        ; insn 19: Call InlinedCalls.Second

InlinedCalls.MarkedNotToBe:  ; 25 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: r7 = r0
   14: if r7 == 0x0 goto +0x8
   15: w1 = *(u8 *)(r6 + 0x16)
   16: call InlinedCalls.Kept
   17: *(u32 *)(r7 + 0x0) = w0
   18: *(u32 *)(r7 + 0x4) = 0x0
   19: *(u32 *)(r7 + 0x8) = 0x0
   20: *(u32 *)(r7 + 0xc) = 0x0
   21: w0 = 0x1
   22: exit
   23: w0 = 0x0
   24: exit
        ; insn 8: MapFd seen
        ; insn 16: Call InlinedCalls.Kept

InlinedCalls.Fold:  ; 20 slots, stack 0 bytes (0 spilled)
    0: r0 = r1
    1: w0 *= 0x1f
    2: w0 += w2
    3: r3 = r0
    4: w3 >>= 0x7
    5: w0 ^= w3
    6: w0 *= -0x61c8864f
    7: r3 = r0
    8: w3 >>= 0xb
    9: w0 ^= w3
   10: w1 ^= w2
   11: w0 += w1
   12: r1 = r0
   13: w1 <<= 0x3
   14: w0 ^= w1
   15: w0 *= 0x11
   16: r1 = r0
   17: w1 >>= 0x5
   18: w0 ^= w1
   19: exit

InlinedCalls.First:  ; 27 slots, stack 160 bytes (0 spilled)
    0: *(u64 *)(r10 - 0xa0) = 0x0
    1: *(u64 *)(r10 - 0x98) = 0x0
    2: *(u64 *)(r10 - 0x90) = 0x0
    3: *(u64 *)(r10 - 0x88) = 0x0
    4: *(u64 *)(r10 - 0x80) = 0x0
    5: *(u64 *)(r10 - 0x78) = 0x0
    6: *(u64 *)(r10 - 0x70) = 0x0
    7: *(u64 *)(r10 - 0x68) = 0x0
    8: *(u64 *)(r10 - 0x60) = 0x0
    9: *(u64 *)(r10 - 0x58) = 0x0
   10: *(u64 *)(r10 - 0x50) = 0x0
   11: *(u64 *)(r10 - 0x48) = 0x0
   12: *(u64 *)(r10 - 0x40) = 0x0
   13: *(u64 *)(r10 - 0x38) = 0x0
   14: *(u64 *)(r10 - 0x30) = 0x0
   15: *(u64 *)(r10 - 0x28) = 0x0
   16: *(u64 *)(r10 - 0x20) = 0x0
   17: *(u64 *)(r10 - 0x18) = 0x0
   18: *(u64 *)(r10 - 0x10) = 0x0
   19: *(u64 *)(r10 - 0x8) = 0x0
   20: w1 = w1
   21: *(u64 *)(r10 - 0xa0) = r1
   22: *(u64 *)(r10 - 0x8) = 0x3
   23: r1 = r10
   24: r1 += -0xa0
   25: call InlinedCalls.Ends
   26: exit
        ; insn 25: Call InlinedCalls.Ends

InlinedCalls.Ends:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r1 = *(u64 *)(r1 + 0x98)
    2: r2 += r1
    3: w0 = w2
    4: exit

InlinedCalls.Second:  ; 27 slots, stack 160 bytes (0 spilled)
    0: *(u64 *)(r10 - 0xa0) = 0x0
    1: *(u64 *)(r10 - 0x98) = 0x0
    2: *(u64 *)(r10 - 0x90) = 0x0
    3: *(u64 *)(r10 - 0x88) = 0x0
    4: *(u64 *)(r10 - 0x80) = 0x0
    5: *(u64 *)(r10 - 0x78) = 0x0
    6: *(u64 *)(r10 - 0x70) = 0x0
    7: *(u64 *)(r10 - 0x68) = 0x0
    8: *(u64 *)(r10 - 0x60) = 0x0
    9: *(u64 *)(r10 - 0x58) = 0x0
   10: *(u64 *)(r10 - 0x50) = 0x0
   11: *(u64 *)(r10 - 0x48) = 0x0
   12: *(u64 *)(r10 - 0x40) = 0x0
   13: *(u64 *)(r10 - 0x38) = 0x0
   14: *(u64 *)(r10 - 0x30) = 0x0
   15: *(u64 *)(r10 - 0x28) = 0x0
   16: *(u64 *)(r10 - 0x20) = 0x0
   17: *(u64 *)(r10 - 0x18) = 0x0
   18: *(u64 *)(r10 - 0x10) = 0x0
   19: *(u64 *)(r10 - 0x8) = 0x0
   20: w1 *= 0x5
   21: *(u64 *)(r10 - 0xa0) = r1
   22: *(u64 *)(r10 - 0x8) = 0x7
   23: r1 = r10
   24: r1 += -0xa0
   25: call InlinedCalls.Ends
   26: exit
        ; insn 25: Call InlinedCalls.Ends

InlinedCalls.Kept:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w1 += 0x1
    1: r0 = r1
    2: exit
