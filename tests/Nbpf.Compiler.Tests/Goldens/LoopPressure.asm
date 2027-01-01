object Nbpf.Compiler.Fixtures.LoopPressure

LoopPressure.Run:  ; 63 slots, stack 24 bytes (16 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: *(u64 *)(r10 - 0x10) = r0
    8: if r0 == 0x0 goto +0x34
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w3 = *(u8 *)(r2 + 0x0)
   17: w4 = *(u8 *)(r2 + 0x0)
   18: r4 += 0x1
   19: w6 = *(u8 *)(r2 + 0x0)
   20: r6 += 0x2
   21: w7 = *(u8 *)(r2 + 0x0)
   22: r7 += 0x3
   23: w8 = *(u8 *)(r2 + 0x0)
   24: r8 += 0x4
   25: w9 = *(u8 *)(r2 + 0x0)
   26: r9 += 0x5
   27: w1 = *(u8 *)(r2 + 0x0)
   28: r1 += 0x6
   29: w2 = *(u8 *)(r2 + 0x0)
   30: r2 += 0x7
   31: w0 = 0x0
   32: *(u64 *)(r10 - 0x18) = r0
   33: r0 = *(u64 *)(r10 - 0x18)
   34: if w0 < 0x10 goto +0xb
   35: r3 ^= r4
   36: r3 ^= r6
   37: r3 ^= r7
   38: r3 ^= r8
   39: r3 ^= r9
   40: r3 ^= r1
   41: r3 ^= r2
   42: r0 = *(u64 *)(r10 - 0x10)
   43: *(u64 *)(r0 + 0x0) = r3
   44: w0 = 0x1
   45: exit
   46: r3 += r4
   47: r4 += r6
   48: r6 += r7
   49: r7 += r8
   50: r8 += r9
   51: r9 += r1
   52: r1 += r2
   53: r0 = r3
   54: r5 = *(u64 *)(r10 - 0x18)
   55: r0 ^= r5
   56: r2 += r0
   57: r0 = *(u64 *)(r10 - 0x18)
   58: w0 += 0x1
   59: *(u64 *)(r10 - 0x18) = r0
   60: goto -0x1c
   61: w0 = 0x0
   62: exit
        ; insn 2: MapFd total
