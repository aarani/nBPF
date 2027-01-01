object Nbpf.Compiler.Fixtures.HeaderReads

HeaderReads.OnlyFields:  ; 32 slots, stack 8 bytes (0 spilled)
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
   13: r1 = r0
   14: if r1 == 0x0 goto +0xf
   15: w2 = *(u32 *)(r6 + 0x1a)
   16: w2 = w2
   17: r2 = be32 r2
   18: *(u32 *)(r1 + 0x0) = w2
   19: w2 = *(u32 *)(r6 + 0x1a)
   20: w2 = w2
   21: r2 = be32 r2
   22: *(u32 *)(r1 + 0x4) = w2
   23: w2 = *(u32 *)(r6 + 0x1e)
   24: w2 = w2
   25: r2 = be32 r2
   26: *(u32 *)(r1 + 0x8) = w2
   27: *(u32 *)(r1 + 0xc) = 0x1
   28: w0 = 0x1
   29: exit
   30: w0 = 0x0
   31: exit
        ; insn 8: MapFd seen

HeaderReads.AfterAWrite:  ; 47 slots, stack 32 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r2 = r6
    3: r2 += 0x22
    4: if r2 > r1 goto +0x26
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
   20: r1 = r0
   21: if r1 == 0x0 goto +0x13
   22: w2 = *(u32 *)(r10 - 0xc)
   23: w2 = w2
   24: r2 = be32 r2
   25: *(u32 *)(r1 + 0x0) = w2
   26: w2 = 0x1020304
   27: w2 = w2
   28: r2 = be32 r2
   29: *(u32 *)(r6 + 0x1a) = w2
   30: w2 = *(u32 *)(r10 - 0xc)
   31: w2 = w2
   32: r2 = be32 r2
   33: *(u32 *)(r1 + 0x4) = w2
   34: w2 = *(u32 *)(r6 + 0x1a)
   35: w2 = w2
   36: r2 = be32 r2
   37: *(u32 *)(r1 + 0x8) = w2
   38: *(u32 *)(r1 + 0xc) = 0x1
   39: w0 = 0x1
   40: exit
   41: w0 = 0x0
   42: exit
   43: *(u64 *)(r10 - 0x18) = 0x0
   44: *(u64 *)(r10 - 0x10) = 0x0
   45: *(u32 *)(r10 - 0x8) = 0x0
   46: goto -0x23
        ; insn 15: MapFd seen

