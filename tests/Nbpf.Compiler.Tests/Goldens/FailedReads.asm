object Nbpf.Compiler.Fixtures.FailedReads

FailedReads.OverAnAssignedLocal:  ; 15 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x3ec
    4: if r3 > r1 goto +0x3
    5: w1 = *(u32 *)(r2 + 0x3e8)
    6: *(u32 *)(r10 - 0x8) = w1
    7: goto +0x1
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r10 - 0x8)
   10: if w1 != 0x0 goto +0x2
   11: w0 = 0x1
   12: exit
   13: w0 = 0x2
   14: exit

FailedReads.IntoANewLocal:  ; 18 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x3ec
    4: if r3 > r1 goto +0x4
    5: w1 = *(u32 *)(r2 + 0x3e8)
    6: *(u32 *)(r10 - 0x8) = w1
    7: w1 = 0x1
    8: goto +0x2
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: w1 = 0x0
   11: w2 = *(u32 *)(r10 - 0x8)
   12: if w2 != 0x0 goto +0x3
   13: if w1 != 0x0 goto +0x2
   14: w0 = 0x1
   15: exit
   16: w0 = 0x2
   17: exit

FailedReads.IntoAStruct:  ; 66 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x3f7
    4: if r3 > r1 goto +0x38
    5: r1 = *(u64 *)(r2 + 0x3e8)
    6: *(u64 *)(r10 - 0x10) = r1
    7: w1 = *(u32 *)(r2 + 0x3f0)
    8: *(u32 *)(r10 - 0x8) = w1
    9: w1 = *(u16 *)(r2 + 0x3f4)
   10: *(u16 *)(r10 - 0x4) = w1
   11: w1 = *(u8 *)(r2 + 0x3f6)
   12: *(u8 *)(r10 - 0x2) = w1
   13: goto +0x2d
   14: w1 = *(u8 *)(r10 - 0x10)
   15: if w1 != 0x0 goto +0x29
   16: w1 = *(u8 *)(r10 - 0xf)
   17: w2 = *(u8 *)(r10 - 0xe)
   18: w2 <<= 0x8
   19: w1 |= w2
   20: if w1 != 0x0 goto +0x24
   21: w1 = *(u8 *)(r10 - 0xd)
   22: w2 = *(u8 *)(r10 - 0xc)
   23: w2 <<= 0x8
   24: w1 |= w2
   25: w2 = *(u8 *)(r10 - 0xb)
   26: w3 = *(u8 *)(r10 - 0xa)
   27: w3 <<= 0x8
   28: w2 |= w3
   29: w2 <<= 0x10
   30: w1 |= w2
   31: if w1 != 0x0 goto +0x19
   32: w1 = *(u8 *)(r10 - 0x9)
   33: w2 = *(u8 *)(r10 - 0x8)
   34: w2 <<= 0x8
   35: w1 |= w2
   36: w2 = *(u8 *)(r10 - 0x7)
   37: w3 = *(u8 *)(r10 - 0x6)
   38: w3 <<= 0x8
   39: w2 |= w3
   40: w2 <<= 0x10
   41: w1 |= w2
   42: w2 = *(u8 *)(r10 - 0x5)
   43: w3 = *(u8 *)(r10 - 0x4)
   44: w3 <<= 0x8
   45: w2 |= w3
   46: w3 = *(u8 *)(r10 - 0x3)
   47: w4 = *(u8 *)(r10 - 0x2)
   48: w4 <<= 0x8
   49: w3 |= w4
   50: w3 <<= 0x10
   51: w2 |= w3
   52: r2 <<= 0x20
   53: r1 |= r2
   54: if r1 != 0x0 goto +0x2
   55: w0 = 0x1
   56: exit
   57: w0 = 0x2
   58: exit
   59: w0 = 0x0
   60: exit
   61: *(u64 *)(r10 - 0x10) = 0x0
   62: *(u32 *)(r10 - 0x8) = 0x0
   63: *(u16 *)(r10 - 0x4) = 0x0
   64: *(u8 *)(r10 - 0x2) = 0x0
   65: goto -0x34

FailedReads.IntoAField:  ; 27 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u32 *)(r10 - 0x10) = 0x1
    3: *(u32 *)(r10 - 0xc) = 0x2
    4: *(u32 *)(r10 - 0x8) = 0x3
    5: w2 = *(u32 *)(r1 + 0x0)
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r3 = r2
    8: r3 += 0x3ec
    9: if r3 > r1 goto +0xf
   10: w1 = *(u32 *)(r2 + 0x3e8)
   11: *(u32 *)(r10 - 0xc) = w1
   12: goto +0xa
   13: w1 = *(u32 *)(r10 - 0x10)
   14: if w1 != 0x1 goto +0x6
   15: w1 = *(u32 *)(r10 - 0xc)
   16: if w1 != 0x0 goto +0x4
   17: w1 = *(u32 *)(r10 - 0x8)
   18: if w1 != 0x3 goto +0x2
   19: w0 = 0x1
   20: exit
   21: w0 = 0x2
   22: exit
   23: w0 = 0x0
   24: exit
   25: *(u32 *)(r10 - 0xc) = 0x0
   26: goto -0xe

FailedReads.IntoAMapValue:  ; 33 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[kept] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x12
    8: *(u8 *)(r0 + 0x0) = 0x1
    9: *(u64 *)(r0 + 0x7) = 0x4
   10: w1 = *(u32 *)(r6 + 0x0)
   11: w2 = *(u32 *)(r6 + 0x4)
   12: r3 = r1
   13: r3 += 0x3f7
   14: if r3 > r2 goto +0xd
   15: r2 = *(u64 *)(r1 + 0x3e8)
   16: *(u64 *)(r0 + 0x0) = r2
   17: w2 = *(u32 *)(r1 + 0x3f0)
   18: *(u32 *)(r0 + 0x8) = w2
   19: w2 = *(u16 *)(r1 + 0x3f4)
   20: *(u16 *)(r0 + 0xc) = w2
   21: w1 = *(u8 *)(r1 + 0x3f6)
   22: *(u8 *)(r0 + 0xe) = w1
   23: goto +0x2
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
   28: *(u64 *)(r0 + 0x0) = 0x0
   29: *(u32 *)(r0 + 0x8) = 0x0
   30: *(u16 *)(r0 + 0xc) = 0x0
   31: *(u8 *)(r0 + 0xe) = 0x0
   32: goto -0x9
        ; insn 2: MapFd kept
