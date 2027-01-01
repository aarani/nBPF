object Nbpf.Compiler.Fixtures.CheckedOffsets

CheckedOffsets.AfterAComparison:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0x7
    5: w3 = *(u32 *)(r2 + 0xe)
    6: if w3 > 0x40 goto +0x5
    7: w3 += 0x12
    8: r2 += r3
    9: r3 = r2
   10: r3 += 0x1
   11: if r3 <= r1 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w1 = *(u8 *)(r2 + 0x0)
   15: w1 &= 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x3
   18: exit
   19: w0 = 0x1
   20: exit

CheckedOffsets.FieldCompared:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0x7
    5: w3 = *(u32 *)(r2 + 0xe)
    6: if w3 > 0x40 goto +0x5
    7: w3 += 0x12
    8: r2 += r3
    9: r3 = r2
   10: r3 += 0x1
   11: if r3 <= r1 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w1 = *(u8 *)(r2 + 0x0)
   15: w1 &= 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x3
   18: exit
   19: w0 = 0x1
   20: exit

CheckedOffsets.SumMadeFirst:  ; 23 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0x9
    5: w3 = *(u32 *)(r2 + 0xe)
    6: r4 = r3
    7: w4 += 0x12
    8: if w3 > 0x40 goto +0x5
    9: if w4 > 0xfffe goto +0x4
   10: r2 += r4
   11: r3 = r2
   12: r3 += 0x1
   13: if r3 <= r1 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w1 = *(u8 *)(r2 + 0x0)
   17: w1 &= 0x1
   18: if w1 != 0x0 goto +0x2
   19: w0 = 0x3
   20: exit
   21: w0 = 0x1
   22: exit

CheckedOffsets.MaskedAfterAComparison:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0x7
    5: w3 = *(u32 *)(r2 + 0xe)
    6: if w3 > 0x3f goto +0x5
    7: w3 += 0x12
    8: r2 += r3
    9: r3 = r2
   10: r3 += 0x1
   11: if r3 <= r1 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w1 = *(u8 *)(r2 + 0x0)
   15: w1 &= 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x3
   18: exit
   19: w0 = 0x1
   20: exit

CheckedOffsets.SignedComparison:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x10
    4: if r3 > r1 goto +0x7
    5: w3 = *(u16 *)(r2 + 0xe)
    6: if w3 s>= 0x64 goto +0x5
    7: w3 += 0x12
    8: r2 += r3
    9: r3 = r2
   10: r3 += 0x1
   11: if r3 <= r1 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w1 = *(u8 *)(r2 + 0x0)
   15: w1 &= 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x3
   18: exit
   19: w0 = 0x1
   20: exit

CheckedOffsets.AgainstAValue:  ; 26 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0xc
    5: r3 = r2
    6: r3 += 0x13
    7: if r3 > r1 goto +0x9
    8: w3 = *(u32 *)(r2 + 0xe)
    9: w4 = *(u8 *)(r2 + 0x12)
   10: if w3 > w4 goto +0x6
   11: w3 += 0x12
   12: if w3 > 0xfffe goto +0x4
   13: r2 += r3
   14: r3 = r2
   15: r3 += 0x1
   16: if r3 <= r1 goto +0x2
   17: w0 = 0x2
   18: exit
   19: w1 = *(u8 *)(r2 + 0x0)
   20: w1 &= 0x1
   21: if w1 != 0x0 goto +0x2
   22: w0 = 0x3
   23: exit
   24: w0 = 0x1
   25: exit

CheckedOffsets.Unbounded:  ; 21 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x12
    4: if r3 > r1 goto +0x7
    5: w3 = *(u32 *)(r2 + 0xe)
    6: w3 += 0x12
    7: if w3 > 0xfffe goto +0x4
    8: r2 += r3
    9: r3 = r2
   10: r3 += 0x1
   11: if r3 <= r1 goto +0x2
   12: w0 = 0x2
   13: exit
   14: w1 = *(u8 *)(r2 + 0x0)
   15: w1 &= 0x1
   16: if w1 != 0x0 goto +0x2
   17: w0 = 0x3
   18: exit
   19: w0 = 0x1
   20: exit

