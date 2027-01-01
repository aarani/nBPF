object Nbpf.Compiler.Fixtures.HeaderReads

HeaderReads.OnlyFields:  ; 26 slots, stack 8 bytes (0 spilled)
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
   13: if r0 == 0x0 goto +0xa
   14: w1 = *(u32 *)(r6 + 0x1a)
   15: r1 = be32 r1
   16: *(u32 *)(r0 + 0x0) = w1
   17: *(u32 *)(r0 + 0x4) = w1
   18: w1 = *(u32 *)(r6 + 0x1e)
   19: r1 = be32 r1
   20: *(u32 *)(r0 + 0x8) = w1
   21: *(u32 *)(r0 + 0xc) = 0x1
   22: w0 = 0x1
   23: exit
   24: w0 = 0x0
   25: exit
        ; insn 8: MapFd seen

HeaderReads.SavedOrZero:  ; 31 slots, stack 8 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: *(u32 *)(r10 - 0x8) = 0x0
    3: r1 = map[seen] ll
    5: r2 = r10
    6: r2 += -0x8
    7: call 0x1
    8: if r0 == 0x0 goto +0x14
    9: r1 = r6
   10: r1 += 0x22
   11: if r1 <= r7 goto +0x4
   12: w1 = 0x0
   13: w2 = 0x0
   14: *(u32 *)(r0 + 0xc) = 0x2
   15: goto +0x3
   16: w1 = *(u32 *)(r6 + 0x1a)
   17: w2 = *(u32 *)(r6 + 0x1e)
   18: *(u32 *)(r0 + 0xc) = 0x1
   19: r3 = r6
   20: r3 += 0x1
   21: if r3 > r7 goto +0x1
   22: *(u8 *)(r6 + 0x0) = 0x5a
   23: r1 = be32 r1
   24: *(u32 *)(r0 + 0x4) = w1
   25: r2 = be32 r2
   26: *(u32 *)(r0 + 0x8) = w2
   27: w0 = 0x1
   28: exit
   29: w0 = 0x0
   30: exit
        ; insn 3: MapFd seen

HeaderReads.AfterAWrite:  ; 29 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 <= r1 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u32 *)(r6 + 0x1a)
    8: *(u32 *)(r10 - 0x8) = w1
    9: *(u32 *)(r10 - 0x10) = 0x0
   10: r1 = map[seen] ll
   12: r2 = r10
   13: r2 += -0x10
   14: call 0x1
   15: if r0 == 0x0 goto +0xb
   16: w1 = *(u32 *)(r6 + 0x1a)
   17: r1 = be32 r1
   18: *(u32 *)(r0 + 0x0) = w1
   19: *(u32 *)(r6 + 0x1a) = 0x4030201
   20: w1 = *(u32 *)(r10 - 0x8)
   21: r1 = be32 r1
   22: *(u32 *)(r0 + 0x4) = w1
   23: *(u32 *)(r0 + 0x8) = 0x1020304
   24: *(u32 *)(r0 + 0xc) = 0x1
   25: w0 = 0x1
   26: exit
   27: w0 = 0x0
   28: exit
        ; insn 10: MapFd seen

HeaderReads.AfterARawWrite:  ; 36 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x10
    6: w1 = *(u32 *)(r7 + 0x1a)
    7: *(u32 *)(r10 - 0x8) = w1
    8: *(u32 *)(r10 - 0x10) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: if r0 == 0x0 goto +0x13
   15: w1 = *(u32 *)(r7 + 0x1a)
   16: r1 = be32 r1
   17: *(u32 *)(r0 + 0x0) = w1
   18: r1 = r7
   19: r1 += 0x22
   20: w2 = *(u32 *)(r6 + 0x4)
   21: if r1 <= r2 goto +0x2
   22: w0 = 0x2
   23: exit
   24: *(u32 *)(r7 + 0x1a) = 0x4030201
   25: w1 = *(u32 *)(r10 - 0x8)
   26: r1 = be32 r1
   27: *(u32 *)(r0 + 0x4) = w1
   28: w1 = *(u32 *)(r7 + 0x1a)
   29: r1 = be32 r1
   30: *(u32 *)(r0 + 0x8) = w1
   31: *(u32 *)(r0 + 0xc) = 0x1
   32: w0 = 0x1
   33: exit
   34: w0 = 0x0
   35: exit
        ; insn 9: MapFd seen

