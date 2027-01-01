object Nbpf.Compiler.Fixtures.HeaderReads

HeaderReads.OnlyFields:  ; 28 slots, stack 8 bytes (0 spilled)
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
   14: w1 = *(u32 *)(r6 + 0x1a)
   15: r1 = be32 r1
   16: *(u32 *)(r0 + 0x0) = w1
   17: w1 = *(u32 *)(r6 + 0x1a)
   18: r1 = be32 r1
   19: *(u32 *)(r0 + 0x4) = w1
   20: w1 = *(u32 *)(r6 + 0x1e)
   21: r1 = be32 r1
   22: *(u32 *)(r0 + 0x8) = w1
   23: *(u32 *)(r0 + 0xc) = 0x1
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 8: MapFd seen

HeaderReads.AfterAWrite:  ; 36 slots, stack 32 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 > r1 goto +0x7
    5: r1 = *(u64 *)(r6 + 0xe)
    6: *(u64 *)(r10 - 0x18) = r1
    7: r1 = *(u64 *)(r6 + 0x16)
    8: *(u64 *)(r10 - 0x10) = r1
    9: w1 = *(u32 *)(r6 + 0x1e)
   10: *(u32 *)(r10 - 0x8) = w1
   11: goto +0x2
   12: w0 = 0x2
   13: exit
   14: *(u32 *)(r10 - 0x20) = 0x0
   15: r1 = map[seen] ll
   17: r2 = r10
   18: r2 += -0x20
   19: call 0x1
   20: if r0 == 0x0 goto +0xd
   21: w1 = *(u32 *)(r10 - 0xc)
   22: r1 = be32 r1
   23: *(u32 *)(r0 + 0x0) = w1
   24: *(u32 *)(r6 + 0x1a) = 0x4030201
   25: w1 = *(u32 *)(r10 - 0xc)
   26: r1 = be32 r1
   27: *(u32 *)(r0 + 0x4) = w1
   28: w1 = *(u32 *)(r6 + 0x1a)
   29: r1 = be32 r1
   30: *(u32 *)(r0 + 0x8) = w1
   31: *(u32 *)(r0 + 0xc) = 0x1
   32: w0 = 0x1
   33: exit
   34: w0 = 0x0
   35: exit
        ; insn 15: MapFd seen