HeaderReads.AfterARawWrite:  ; 61 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: w1 = *(u32 *)(r6 + 0x4)
    3: r2 = r7
    4: r2 += 0x22
    5: if r2 > r1 goto +0x33
    6: r1 = *(u64 *)(r7 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r1
    8: r1 = *(u64 *)(r7 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r1
   10: w1 = *(u32 *)(r7 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x2
   14: exit
   15: *(u32 *)(r10 - 0x20) = 0x0
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x20
   20: call 0x1
   21: r1 = r0
   22: if r1 == 0x0 goto +0x20
   23: w2 = *(u32 *)(r10 - 0xc)
   24: w2 = w2
   25: r2 = be32 r2
   26: *(u32 *)(r1 + 0x0) = w2
   27: r2 = r7
   28: r3 = 0x22
   29: r4 = r2
   30: r4 += r3
   31: w3 = *(u32 *)(r6 + 0x4)
   32: if r4 <= r3 goto +0x2
   33: w0 = 0x2
   34: exit
   35: r3 = 0x1a
   36: r4 = r2
   37: r4 += r3
   38: w3 = 0x1020304
   39: w3 = w3
   40: r3 = be32 r3
   41: *(u32 *)(r4 + 0x0) = w3
   42: w3 = *(u32 *)(r10 - 0xc)
   43: w3 = w3
   44: r3 = be32 r3
   45: *(u32 *)(r1 + 0x4) = w3
   46: r3 = 0x1a
   47: r2 += r3
   48: w2 = *(u32 *)(r2 + 0x0)
   49: w2 = w2
   50: r2 = be32 r2
   51: *(u32 *)(r1 + 0x8) = w2
   52: *(u32 *)(r1 + 0xc) = 0x1
   53: w0 = 0x1
   54: exit
   55: w0 = 0x0
   56: exit
   57: *(u64 *)(r10 - 0x18) = 0x0
   58: *(u64 *)(r10 - 0x10) = 0x0
   59: *(u32 *)(r10 - 0x8) = 0x0
   60: goto -0x30
        ; insn 16: MapFd seen

HeaderReads.AfterTheHeadMoved:  ; 58 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x30
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x2
   14: exit
   15: *(u32 *)(r10 - 0x20) = 0x0
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x20
   20: call 0x1
   21: r7 = r0
   22: if r7 == 0x0 goto +0x1d
   23: w1 = *(u32 *)(r10 - 0xc)
   24: w1 = w1
   25: r1 = be32 r1
   26: *(u32 *)(r7 + 0x0) = w1
   27: r1 = r6
   28: r2 = 0x4
   29: call 0x2c
   30: r1 = r0
   31: if r1 != 0x0 goto +0x12
   32: w1 = *(u32 *)(r10 - 0xc)
   33: w1 = w1
   34: r1 = be32 r1
   35: *(u32 *)(r7 + 0x4) = w1
   36: w1 = *(u32 *)(r6 + 0x0)
   37: w2 = *(u32 *)(r6 + 0x4)
   38: r3 = r1
   39: r3 += 0x22
   40: if r3 <= r2 goto +0x2
   41: w0 = 0x2
   42: exit
   43: w1 = *(u32 *)(r1 + 0x1a)
   44: w1 = w1
   45: r1 = be32 r1
   46: *(u32 *)(r7 + 0x8) = w1
   47: *(u32 *)(r7 + 0xc) = 0x1
   48: w0 = 0x1
   49: exit
   50: w0 = 0x0
   51: exit
   52: w0 = 0x0
   53: exit
   54: *(u64 *)(r10 - 0x18) = 0x0
   55: *(u64 *)(r10 - 0x10) = 0x0
   56: *(u32 *)(r10 - 0x8) = 0x0
   57: goto -0x2d
        ; insn 16: MapFd seen

HeaderReads.AfterTcBytesWereStored:  ; 67 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x39
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x0
   14: exit
   15: *(u32 *)(r10 - 0x28) = 0x0
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x28
   20: call 0x1
   21: r7 = r0
   22: if r7 == 0x0 goto +0x26
   23: w1 = *(u32 *)(r10 - 0xc)
   24: w1 = w1
   25: r1 = be32 r1
   26: *(u32 *)(r7 + 0x0) = w1
   27: w1 = 0x1020304
   28: w1 = w1
   29: r1 = be32 r1
   30: *(u32 *)(r10 - 0x20) = w1
   31: r1 = 0x0
   32: r5 = r1
   33: r1 = r6
   34: r2 = 0x1a
   35: r3 = r10
   36: r3 += -0x20
   37: r4 = 0x4
   38: call 0x9
   39: r1 = r0
   40: if r1 != 0x0 goto +0x12
   41: w1 = *(u32 *)(r10 - 0xc)
   42: w1 = w1
   43: r1 = be32 r1
   44: *(u32 *)(r7 + 0x4) = w1
   45: w1 = *(u32 *)(r6 + 0x4c)
   46: w2 = *(u32 *)(r6 + 0x50)
   47: r3 = r1
   48: r3 += 0x22
   49: if r3 <= r2 goto +0x2
   50: w0 = 0x0
   51: exit
   52: w1 = *(u32 *)(r1 + 0x1a)
   53: w1 = w1
   54: r1 = be32 r1
   55: *(u32 *)(r7 + 0x8) = w1
   56: *(u32 *)(r7 + 0xc) = 0x1
   57: w0 = 0x2
   58: exit
   59: w0 = -0x1
   60: exit
   61: w0 = -0x1
   62: exit
   63: *(u64 *)(r10 - 0x18) = 0x0
   64: *(u64 *)(r10 - 0x10) = 0x0
   65: *(u32 *)(r10 - 0x8) = 0x0
   66: goto -0x36
        ; insn 16: MapFd seen

HeaderReads.AfterACallThatWrites:  ; 46 slots, stack 32 bytes (0 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0x22
    4: if r1 > r7 goto +0x25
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
   21: if r8 == 0x0 goto +0x12
   22: w1 = *(u32 *)(r10 - 0xc)
   23: w1 = w1
   24: r1 = be32 r1
   25: *(u32 *)(r8 + 0x0) = w1
   26: r1 = r6
   27: r2 = r7
   28: call HeaderReads.Scribble
   29: w1 = *(u32 *)(r10 - 0xc)
   30: w1 = w1
   31: r1 = be32 r1
   32: *(u32 *)(r8 + 0x4) = w1
   33: w1 = *(u32 *)(r6 + 0x1a)
   34: w1 = w1
   35: r1 = be32 r1
   36: *(u32 *)(r8 + 0x8) = w1
   37: *(u32 *)(r8 + 0xc) = 0x1
   38: w0 = 0x1
   39: exit
   40: w0 = 0x0
   41: exit
   42: *(u64 *)(r10 - 0x18) = 0x0
   43: *(u64 *)(r10 - 0x10) = 0x0
   44: *(u32 *)(r10 - 0x8) = 0x0
   45: goto -0x22
        ; insn 15: MapFd seen
        ; insn 28: Call HeaderReads.Scribble

HeaderReads.AfterACallThatMoves:  ; 57 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: w2 = *(u32 *)(r6 + 0x4)
    3: r3 = r1
    4: r3 += 0x22
    5: if r3 > r2 goto +0x2f
    6: r2 = *(u64 *)(r1 + 0xe)
    7: *(u64 *)(r10 - 0x18) = r2
    8: r2 = *(u64 *)(r1 + 0x16)
    9: *(u64 *)(r10 - 0x10) = r2
   10: w1 = *(u32 *)(r1 + 0x1e)
   11: *(u32 *)(r10 - 0x8) = w1
   12: goto +0x2
   13: w0 = 0x2
   14: exit
   15: *(u32 *)(r10 - 0x20) = 0x0
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x20
   20: call 0x1
   21: r7 = r0
   22: if r7 == 0x0 goto +0x1c
   23: w1 = *(u32 *)(r10 - 0xc)
   24: w1 = w1
   25: r1 = be32 r1
   26: *(u32 *)(r7 + 0x0) = w1
   27: r1 = r6
   28: call HeaderReads.Shift
   29: r1 = r0
   30: if r1 != 0x0 goto +0x12
   31: w1 = *(u32 *)(r10 - 0xc)
   32: w1 = w1
   33: r1 = be32 r1
   34: *(u32 *)(r7 + 0x4) = w1
   35: w1 = *(u32 *)(r6 + 0x0)
   36: w2 = *(u32 *)(r6 + 0x4)
   37: r3 = r1
   38: r3 += 0x22
   39: if r3 <= r2 goto +0x2
   40: w0 = 0x2
   41: exit
   42: w1 = *(u32 *)(r1 + 0x1a)
   43: w1 = w1
   44: r1 = be32 r1
   45: *(u32 *)(r7 + 0x8) = w1
   46: *(u32 *)(r7 + 0xc) = 0x1
   47: w0 = 0x1
   48: exit
   49: w0 = 0x0
   50: exit
   51: w0 = 0x0
   52: exit
   53: *(u64 *)(r10 - 0x18) = 0x0
   54: *(u64 *)(r10 - 0x10) = 0x0
   55: *(u32 *)(r10 - 0x8) = 0x0
   56: goto -0x2c
        ; insn 16: MapFd seen
        ; insn 28: Call HeaderReads.Shift

HeaderReads.AcrossACallThatLeavesThePacketAlone:  ; 34 slots, stack 8 bytes (0 spilled)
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
   14: if r7 == 0x0 goto +0x11
   15: w1 = *(u32 *)(r6 + 0x1a)
   16: w1 = w1
   17: r1 = be32 r1
   18: r2 = r1
   19: r1 = r7
   20: call HeaderReads.Note
   21: w1 = *(u32 *)(r6 + 0x1a)
   22: w1 = w1
   23: r1 = be32 r1
   24: *(u32 *)(r7 + 0x4) = w1
   25: w1 = *(u32 *)(r6 + 0x1e)
   26: w1 = w1
   27: r1 = be32 r1
   28: *(u32 *)(r7 + 0x8) = w1
   29: *(u32 *)(r7 + 0xc) = 0x1
   30: w0 = 0x1
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 8: MapFd seen
        ; insn 20: Call HeaderReads.Note

HeaderReads.WhenTheReadFails:  ; 42 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1f
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x22
   13: if r4 <= r3 goto +0xb
   14: w3 = 0x0
   15: w3 = w3
   16: r3 = be32 r3
   17: w3 += 0x7
   18: *(u32 *)(r1 + 0x0) = w3
   19: w3 = 0x0
   20: w3 += 0x9
   21: *(u32 *)(r1 + 0x4) = w3
   22: *(u32 *)(r1 + 0xc) = 0x2
   23: w0 = 0x2
   24: exit
   25: w3 = *(u32 *)(r2 + 0x1a)
   26: w3 = w3
   27: r3 = be32 r3
   28: *(u32 *)(r1 + 0x0) = w3
   29: w3 = *(u32 *)(r2 + 0x1a)
   30: w3 = w3
   31: r3 = be32 r3
   32: *(u32 *)(r1 + 0x4) = w3
   33: w2 = *(u32 *)(r2 + 0x1e)
   34: w2 = w2
   35: r2 = be32 r2
   36: *(u32 *)(r1 + 0x8) = w2
   37: *(u32 *)(r1 + 0xc) = 0x1
   38: w0 = 0x1
   39: exit
   40: w0 = 0x0
   41: exit
        ; insn 2: MapFd seen

HeaderReads.WhenTheHeaderIsHandedOn:  ; 53 slots, stack 32 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x22
    4: if r3 > r1 goto +0x2c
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
   21: if r6 == 0x0 goto +0x19
   22: w1 = *(u32 *)(r10 - 0xc)
   23: w1 = w1
   24: r1 = be32 r1
   25: *(u32 *)(r6 + 0x0) = w1
   26: r1 = 0x0
   27: *(u32 *)(r10 - 0x20) = 0x0
   28: r4 = r1
   29: r1 = map[headers] ll
   31: r2 = r10
   32: r2 += -0x20
   33: r3 = r10
   34: r3 += -0x18
   35: call 0x2
   36: w1 = *(u32 *)(r10 - 0xc)
   37: w1 = w1
   38: r1 = be32 r1
   39: *(u32 *)(r6 + 0x4) = w1
   40: w1 = *(u32 *)(r10 - 0x8)
   41: w1 = w1
   42: r1 = be32 r1
   43: *(u32 *)(r6 + 0x8) = w1
   44: *(u32 *)(r6 + 0xc) = 0x1
   45: w0 = 0x1
   46: exit
   47: w0 = 0x0
   48: exit
   49: *(u64 *)(r10 - 0x18) = 0x0
   50: *(u64 *)(r10 - 0x10) = 0x0
   51: *(u32 *)(r10 - 0x8) = 0x0
   52: goto -0x29
        ; insn 15: MapFd seen
        ; insn 29: MapFd headers

HeaderReads.WhenTheResultsAreCombined:  ; 64 slots, stack 48 bytes (0 spilled)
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
   38: r1 = r0
   39: if r1 == 0x0 goto +0x16
   40: w2 = *(u32 *)(r10 - 0x1c)
   41: w2 = w2
   42: r2 = be32 r2
   43: *(u32 *)(r1 + 0x0) = w2
   44: w2 = *(u32 *)(r10 - 0x1c)
   45: w2 = w2
   46: r2 = be32 r2
   47: *(u32 *)(r1 + 0x4) = w2
   48: w2 = *(u16 *)(r10 - 0x4)
   49: w2 = w2
   50: r2 = be16 r2
   51: *(u32 *)(r1 + 0x8) = w2
   52: r2 = r6
   53: w2 &= w7
   54: if w2 != 0x0 goto +0x2
   55: w2 = 0x2
   56: goto +0x2
   57: w3 = 0x1
   58: r2 = r3
   59: *(u32 *)(r1 + 0xc) = w2
   60: w0 = 0x1
   61: exit
   62: w0 = 0x0
   63: exit
        ; insn 33: MapFd seen

HeaderReads.Scribble:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: r3 = r2
    4: r3 += 0x22
    5: if r3 > r1 goto +0x4
    6: w1 = 0x1020304
    7: w1 = w1
    8: r1 = be32 r1
    9: *(u32 *)(r2 + 0x1a) = w1
   10: r0 = 0x0
   11: exit

HeaderReads.Shift:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x4
    1: call 0x2c
    2: r1 = r0
    3: r0 = r1
    4: exit

HeaderReads.Note:  ; 3 slots, stack 0 bytes (0 spilled)
    0: *(u32 *)(r1 + 0x0) = w2
    1: r0 = 0x0
    2: exit
