object Nbpf.Compiler.Fixtures.SelftestPktAccess

SelftestPktAccess.TestPktAccess:  ; 83 slots, stack 16 bytes (16 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x50)
    2: w8 = *(u32 *)(r6 + 0x4c)
    3: w0 = 0x0
    4: *(u64 *)(r10 - 0x8) = r0
    5: w0 = 0xff
    6: *(u64 *)(r10 - 0x10) = r0
    7: r1 = r8
    8: r1 += 0xe
    9: if r1 > r7 goto +0x47
   10: w1 = *(u16 *)(r8 + 0xc)
   11: if w1 != 0x8 goto +0xe
   12: r9 = r8
   13: r9 += 0xe
   14: r1 = r9
   15: r1 += 0x14
   16: if r1 > r7 goto +0x40
   17: w1 = *(u8 *)(r8 + 0xe)
   18: w1 &= 0xf
   19: r1 *= 0x4
   20: w0 = *(u8 *)(r8 + 0x17)
   21: *(u64 *)(r10 - 0x10) = r0
   22: r9 += r1
   23: w0 = 0x1
   24: *(u64 *)(r10 - 0x8) = r0
   25: goto +0xe
   26: w1 = *(u16 *)(r8 + 0xc)
   27: if w1 == 0xdd86 goto +0x2
   28: r9 = r8
   29: goto +0xa
   30: r9 = r8
   31: r9 += 0xe
   32: r1 = r9
   33: r1 += 0x28
   34: if r1 > r7 goto +0x2e
   35: w0 = *(u8 *)(r8 + 0x14)
   36: *(u64 *)(r10 - 0x10) = r0
   37: r9 += 0x28
   38: w0 = 0x1
   39: *(u64 *)(r10 - 0x8) = r0
   40: r1 = r6
   41: call SelftestPktAccess.Subprog1
   42: w2 = *(u32 *)(r6 + 0x0)
   43: w2 *= 0x2
   44: if w0 != w2 goto +0x24
   45: r2 = r6
   46: r1 = 0x2
   47: call SelftestPktAccess.Subprog2
   48: w2 = *(u32 *)(r6 + 0x0)
   49: w2 *= 0x2
   50: if w0 != w2 goto +0x1e
   51: r2 = r6
   52: r1 = 0x3
   53: call SelftestPktAccess.Subprog3
   54: w2 = *(u32 *)(r6 + 0x0)
   55: w2 *= 0x3
   56: w3 = *(u32 *)(r6 + 0x28)
   57: w2 *= w3
   58: if w0 != w2 goto +0x16
   59: r0 = *(u64 *)(r10 - 0x8)
   60: if w0 == 0x0 goto +0x12
   61: r1 = r9
   62: r1 -= r8
   63: w2 = w1
   64: r1 = r6
   65: call SelftestPktAccess.WriteSubprog
   66: if w0 != 0x0 goto +0xe
   67: r1 = r9
   68: r1 += 0x14
   69: if r1 > r7 goto +0xb
   70: r0 = *(u64 *)(r10 - 0x10)
   71: if w0 != 0x6 goto +0x9
   72: r1 = r9
   73: r1 += 0x12
   74: if r1 > r7 goto +0x6
   75: w1 = *(u16 *)(r9 + 0x12)
   76: if w1 != 0x7b00 goto +0x2
   77: w0 = 0x0
   78: exit
   79: w0 = -0x1
   80: exit
   81: w0 = 0x2
   82: exit
        ; insn 41: Call SelftestPktAccess.Subprog1
        ; insn 47: Call SelftestPktAccess.Subprog2
        ; insn 53: Call SelftestPktAccess.Subprog3
        ; insn 65: Call SelftestPktAccess.WriteSubprog

SelftestPktAccess.Subprog1:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w0 = *(u32 *)(r1 + 0x0)
    1: w0 *= 0x2
    2: exit

SelftestPktAccess.Subprog2:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w0 = *(u32 *)(r2 + 0x0)
    1: w0 *= w1
    2: exit