HeaderReads.AfterARawWrite:  ; 40 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x14
    6: r1 = *(u64 *)(r7 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r1
    8: r1 = *(u64 *)(r7 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r1
   10: w1 = *(u32 *)(r7 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: *(u32 *)(r10 - 0x20) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x20
   17: call 0x1
   18: if r0 == 0x0 goto +0x13
   19: w1 = *(u32 *)(r10 - 0xc)
   20: r1 = be32 r1
   21: *(u32 *)(r0 + 0x0) = w1
   22: r1 = r7
   23: r1 += 0x22
   24: w2 = *(u32 *)(r6 + 0x4)
   25: if r1 <= r2 goto +0x2
   26: w0 = 0x2
   27: exit
   28: *(u32 *)(r7 + 0x1a) = 0x4030201
   29: w1 = *(u32 *)(r10 - 0xc)
   30: r1 = be32 r1
   31: *(u32 *)(r0 + 0x4) = w1
   32: w1 = *(u32 *)(r7 + 0x1a)
   33: r1 = be32 r1
   34: *(u32 *)(r0 + 0x8) = w1
   35: *(u32 *)(r0 + 0xc) = 0x1
   36: w0 = 0x1
   37: exit
   38: w0 = 0x0
   39: exit
        ; insn 13: MapFd seen

HeaderReads.AfterTheHeadMoved:  ; 45 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x1d
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: *(u32 *)(r10 - 0x20) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x20
   17: call 0x1
   18: r7 = r0
   19: if r7 == 0x0 goto +0x17
   20: w1 = *(u32 *)(r10 - 0xc)
   21: r1 = be32 r1
   22: *(u32 *)(r7 + 0x0) = w1
   23: r1 = r6
   24: r2 = 0x4
   25: call 0x2c
   26: if r0 != 0x0 goto +0x10
   27: w1 = *(u32 *)(r10 - 0xc)
   28: r1 = be32 r1
   29: *(u32 *)(r7 + 0x4) = w1
   30: w1 = *(u32 *)(r6 + 0x0)
   31: w2 = *(u32 *)(r6 + 0x4)
   32: r3 = r1
   33: r3 += 0x22
   34: if r3 <= r2 goto +0x2
   35: w0 = 0x2
   36: exit
   37: w1 = *(u32 *)(r1 + 0x1a)
   38: r1 = be32 r1
   39: *(u32 *)(r7 + 0x8) = w1
   40: *(u32 *)(r7 + 0xc) = 0x1
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 13: MapFd seen

HeaderReads.AfterTcBytesWereStored:  ; 50 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x22
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: *(u32 *)(r10 - 0x28) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x28
   17: call 0x1
   18: r7 = r0
   19: if r7 == 0x0 goto +0x1c
   20: w1 = *(u32 *)(r10 - 0xc)
   21: r1 = be32 r1
   22: *(u32 *)(r7 + 0x0) = w1
   23: *(u32 *)(r10 - 0x20) = 0x4030201
   24: r1 = r6
   25: r2 = 0x1a
   26: r3 = r10
   27: r3 += -0x20
   28: r4 = 0x4
   29: r5 = 0x0
   30: call 0x9
   31: if r0 != 0x0 goto +0x10
   32: w1 = *(u32 *)(r10 - 0xc)
   33: r1 = be32 r1
   34: *(u32 *)(r7 + 0x4) = w1
   35: w1 = *(u32 *)(r6 + 0x4c)
   36: w2 = *(u32 *)(r6 + 0x50)
   37: r3 = r1
   38: r3 += 0x22
   39: if r3 <= r2 goto +0x2
   40: w0 = 0x0
   41: exit
   42: w1 = *(u32 *)(r1 + 0x1a)
   43: r1 = be32 r1
   44: *(u32 *)(r7 + 0x8) = w1
   45: *(u32 *)(r7 + 0xc) = 0x1
   46: w0 = 0x2
   47: exit
   48: w0 = -0x1
   49: exit
        ; insn 13: MapFd seen

HeaderReads.AfterACallThatWrites:  ; 39 slots, stack 32 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0x22
    4: if r1 > r7 goto +0x7
    5: r1 = *(u64 *)(r6 + 0xe)
    6: *(u64 *)(r10 - 0x18) = r1
    7: r1 = *(u64 *)(r6 + 0x16)
    8: *(u64 *)(r10 - 0x10) = r1
    9: w1 = *(u32 *)(r6 + 0x1e)
   10: *(u32 *)(r10 - 0x8) = w1
   11: goto +0x2
   12: w0 = 0x2
   13: exit
   14: *(u32 *)(r10 - 0x20) = 0x0
   15: r1 = map[seen] ll
   17: r2 = r10
   18: r2 += -0x20
   19: call 0x1
   20: r8 = r0
   21: if r8 == 0x0 goto +0xf
   22: w1 = *(u32 *)(r10 - 0xc)
   23: r1 = be32 r1
   24: *(u32 *)(r8 + 0x0) = w1
   25: r1 = r6
   26: r2 = r7
   27: call HeaderReads.Scribble
   28: w1 = *(u32 *)(r10 - 0xc)
   29: r1 = be32 r1
   30: *(u32 *)(r8 + 0x4) = w1
   31: w1 = *(u32 *)(r6 + 0x1a)
   32: r1 = be32 r1
   33: *(u32 *)(r8 + 0x8) = w1
   34: *(u32 *)(r8 + 0xc) = 0x1
   35: w0 = 0x1
   36: exit
   37: w0 = 0x0
   38: exit
        ; insn 15: MapFd seen
        ; insn 27: Call HeaderReads.Scribble

HeaderReads.AfterACallThatMoves:  ; 44 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x1c
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: *(u32 *)(r10 - 0x20) = 0x0
   13: r1 = map[seen] ll
   15: r2 = r10
   16: r2 += -0x20
   17: call 0x1
   18: r7 = r0
   19: if r7 == 0x0 goto +0x16
   20: w1 = *(u32 *)(r10 - 0xc)
   21: r1 = be32 r1
   22: *(u32 *)(r7 + 0x0) = w1
   23: r1 = r6
   24: call HeaderReads.Shift
   25: if r0 != 0x0 goto +0x10
   26: w1 = *(u32 *)(r10 - 0xc)
   27: r1 = be32 r1
   28: *(u32 *)(r7 + 0x4) = w1
   29: w1 = *(u32 *)(r6 + 0x0)
   30: w2 = *(u32 *)(r6 + 0x4)
   31: r3 = r1
   32: r3 += 0x22
   33: if r3 <= r2 goto +0x2
   34: w0 = 0x2
   35: exit
   36: w1 = *(u32 *)(r1 + 0x1a)
   37: r1 = be32 r1
   38: *(u32 *)(r7 + 0x8) = w1
   39: *(u32 *)(r7 + 0xc) = 0x1
   40: w0 = 0x1
   41: exit
   42: w0 = 0x0
   43: exit
        ; insn 13: MapFd seen
        ; insn 24: Call HeaderReads.Shift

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

HeaderReads.WhenTheReadFails:  ; 32 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x16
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
   21: w2 = *(u32 *)(r1 + 0x1a)
   22: r2 = be32 r2
   23: *(u32 *)(r0 + 0x4) = w2
   24: w1 = *(u32 *)(r1 + 0x1e)
   25: r1 = be32 r1
   26: *(u32 *)(r0 + 0x8) = w1
   27: *(u32 *)(r0 + 0xc) = 0x1
   28: w0 = 0x1
   29: exit
   30: w0 = 0x0
   31: exit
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

HeaderReads.WhenTheResultsAreCombined:  ; 58 slots, stack 48 bytes (0 spilled)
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
   38: if r0 == 0x0 goto +0x11
   39: w1 = *(u32 *)(r10 - 0x1c)
   40: r1 = be32 r1
   41: *(u32 *)(r0 + 0x0) = w1
   42: w1 = *(u32 *)(r10 - 0x1c)
   43: r1 = be32 r1
   44: *(u32 *)(r0 + 0x4) = w1
   45: w1 = *(u16 *)(r10 - 0x4)
   46: r1 = be16 r1
   47: *(u32 *)(r0 + 0x8) = w1
   48: w6 &= w7
   49: if w6 != 0x0 goto +0x2
   50: w1 = 0x2
   51: goto +0x1
   52: w1 = 0x1
   53: *(u32 *)(r0 + 0xc) = w1
   54: w0 = 0x1
   55: exit
   56: w0 = 0x0
   57: exit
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