CheckedOffsets.KeptAcrossACall:  ; 97 slots, stack 32 bytes (24 spilled)
    0: w6 = *(u32 *)(r1 + 0x0)
    1: w7 = *(u32 *)(r1 + 0x4)
    2: r1 = r6
    3: r1 += 0x12
    4: if r1 > r7 goto +0x5a
    5: r1 = r6
    6: r1 += 0x16
    7: if r1 > r7 goto +0x57
    8: r1 = r6
    9: r1 += 0x1a
   10: if r1 > r7 goto +0x54
   11: r1 = r6
   12: r1 += 0x1e
   13: if r1 > r7 goto +0x51
   14: r1 = r6
   15: r1 += 0x22
   16: if r1 > r7 goto +0x4e
   17: w8 = *(u32 *)(r6 + 0xe)
   18: w9 = *(u32 *)(r6 + 0x12)
   19: w0 = *(u32 *)(r6 + 0x16)
   20: *(u64 *)(r10 - 0x10) = r0
   21: w0 = *(u32 *)(r6 + 0x1a)
   22: *(u64 *)(r10 - 0x18) = r0
   23: w0 = *(u32 *)(r6 + 0x1e)
   24: *(u64 *)(r10 - 0x20) = r0
   25: if w8 > 0x8 goto +0x45
   26: if w9 > 0x8 goto +0x44
   27: r0 = *(u64 *)(r10 - 0x10)
   28: if w0 > 0x8 goto +0x42
   29: r0 = *(u64 *)(r10 - 0x18)
   30: if w0 > 0x8 goto +0x40
   31: r0 = *(u64 *)(r10 - 0x20)
   32: if w0 > 0x8 goto +0x3e
   33: *(u32 *)(r10 - 0x8) = 0x0
   34: r1 = map[calls] ll
   36: r2 = r10
   37: r2 += -0x8
   38: call 0x1
   39: if r0 == 0x0 goto +0x35
   40: w2 = *(u32 *)(r0 + 0x0)
   41: w2 += 0x1
   42: *(u32 *)(r0 + 0x0) = w2
   43: w8 += 0x22
   44: r1 = r6
   45: r1 += r8
   46: r2 = r1
   47: r2 += 0x1
   48: if r2 > r7 goto +0x2e
   49: w9 += 0x22
   50: r2 = r6
   51: r2 += r9
   52: r3 = r2
   53: r3 += 0x1
   54: if r3 > r7 goto +0x28
   55: r0 = *(u64 *)(r10 - 0x10)
   56: w0 += 0x22
   57: r3 = r6
   58: if w0 > 0xfffe goto +0x24
   59: r3 += r0
   60: r4 = r3
   61: r4 += 0x1
   62: if r4 > r7 goto +0x20
   63: r0 = *(u64 *)(r10 - 0x18)
   64: w0 += 0x22
   65: r4 = r6
   66: if w0 > 0xfffe goto +0x1c
   67: r4 += r0
   68: r8 = r4
   69: r8 += 0x1
   70: if r8 > r7 goto +0x18
   71: r0 = *(u64 *)(r10 - 0x20)
   72: w0 += 0x22
   73: if w0 > 0xfffe goto +0x15
   74: r6 += r0
   75: r8 = r6
   76: r8 += 0x1
   77: if r8 > r7 goto +0x11
   78: w1 = *(u8 *)(r1 + 0x0)
   79: w2 = *(u8 *)(r2 + 0x0)
   80: w1 += w2
   81: w2 = *(u8 *)(r3 + 0x0)
   82: w1 += w2
   83: w2 = *(u8 *)(r4 + 0x0)
   84: w1 += w2
   85: w2 = *(u8 *)(r6 + 0x0)
   86: w1 += w2
   87: w1 &= 0x1
   88: if w1 != 0x0 goto +0x2
   89: w0 = 0x3
   90: exit
   91: w0 = 0x1
   92: exit
   93: w0 = 0x0
   94: exit
   95: w0 = 0x2
   96: exit
        ; insn 34: MapFd calls