SelftestPktAccess.Subprog3:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: r1 = r7
    3: call SelftestPktAccess.GetSkbLen
    4: r8 = r0
    5: r1 = 0x7b
    6: call SelftestPktAccess.GetConstant
    7: r1 = r6
    8: r2 = r7
    9: r3 = r0
   10: call SelftestPktAccess.GetSkbIfindex
   11: w8 *= w0
   12: r0 = r8
   13: exit
        ; insn 3: Call SelftestPktAccess.GetSkbLen
        ; insn 6: Call SelftestPktAccess.GetConstant
        ; insn 10: Call SelftestPktAccess.GetSkbIfindex

SelftestPktAccess.GetSkbLen:  ; 52 slots, stack 384 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x180) = 0x0
    1: *(u64 *)(r10 - 0x178) = 0x0
    2: *(u64 *)(r10 - 0x170) = 0x0
    3: *(u64 *)(r10 - 0x168) = 0x0
    4: *(u64 *)(r10 - 0x160) = 0x0
    5: *(u64 *)(r10 - 0x158) = 0x0
    6: *(u64 *)(r10 - 0x150) = 0x0
    7: *(u64 *)(r10 - 0x148) = 0x0
    8: *(u64 *)(r10 - 0x140) = 0x0
    9: *(u64 *)(r10 - 0x138) = 0x0
   10: *(u64 *)(r10 - 0x130) = 0x0
   11: *(u64 *)(r10 - 0x128) = 0x0
   12: *(u64 *)(r10 - 0x120) = 0x0
   13: *(u64 *)(r10 - 0x118) = 0x0
   14: *(u64 *)(r10 - 0x110) = 0x0
   15: *(u64 *)(r10 - 0x108) = 0x0
   16: *(u64 *)(r10 - 0x100) = 0x0
   17: *(u64 *)(r10 - 0xf8) = 0x0
   18: *(u64 *)(r10 - 0xf0) = 0x0
   19: *(u64 *)(r10 - 0xe8) = 0x0
   20: *(u64 *)(r10 - 0xe0) = 0x0
   21: *(u64 *)(r10 - 0xd8) = 0x0
   22: *(u64 *)(r10 - 0xd0) = 0x0
   23: *(u64 *)(r10 - 0xc8) = 0x0
   24: *(u64 *)(r10 - 0xc0) = 0x0
   25: *(u64 *)(r10 - 0xb8) = 0x0
   26: *(u64 *)(r10 - 0xb0) = 0x0
   27: *(u64 *)(r10 - 0xa8) = 0x0
   28: *(u64 *)(r10 - 0xa0) = 0x0
   29: *(u64 *)(r10 - 0x98) = 0x0
   30: *(u64 *)(r10 - 0x90) = 0x0
   31: *(u64 *)(r10 - 0x88) = 0x0
   32: *(u64 *)(r10 - 0x80) = 0x0
   33: *(u64 *)(r10 - 0x78) = 0x0
   34: *(u64 *)(r10 - 0x70) = 0x0
   35: *(u64 *)(r10 - 0x68) = 0x0
   36: *(u64 *)(r10 - 0x60) = 0x0
   37: *(u64 *)(r10 - 0x58) = 0x0
   38: *(u64 *)(r10 - 0x50) = 0x0
   39: *(u64 *)(r10 - 0x48) = 0x0
   40: *(u64 *)(r10 - 0x40) = 0x0
   41: *(u64 *)(r10 - 0x38) = 0x0
   42: *(u64 *)(r10 - 0x30) = 0x0
   43: *(u64 *)(r10 - 0x28) = 0x0
   44: *(u64 *)(r10 - 0x20) = 0x0
   45: *(u64 *)(r10 - 0x18) = 0x0
   46: *(u64 *)(r10 - 0x10) = 0x0
   47: *(u64 *)(r10 - 0x8) = 0x0
   48: w0 = *(u32 *)(r1 + 0x0)
   49: w1 = *(u8 *)(r10 - 0x1)
   50: w0 += w1
   51: exit

SelftestPktAccess.GetConstant:  ; 3 slots, stack 0 bytes (0 spilled)
    0: r1 -= 0x7a
    1: w0 = w1
    2: exit