HeaderReads.AfterTheHeadMoved:  ; 41 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x19
    6: w1 = *(u32 *)(r7 + 0x1a)
    7: *(u32 *)(r10 - 0x8) = w1
    8: *(u32 *)(r10 - 0x10) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: r8 = r0
   15: if r8 == 0x0 goto +0x17
   16: w1 = *(u32 *)(r7 + 0x1a)
   17: r1 = be32 r1
   18: *(u32 *)(r8 + 0x0) = w1
   19: r1 = r6
   20: r2 = 0x4
   21: call 0x2c
   22: if r0 != 0x0 goto +0x10
   23: w1 = *(u32 *)(r10 - 0x8)
   24: r1 = be32 r1
   25: *(u32 *)(r8 + 0x4) = w1
   26: w1 = *(u32 *)(r6 + 0x0)
   27: w2 = *(u32 *)(r6 + 0x4)
   28: r3 = r1
   29: r3 += 0x22
   30: if r3 <= r2 goto +0x2
   31: w0 = 0x2
   32: exit
   33: w1 = *(u32 *)(r1 + 0x1a)
   34: r1 = be32 r1
   35: *(u32 *)(r8 + 0x8) = w1
   36: *(u32 *)(r8 + 0xc) = 0x1
   37: w0 = 0x1
   38: exit
   39: w0 = 0x0
   40: exit
        ; insn 9: MapFd seen

HeaderReads.AfterTcBytesWereStored:  ; 46 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x4c)
    2: w1 = *(u32 *)(r6 + 0x50)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x1e
    6: w1 = *(u32 *)(r7 + 0x1a)
    7: *(u32 *)(r10 - 0x10) = w1
    8: *(u32 *)(r10 - 0x18) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x18
   13: call 0x1
   14: r8 = r0
   15: if r8 == 0x0 goto +0x1c
   16: w1 = *(u32 *)(r7 + 0x1a)
   17: r1 = be32 r1
   18: *(u32 *)(r8 + 0x0) = w1
   19: *(u32 *)(r10 - 0x8) = 0x4030201
   20: r1 = r6
   21: r2 = 0x1a
   22: r3 = r10
   23: r3 += -0x8
   24: r4 = 0x4
   25: r5 = 0x0
   26: call 0x9
   27: if r0 != 0x0 goto +0x10
   28: w1 = *(u32 *)(r10 - 0x10)
   29: r1 = be32 r1
   30: *(u32 *)(r8 + 0x4) = w1
   31: w1 = *(u32 *)(r6 + 0x4c)
   32: w2 = *(u32 *)(r6 + 0x50)
   33: r3 = r1
   34: r3 += 0x22
   35: if r3 <= r2 goto +0x2
   36: w0 = 0x0
   37: exit
   38: w1 = *(u32 *)(r1 + 0x1a)
   39: r1 = be32 r1
   40: *(u32 *)(r8 + 0x8) = w1
   41: *(u32 *)(r8 + 0xc) = 0x1
   42: w0 = 0x2
   43: exit
   44: w0 = -0x1
   45: exit
        ; insn 9: MapFd seen

HeaderReads.AfterACallThatWrites:  ; 34 slots, stack 16 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0x22
    4: if r1 <= r7 goto +0x2
    5: w0 = 0x2
    6: exit
    7: w1 = *(u32 *)(r6 + 0x1a)
    8: *(u32 *)(r10 - 0x8) = w1
    9: *(u32 *)(r10 - 0x10) = 0x0
   10: r1 = map[seen] ll
   12: r2 = r10
   13: r2 += -0x10
   14: call 0x1
   15: r8 = r0
   16: if r8 == 0x0 goto +0xf
   17: w1 = *(u32 *)(r6 + 0x1a)
   18: r1 = be32 r1
   19: *(u32 *)(r8 + 0x0) = w1
   20: r1 = r6
   21: r2 = r7
   22: call HeaderReads.Scribble
   23: w1 = *(u32 *)(r10 - 0x8)
   24: r1 = be32 r1
   25: *(u32 *)(r8 + 0x4) = w1
   26: w1 = *(u32 *)(r6 + 0x1a)
   27: r1 = be32 r1
   28: *(u32 *)(r8 + 0x8) = w1
   29: *(u32 *)(r8 + 0xc) = 0x1
   30: w0 = 0x1
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 10: MapFd seen
        ; insn 22: Call HeaderReads.Scribble

