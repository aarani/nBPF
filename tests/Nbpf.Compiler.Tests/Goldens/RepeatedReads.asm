object Nbpf.Compiler.Fixtures.RepeatedReads

RepeatedReads.FieldReadAgain:  ; 27 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xb
   14: w1 = *(u8 *)(r6 + 0x16)
   15: *(u32 *)(r0 + 0x0) = w1
   16: r2 = r1
   17: w2 += 0x1
   18: *(u32 *)(r0 + 0x4) = w2
   19: w1 *= 0x2
   20: *(u32 *)(r0 + 0x8) = w1
   21: w1 = *(u8 *)(r6 + 0x17)
   22: *(u32 *)(r0 + 0xc) = w1
   23: w0 = 0x1
   24: exit
   25: w0 = 0x0
   26: exit
        ; insn 8: MapFd seen

RepeatedReads.PacketWrittenBetween:  ; 27 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xb
   14: w1 = *(u8 *)(r6 + 0x16)
   15: *(u32 *)(r0 + 0x0) = w1
   16: *(u8 *)(r6 + 0x16) = 0x7
   17: w1 = *(u8 *)(r6 + 0x16)
   18: *(u32 *)(r0 + 0x4) = w1
   19: w1 += 0x1
   20: *(u32 *)(r0 + 0x8) = w1
   21: w1 = *(u8 *)(r6 + 0x17)
   22: *(u32 *)(r0 + 0xc) = w1
   23: w0 = 0x1
   24: exit
   25: w0 = 0x0
   26: exit
        ; insn 8: MapFd seen

RepeatedReads.CallBetween:  ; 25 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w7 = *(u8 *)(r6 + 0x16)
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: if r0 == 0x0 goto +0x8
   15: *(u32 *)(r0 + 0x0) = w7
   16: w1 = *(u8 *)(r6 + 0x16)
   17: *(u32 *)(r0 + 0x4) = w1
   18: *(u32 *)(r0 + 0x8) = 0x0
   19: w1 = *(u8 *)(r6 + 0x17)
   20: *(u32 *)(r0 + 0xc) = w1
   21: w0 = 0x1
   22: exit
   23: w0 = 0x0
   24: exit
        ; insn 9: MapFd seen

RepeatedReads.StoredThenRead:  ; 28 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xc
   14: w1 = *(u8 *)(r6 + 0x16)
   15: *(u32 *)(r0 + 0x0) = w1
   16: r2 = r1
   17: w2 += 0x1
   18: *(u32 *)(r0 + 0x4) = w2
   19: r3 = r1
   20: w3 += w2
   21: *(u32 *)(r0 + 0x8) = w3
   22: w3 ^= w1
   23: *(u32 *)(r0 + 0xc) = w3
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 8: MapFd seen

RepeatedReads.StoredOnTwoWays:  ; 34 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0x12
   14: w1 = *(u8 *)(r6 + 0x17)
   15: if w1 != 0x6 goto +0x3
   16: w2 = *(u8 *)(r6 + 0x16)
   17: *(u32 *)(r0 + 0x0) = w2
   18: goto +0x2
   19: w2 = *(u8 *)(r6 + 0xf)
   20: *(u32 *)(r0 + 0x0) = w2
   21: r3 = r2
   22: w3 += 0x1
   23: *(u32 *)(r0 + 0x4) = w3
   24: if w2 == 0x40 goto +0x2
   25: w2 = 0x2
   26: goto +0x1
   27: w2 = 0x1
   28: *(u32 *)(r0 + 0x8) = w2
   29: *(u32 *)(r0 + 0xc) = w1
   30: w0 = 0x1
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 8: MapFd seen

RepeatedReads.StoredInALoop:  ; 29 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xd
   14: w1 = *(u8 *)(r6 + 0x16)
   15: *(u32 *)(r0 + 0x0) = w1
   16: w2 = 0x0
   17: goto +0x3
   18: w2 += 0x1
   19: w1 += w2
   20: *(u32 *)(r0 + 0x0) = w1
   21: if w2 < 0x4 goto -0x4
   22: *(u32 *)(r0 + 0x4) = w1
   23: *(u32 *)(r0 + 0x8) = 0x0
   24: *(u32 *)(r0 + 0xc) = 0x0
   25: w0 = 0x1
   26: exit
   27: w0 = 0x0
   28: exit
        ; insn 8: MapFd seen

RepeatedReads.ComputedTwice:  ; 30 slots, stack 8 bytes (0 spilled)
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
   15: r2 = r1
   16: w2 *= 0x3
   17: r3 = r2
   18: w3 += 0x1
   19: *(u32 *)(r0 + 0x0) = w3
   20: r3 = r2
   21: w3 += 0x2
   22: *(u32 *)(r0 + 0x4) = w3
   23: w2 ^= w1
   24: *(u32 *)(r0 + 0x8) = w2
   25: *(u32 *)(r0 + 0xc) = 0x0
   26: w0 = 0x1
   27: exit
   28: w0 = 0x0
   29: exit
        ; insn 8: MapFd seen

RepeatedReads.ComputedAfterAComparison:  ; 29 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xd
   14: w1 = *(u8 *)(r6 + 0x16)
   15: r2 = r1
   16: w2 *= 0x3
   17: *(u32 *)(r0 + 0x0) = w2
   18: *(u32 *)(r0 + 0x4) = 0x0
   19: *(u32 *)(r0 + 0x8) = 0x0
   20: *(u32 *)(r0 + 0xc) = 0x0
   21: if w1 <= 0x64 goto +0x2
   22: w0 = 0x1
   23: exit
   24: w1 *= 0x3
   25: *(u32 *)(r0 + 0x4) = w1
   26: goto -0x5
   27: w0 = 0x0
   28: exit
        ; insn 8: MapFd seen
