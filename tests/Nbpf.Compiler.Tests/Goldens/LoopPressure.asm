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
   16: w2 = *(u8 *)(r2 + 0x0)
   17: r3 = r2
   18: r3 += 0x1
   19: r4 = r2
   20: r4 += 0x2
   21: r6 = r2
   22: r6 += 0x3
   23: r7 = r2
   24: r7 += 0x4
   25: r8 = r2
   26: r8 += 0x5
   27: r9 = r2
   28: r9 += 0x6
   29: r1 = r2
   30: r1 += 0x7
   31: w0 = 0x0
   32: *(u64 *)(r10 - 0x18) = r0
   33: r0 = *(u64 *)(r10 - 0x18)
   34: if w0 < 0x10 goto +0xb
   35: r2 ^= r3
   36: r2 ^= r4
   37: r2 ^= r6
   38: r2 ^= r7
   39: r2 ^= r8
   40: r2 ^= r9
   41: r2 ^= r1
   42: r0 = *(u64 *)(r10 - 0x10)
   43: *(u64 *)(r0 + 0x0) = r2
   44: w0 = 0x1
   45: exit
   46: r2 += r3
   47: r3 += r4
   48: r4 += r6
   49: r6 += r7
   50: r7 += r8
   51: r8 += r9
   52: r9 += r1
   53: r0 = r2
   54: r5 = *(u64 *)(r10 - 0x18)
   55: r0 ^= r5
   56: r1 += r0
   57: r0 = *(u64 *)(r10 - 0x18)
   58: w0 += 0x1
   59: *(u64 *)(r10 - 0x18) = r0
   60: goto -0x1c
   61: w0 = 0x0
   62: exit
        ; insn 2: MapFd total