HeaderReads.AfterACallThatMoves:  ; 40 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x18
    6: w1 = *(u32 *)(r7 + 0x1a)
    7: *(u32 *)(r10 - 0x8) = w1
    8: *(u32 *)(r10 - 0x10) = 0x0
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: r8 = r0
   15: if r8 == 0x0 goto +0x16
   16: w1 = *(u32 *)(r7 + 0x1a)
   17: r1 = be32 r1
   18: *(u32 *)(r8 + 0x0) = w1
   19: r1 = r6
   20: call HeaderReads.Shift
   21: if r0 != 0x0 goto +0x10
   22: w1 = *(u32 *)(r10 - 0x8)
   23: r1 = be32 r1
   24: *(u32 *)(r8 + 0x4) = w1
   25: w1 = *(u32 *)(r6 + 0x0)
   26: w2 = *(u32 *)(r6 + 0x4)
   27: r3 = r1
   28: r3 += 0x22
   29: if r3 <= r2 goto +0x2
   30: w0 = 0x2
   31: exit
   32: w1 = *(u32 *)(r1 + 0x1a)
   33: r1 = be32 r1
   34: *(u32 *)(r8 + 0x8) = w1
   35: *(u32 *)(r8 + 0xc) = 0x1
   36: w0 = 0x1
   37: exit
   38: w0 = 0x0
   39: exit
        ; insn 9: MapFd seen
        ; insn 20: Call HeaderReads.Shift

HeaderReads.AcrossACallThatLeavesThePacketAlone:  ; 30 slots, stack 8 bytes (0 spilled)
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
   14: if r7 == 0x0 goto +0xd
   15: w2 = *(u32 *)(r6 + 0x1a)
   16: r2 = be32 r2
   17: r1 = r7
   18: call HeaderReads.Note
   19: w1 = *(u32 *)(r6 + 0x1a)
   20: r1 = be32 r1
   21: *(u32 *)(r7 + 0x4) = w1
   22: w1 = *(u32 *)(r6 + 0x1e)
   23: r1 = be32 r1
   24: *(u32 *)(r7 + 0x8) = w1
   25: *(u32 *)(r7 + 0xc) = 0x1
   26: w0 = 0x1
   27: exit
   28: w0 = 0x0
   29: exit
        ; insn 8: MapFd seen
        ; insn 18: Call HeaderReads.Note

HeaderReads.WhenTheReadFails:  ; 30 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x14
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x22
   12: if r3 <= r2 goto +0x5
   13: *(u32 *)(r0 + 0x0) = 0x7
   14: *(u32 *)(r0 + 0x4) = 0x9
   15: *(u32 *)(r0 + 0xc) = 0x2
   16: w0 = 0x2
   17: exit
   18: w2 = *(u32 *)(r1 + 0x1a)
   19: r2 = be32 r2
   20: *(u32 *)(r0 + 0x0) = w2
   21: *(u32 *)(r0 + 0x4) = w2
   22: w1 = *(u32 *)(r1 + 0x1e)
   23: r1 = be32 r1
   24: *(u32 *)(r0 + 0x8) = w1
   25: *(u32 *)(r0 + 0xc) = 0x1
   26: w0 = 0x1
   27: exit
   28: w0 = 0x0
   29: exit
        ; insn 2: MapFd seen

