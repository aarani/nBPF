object Nbpf.Compiler.Fixtures.StackArithmetic

StackArithmetic.ByAConstant:  ; 8 slots, stack 8 bytes (0 spilled)
    0: r1 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r1
    3: w0 = *(u8 *)(r10 - 0x6)
    4: w1 = *(u8 *)(r10 - 0x7)
    5: w0 += w1
    6: w0 %= 0x4
    7: exit

StackArithmetic.ByAVariable:  ; 30 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r2 = r10
    4: r2 += -0x8
    5: w3 = *(u32 *)(r1 + 0x0)
    6: w1 = *(u32 *)(r1 + 0x4)
    7: r4 = r3
    8: r4 += 0x1
    9: if r4 <= r1 goto +0x2
   10: w1 = 0x0
   11: goto +0x2
   12: w1 = *(u8 *)(r3 + 0x0)
   13: w1 &= 0x3
   14: r3 = r2
   15: r3 += 0x7
   16: r1 <<= 0x20
   17: r1 s>>= 0x20
   18: r4 = 0x0
   19: r4 -= r1
   20: r3 += r4
   21: *(u8 *)(r3 + 0x0) = 0x64
   22: r2 += 0x4
   23: r3 = 0x0
   24: r3 -= r1
   25: r2 += r3
   26: w0 = *(u8 *)(r2 + 0x0)
   27: w0 += 0x64
   28: w0 %= 0x4
   29: exit

StackArithmetic.InElements:  ; 26 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r2 = r10
    4: r2 += -0x8
    5: r2 += 0x6
    6: w0 = *(u16 *)(r10 - 0x4)
    7: w3 = *(u32 *)(r1 + 0x0)
    8: w1 = *(u32 *)(r1 + 0x4)
    9: r4 = r3
   10: r4 += 0x1
   11: if r4 <= r1 goto +0x2
   12: w1 = 0x0
   13: goto +0x2
   14: w1 = *(u8 *)(r3 + 0x0)
   15: w1 &= 0x3
   16: r1 <<= 0x20
   17: r1 s>>= 0x20
   18: r1 *= 0x2
   19: r3 = 0x0
   20: r3 -= r1
   21: r2 += r3
   22: w1 = *(u16 *)(r2 + 0x0)
   23: w0 += w1
   24: w0 %= 0x4
   25: exit

StackArithmetic.InACallee:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: w3 = *(u32 *)(r1 + 0x0)
    4: w1 = *(u32 *)(r1 + 0x4)
    5: r2 = r3
    6: r2 += 0x1
    7: if r2 <= r1 goto +0x2
    8: w2 = 0x0
    9: goto +0x2
   10: w2 = *(u8 *)(r3 + 0x0)
   11: w2 &= 0x3
   12: r1 = r10
   13: r1 += -0x1
   14: call StackArithmetic.Before
   15: r6 = r0
   16: r1 = r10
   17: r1 += -0x1
   18: r2 = 0x2
   19: call StackArithmetic.Before
   20: w6 += w0
   21: w6 %= 0x4
   22: r0 = r6
   23: exit
        ; insn 14: Call StackArithmetic.Before
        ; insn 19: Call StackArithmetic.Before

StackArithmetic.Before:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r2 <<= 0x20
    1: r2 s>>= 0x20
    2: r3 = 0x0
    3: r3 -= r2
    4: r1 += r3
    5: w0 = *(u8 *)(r1 + 0x0)
    6: exit
