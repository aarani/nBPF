object Nbpf.Compiler.Fixtures.StackArithmetic

StackArithmetic.ByAConstant:  ; 8 slots, stack 8 bytes (0 spilled)
    0: r1 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r1
    3: w1 = *(u8 *)(r10 - 0x6)
    4: w2 = *(u8 *)(r10 - 0x7)
    5: w1 += w2
    6: call StackArithmetic.Answer
    7: exit
        ; insn 6: Call StackArithmetic.Answer

StackArithmetic.ByAVariable:  ; 34 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r6 = r10
    4: r6 += -0x8
    5: call StackArithmetic.Back
    6: r1 = r6
    7: r1 += 0x7
    8: r2 = r0
    9: r2 <<= 0x20
   10: r2 s>>= 0x20
   11: r3 = 0x0
   12: r3 -= r2
   13: r1 += r3
   14: *(u8 *)(r1 + 0x0) = 0x64
   15: r1 = r6
   16: r1 += 0x7
   17: r2 = r0
   18: r2 <<= 0x20
   19: r2 s>>= 0x20
   20: r3 = 0x0
   21: r3 -= r2
   22: r1 += r3
   23: w1 = *(u8 *)(r1 + 0x0)
   24: r6 += 0x4
   25: r0 <<= 0x20
   26: r0 s>>= 0x20
   27: r2 = 0x0
   28: r2 -= r0
   29: r6 += r2
   30: w2 = *(u8 *)(r6 + 0x0)
   31: w1 += w2
   32: call StackArithmetic.Answer
   33: exit
        ; insn 5: Call StackArithmetic.Back
        ; insn 32: Call StackArithmetic.Answer

StackArithmetic.InElements:  ; 19 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: r6 = r10
    4: r6 += -0x8
    5: r6 += 0x6
    6: w7 = *(u16 *)(r10 - 0x4)
    7: call StackArithmetic.Back
    8: r0 <<= 0x20
    9: r0 s>>= 0x20
   10: r0 *= 0x2
   11: r1 = 0x0
   12: r1 -= r0
   13: r6 += r1
   14: w1 = *(u16 *)(r6 + 0x0)
   15: w7 += w1
   16: r1 = r7
   17: call StackArithmetic.Answer
   18: exit
        ; insn 7: Call StackArithmetic.Back
        ; insn 17: Call StackArithmetic.Answer

StackArithmetic.InACallee:  ; 17 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x102030405060708 ll
    2: *(u64 *)(r10 - 0x8) = r2
    3: call StackArithmetic.Back
    4: r2 = r0
    5: r1 = r10
    6: r1 += -0x1
    7: call StackArithmetic.Before
    8: r6 = r0
    9: r1 = r10
   10: r1 += -0x1
   11: r2 = 0x2
   12: call StackArithmetic.Before
   13: w6 += w0
   14: r1 = r6
   15: call StackArithmetic.Answer
   16: exit
        ; insn 3: Call StackArithmetic.Back
        ; insn 7: Call StackArithmetic.Before
        ; insn 12: Call StackArithmetic.Before
        ; insn 15: Call StackArithmetic.Answer

StackArithmetic.Answer:  ; 3 slots, stack 0 bytes (0 spilled)
    0: w1 %= 0x4
    1: w0 = w1
    2: exit

StackArithmetic.Back:  ; 10 slots, stack 0 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x0)
    1: w1 = *(u32 *)(r1 + 0x4)
    2: r3 = r2
    3: r3 += 0x1
    4: if r3 <= r1 goto +0x2
    5: w0 = 0x0
    6: exit
    7: w0 = *(u8 *)(r2 + 0x0)
    8: w0 &= 0x3
    9: exit

StackArithmetic.Before:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r2 <<= 0x20
    1: r2 s>>= 0x20
    2: r3 = 0x0
    3: r3 -= r2
    4: r1 += r3
    5: w0 = *(u8 *)(r1 + 0x0)
    6: exit
