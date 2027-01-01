object Nbpf.Compiler.Fixtures.NestedStructs

NestedStructs.ReadsIntoANestedStruct:  ; 45 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: *(u32 *)(r10 - 0x18) = 0x0
    4: r1 = map[folded] ll
    6: r2 = r10
    7: r2 += -0x18
    8: call 0x1
    9: if r0 == 0x0 goto +0x21
   10: *(u32 *)(r10 - 0x10) = 0x7
   11: *(u32 *)(r10 - 0xc) = 0x0
   12: *(u64 *)(r10 - 0x8) = 0x0
   13: w1 = *(u32 *)(r6 + 0x0)
   14: w2 = *(u32 *)(r6 + 0x4)
   15: r3 = r1
   16: r3 += 0xc
   17: if r3 > r2 goto +0x6
   18: w2 = *(u32 *)(r1 + 0x0)
   19: *(u32 *)(r10 - 0xc) = w2
   20: r1 = *(u64 *)(r1 + 0x4)
   21: *(u64 *)(r10 - 0x8) = r1
   22: w1 = 0x1
   23: goto +0x3
   24: *(u32 *)(r10 - 0xc) = 0x0
   25: *(u64 *)(r10 - 0x8) = 0x0
   26: w1 = 0x0
   27: w2 = *(u32 *)(r10 - 0x10)
   28: w3 = *(u32 *)(r10 - 0xc)
   29: r3 *= 0x3
   30: r2 += r3
   31: w3 = *(u32 *)(r10 - 0x8)
   32: r3 *= 0x5
   33: r2 += r3
   34: w3 = *(u32 *)(r10 - 0x4)
   35: r3 *= 0x7
   36: r2 += r3
   37: *(u64 *)(r0 + 0x0) = r2
   38: if w1 != 0x0 goto +0x2
   39: w0 = 0x2
   40: exit
   41: w0 = 0x1
   42: exit
   43: w0 = 0x0
   44: exit
        ; insn 4: MapFd folded
