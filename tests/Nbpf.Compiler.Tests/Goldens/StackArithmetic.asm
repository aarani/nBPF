object Nbpf.Compiler.Fixtures.StackArithmetic

StackArithmetic.ByAConstant:  ; 21 slots, stack 8 bytes (0 spilled)
    0: r1 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r1
    3: r1 = r10
    4: r1 += -0x8
    5: r2 = 0x6
    6: r3 = r1
    7: r3 += r2
    8: r2 = r3
    9: r2 += -0x4
   10: w2 = *(u8 *)(r2 + 0x0)
   11: r3 = 0x8
   12: r1 += r3
   13: r1 += -0x7
   14: w1 = *(u8 *)(r1 + 0x0)
   15: w2 += w1
   16: r1 = r2
   17: call StackArithmetic.Answer
   18: r1 = r0
   19: w0 = w1
   20: exit
        ; insn 17: Call StackArithmetic.Answer

StackArithmetic.ByAVariable:  ; 44 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r6 = r10
    4: r6 += -0x8
    5: call StackArithmetic.Back
    6: r1 = r0
    7: r2 = 0x7
    8: r3 = r6
    9: r3 += r2
   10: w2 = w1
   11: r2 <<= 0x20
   12: r2 s>>= 0x20
   13: r4 = 0x0
   14: r4 -= r2
   15: r3 += r4
   16: *(u8 *)(r3 + 0x0) = 0x64
   17: r2 = 0x7
   18: r3 = r6
   19: r3 += r2
   20: w2 = w1
   21: r2 <<= 0x20
   22: r2 s>>= 0x20
   23: r4 = 0x0
   24: r4 -= r2
   25: r3 += r4
   26: w2 = *(u8 *)(r3 + 0x0)
   27: r3 = 0x4
   28: r4 = r6
   29: r4 += r3
   30: w1 = w1
   31: r1 <<= 0x20
   32: r1 s>>= 0x20
   33: r3 = r4
   34: r4 = 0x0
   35: r4 -= r1
   36: r3 += r4
   37: w1 = *(u8 *)(r3 + 0x0)
   38: w2 += w1
   39: r1 = r2
   40: call StackArithmetic.Answer
   41: r1 = r0
   42: w0 = w1
   43: exit
        ; insn 5: Call StackArithmetic.Back
        ; insn 40: Call StackArithmetic.Answer

StackArithmetic.InElements:  ; 32 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r2 = r10
    4: r2 += -0x8
    5: r3 = 0x3
    6: r4 = 0x2
    7: r3 *= r4
    8: r6 = r2
    9: r6 += r3
   10: r2 = r6
   11: r2 += -0x2
   12: w7 = *(u16 *)(r2 + 0x0)
   13: call StackArithmetic.Back
   14: r1 = r0
   15: w1 = w1
   16: r1 <<= 0x20
   17: r1 s>>= 0x20
   18: r2 = 0x2
   19: r1 *= r2
   20: r2 = r6
   21: r3 = 0x0
   22: r3 -= r1
   23: r2 += r3
   24: w1 = *(u16 *)(r2 + 0x0)
   25: r2 = r7
   26: w2 += w1
   27: r1 = r2
   28: call StackArithmetic.Answer
   29: r1 = r0
   30: w0 = w1
   31: exit
        ; insn 13: Call StackArithmetic.Back
        ; insn 28: Call StackArithmetic.Answer

StackArithmetic.InACallee:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r2 = r10
    4: r2 += -0x8
    5: r3 = 0x7
    6: r6 = r2
    7: r6 += r3
    8: call StackArithmetic.Back
    9: r1 = r0
   10: r2 = r1
   11: r1 = r6
   12: call StackArithmetic.Before
   13: r7 = r0
   14: r1 = r6
   15: r2 = 0x2
   16: call StackArithmetic.Before
   17: r1 = r0
   18: r2 = r7
   19: w2 += w1
   20: r1 = r2
   21: call StackArithmetic.Answer
   22: r1 = r0
   23: w0 = w1
   24: exit
        ; insn 8: Call StackArithmetic.Back
        ; insn 12: Call StackArithmetic.Before
        ; insn 16: Call StackArithmetic.Before
        ; insn 21: Call StackArithmetic.Answer

StackArithmetic.Answer:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w1 %= 0x4
    1: w0 = w1
    2: exit

StackArithmetic.Back:  ; 16 slots, stack 8 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 > r1 goto +0x9
    5: w1 = *(u8 *)(r2 + 0x0)
    6: *(u8 *)(r10 - 0x8) = w1
    7: goto +0x2
    8: w0 = 0x0
    9: exit
   10: w1 = *(u8 *)(r10 - 0x8)
   11: w1 &= 0x3
   12: w0 = w1
   13: exit
   14: *(u8 *)(r10 - 0x8) = 0x0
   15: goto -0x8

StackArithmetic.Before:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r0 = r2
    1: r2 = r1
    2: r1 = r0
    3: w1 = w1
    4: r1 <<= 0x20
    5: r1 s>>= 0x20
    6: r3 = 0x0
    7: r3 -= r1
    8: r2 += r3
    9: w1 = *(u8 *)(r2 + 0x0)
   10: w0 = w1
   11: exit