HeaderReads.WhenTheHeaderIsHandedOn:  ; 45 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x22
    4: if r3 > r1 goto +0x7
    5: r1 = *(u64 *)(r2 + 0xe)
    6: *(u64 *)(r10 - 0x18) = r1
    7: r1 = *(u64 *)(r2 + 0x16)
    8: *(u64 *)(r10 - 0x10) = r1
    9: w1 = *(u32 *)(r2 + 0x1e)
   10: *(u32 *)(r10 - 0x8) = w1
   11: goto +0x2
   12: w0 = 0x2
   13: exit
   14: *(u32 *)(r10 - 0x20) = 0x0
   15: r1 = map[seen] ll
   17: r2 = r10
   18: r2 += -0x20
   19: call 0x1
   20: r6 = r0
   21: if r6 == 0x0 goto +0x15
   22: w1 = *(u32 *)(r10 - 0xc)
   23: r1 = be32 r1
   24: *(u32 *)(r6 + 0x0) = w1
   25: *(u32 *)(r10 - 0x20) = 0x0
   26: r1 = map[headers] ll
   28: r2 = r10
   29: r2 += -0x20
   30: r3 = r10
   31: r3 += -0x18
   32: r4 = 0x0
   33: call 0x2
   34: w1 = *(u32 *)(r10 - 0xc)
   35: r1 = be32 r1
   36: *(u32 *)(r6 + 0x4) = w1
   37: w1 = *(u32 *)(r10 - 0x8)
   38: r1 = be32 r1
   39: *(u32 *)(r6 + 0x8) = w1
   40: *(u32 *)(r6 + 0xc) = 0x1
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 15: MapFd seen
        ; insn 26: MapFd headers

HeaderReads.WhenTheResultsAreCombined:  ; 56 slots, stack 48 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0xe
    4: if r3 > r1 goto +0x8
    5: r3 = *(u64 *)(r2 + 0x0)
    6: *(u64 *)(r10 - 0x10) = r3
    7: w3 = *(u32 *)(r2 + 0x8)
    8: *(u32 *)(r10 - 0x8) = w3
    9: w3 = *(u16 *)(r2 + 0xc)
   10: *(u16 *)(r10 - 0x4) = w3
   11: w6 = 0x1
   12: goto +0x4
   13: *(u64 *)(r10 - 0x10) = 0x0
   14: *(u32 *)(r10 - 0x8) = 0x0
   15: *(u16 *)(r10 - 0x4) = 0x0
   16: w6 = 0x0
   17: r3 = r2
   18: r3 += 0x22
   19: if r3 > r1 goto +0x8
   20: r1 = *(u64 *)(r2 + 0xe)
   21: *(u64 *)(r10 - 0x28) = r1
   22: r1 = *(u64 *)(r2 + 0x16)
   23: *(u64 *)(r10 - 0x20) = r1
   24: w1 = *(u32 *)(r2 + 0x1e)
   25: *(u32 *)(r10 - 0x18) = w1
   26: w7 = 0x1
   27: goto +0x4
   28: *(u64 *)(r10 - 0x28) = 0x0
   29: *(u64 *)(r10 - 0x20) = 0x0
   30: *(u32 *)(r10 - 0x18) = 0x0
   31: w7 = 0x0
   32: *(u32 *)(r10 - 0x30) = 0x0
   33: r1 = map[seen] ll
   35: r2 = r10
   36: r2 += -0x30
   37: call 0x1
   38: if r0 == 0x0 goto +0xf
   39: w1 = *(u32 *)(r10 - 0x1c)
   40: r1 = be32 r1
   41: *(u32 *)(r0 + 0x0) = w1
   42: *(u32 *)(r0 + 0x4) = w1
   43: w1 = *(u16 *)(r10 - 0x4)
   44: r1 = be16 r1
   45: *(u32 *)(r0 + 0x8) = w1
   46: w6 &= w7
   47: if w6 != 0x0 goto +0x2
   48: w1 = 0x2
   49: goto +0x1
   50: w1 = 0x1
   51: *(u32 *)(r0 + 0xc) = w1
   52: w0 = 0x1
   53: exit
   54: w0 = 0x0
   55: exit
        ; insn 33: MapFd seen

HeaderReads.Scribble:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r3 = r1
    1: r3 += 0x22
    2: if r3 > r2 goto +0x1
    3: *(u32 *)(r1 + 0x1a) = 0x4030201
    4: r0 = 0x0
    5: exit

HeaderReads.Shift:  ; 3 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x4
    1: call 0x2c
    2: exit

HeaderReads.Note:  ; 3 slots, stack 0 bytes (0 spilled)
    0: *(u32 *)(r1 + 0x0) = w2
    1: r0 = 0x0
    2: exit
