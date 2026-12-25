object Nbpf.Compiler.Fixtures.NestedStructs

NestedStructs.ReadsIntoANestedStruct:  ; 53 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: *(u32 *)(r10 - 0x18) = 0x0
    4: r1 = map[folded] ll
    6: r2 = r10
    7: r2 += -0x18
    8: call 0x1
    9: r1 = r0
   10: if r1 == 0x0 goto +0x28
   11: *(u32 *)(r10 - 0x10) = 0x7
   12: *(u32 *)(r10 - 0xc) = 0x0
   13: *(u64 *)(r10 - 0x8) = 0x0
   14: w2 = *(u32 *)(r6 + 0x0)
   15: w3 = *(u32 *)(r6 + 0x4)
   16: r4 = r2
   17: r4 += 0xc
   18: if r4 > r3 goto +0x6
   19: w3 = *(u32 *)(r2 + 0x0)
   20: *(u32 *)(r10 - 0xc) = w3
   21: r2 = *(u64 *)(r2 + 0x4)
   22: *(u64 *)(r10 - 0x8) = r2
   23: w2 = 0x1
   24: goto +0x3
   25: *(u32 *)(r10 - 0xc) = 0x0
   26: *(u64 *)(r10 - 0x8) = 0x0
   27: w2 = 0x0
   28: w3 = *(u32 *)(r10 - 0x10)
   29: w3 = w3
   30: w4 = *(u32 *)(r10 - 0xc)
   31: w4 = w4
   32: r6 = 0x3
   33: r4 *= r6
   34: r3 += r4
   35: w4 = *(u32 *)(r10 - 0x8)
   36: w4 = w4
   37: r6 = 0x5
   38: r4 *= r6
   39: r3 += r4
   40: w4 = *(u32 *)(r10 - 0x4)
   41: w4 = w4
   42: r6 = 0x7
   43: r4 *= r6
   44: r3 += r4
   45: *(u64 *)(r1 + 0x0) = r3
   46: if w2 != 0x0 goto +0x2
   47: w0 = 0x2
   48: exit
   49: w0 = 0x1
   50: exit
   51: w0 = 0x0
   52: exit
        ; insn 4: MapFd folded