SelftestPktAccess.GetSkbIfindex:  ; 54 slots, stack 384 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x180) = 0x0
    1: *(u64 *)(r10 - 0x178) = 0x0
    2: *(u64 *)(r10 - 0x170) = 0x0
    3: *(u64 *)(r10 - 0x168) = 0x0
    4: *(u64 *)(r10 - 0x160) = 0x0
    5: *(u64 *)(r10 - 0x158) = 0x0
    6: *(u64 *)(r10 - 0x150) = 0x0
    7: *(u64 *)(r10 - 0x148) = 0x0
    8: *(u64 *)(r10 - 0x140) = 0x0
    9: *(u64 *)(r10 - 0x138) = 0x0
   10: *(u64 *)(r10 - 0x130) = 0x0
   11: *(u64 *)(r10 - 0x128) = 0x0
   12: *(u64 *)(r10 - 0x120) = 0x0
   13: *(u64 *)(r10 - 0x118) = 0x0
   14: *(u64 *)(r10 - 0x110) = 0x0
   15: *(u64 *)(r10 - 0x108) = 0x0
   16: *(u64 *)(r10 - 0x100) = 0x0
   17: *(u64 *)(r10 - 0xf8) = 0x0
   18: *(u64 *)(r10 - 0xf0) = 0x0
   19: *(u64 *)(r10 - 0xe8) = 0x0
   20: *(u64 *)(r10 - 0xe0) = 0x0
   21: *(u64 *)(r10 - 0xd8) = 0x0
   22: *(u64 *)(r10 - 0xd0) = 0x0
   23: *(u64 *)(r10 - 0xc8) = 0x0
   24: *(u64 *)(r10 - 0xc0) = 0x0
   25: *(u64 *)(r10 - 0xb8) = 0x0
   26: *(u64 *)(r10 - 0xb0) = 0x0
   27: *(u64 *)(r10 - 0xa8) = 0x0
   28: *(u64 *)(r10 - 0xa0) = 0x0
   29: *(u64 *)(r10 - 0x98) = 0x0
   30: *(u64 *)(r10 - 0x90) = 0x0
   31: *(u64 *)(r10 - 0x88) = 0x0
   32: *(u64 *)(r10 - 0x80) = 0x0
   33: *(u64 *)(r10 - 0x78) = 0x0
   34: *(u64 *)(r10 - 0x70) = 0x0
   35: *(u64 *)(r10 - 0x68) = 0x0
   36: *(u64 *)(r10 - 0x60) = 0x0
   37: *(u64 *)(r10 - 0x58) = 0x0
   38: *(u64 *)(r10 - 0x50) = 0x0
   39: *(u64 *)(r10 - 0x48) = 0x0
   40: *(u64 *)(r10 - 0x40) = 0x0
   41: *(u64 *)(r10 - 0x38) = 0x0
   42: *(u64 *)(r10 - 0x30) = 0x0
   43: *(u64 *)(r10 - 0x28) = 0x0
   44: *(u64 *)(r10 - 0x20) = 0x0
   45: *(u64 *)(r10 - 0x18) = 0x0
   46: *(u64 *)(r10 - 0x10) = 0x0
   47: *(u64 *)(r10 - 0x8) = 0x0
   48: w0 = *(u32 *)(r2 + 0x28)
   49: w0 *= w1
   50: w0 *= w3
   51: w1 = *(u8 *)(r10 - 0x1)
   52: w0 += w1
   53: exit

SelftestPktAccess.WriteSubprog:  ; 15 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u32 *)(r1 + 0x4c)
    1: w1 = *(u32 *)(r1 + 0x50)
    2: if w2 > 0x36 goto +0x5
    3: w2 = w2
    4: r3 += r2
    5: r2 = r3
    6: r2 += 0x14
    7: if r2 <= r1 goto +0x2
    8: w0 = -0x1
    9: exit
   10: w1 = *(u16 *)(r3 + 0x10)
   11: w1 += 0x1
   12: *(u16 *)(r3 + 0x10) = w1
   13: w0 = 0x0
   14: exit
