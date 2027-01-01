object Nbpf.Compiler.Fixtures.LoopPressure

LoopPressure.Run:  ; 58 slots, stack 16 bytes (8 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: *(u64 *)(r10 - 0x10) = r7
    9: if r7 == 0x0 goto +0x2e
   10: w1 = *(u32 *)(r6 + 0x0)
   11: w2 = *(u32 *)(r6 + 0x4)
   12: r3 = r1
   13: r3 += 0x1
   14: if r3 <= r2 goto +0x2
   15: w0 = 0x2
   16: exit
   17: w1 = *(u8 *)(r1 + 0x0)
   18: r2 = r1
   19: r2 += 0x1
   20: r3 = r1
   21: r3 += 0x2
   22: r4 = r1
   23: r4 += 0x3
   24: r5 = r1
   25: r5 += 0x4
   26: r6 = r1
   27: r6 += 0x5
   28: r7 = r1
   29: r7 += 0x6
   30: r8 = r1
   31: r8 += 0x7
   32: w9 = 0x0
   33: r1 += r2
   34: r2 += r3
   35: r3 += r4
   36: r4 += r5
   37: r5 += r6
   38: r6 += r7
   39: r7 += r8
   40: r0 = r1
   41: r0 ^= r9
   42: r8 += r0
   43: w9 += 0x1
   44: if w9 < 0x10 goto -0xc
   45: r1 ^= r2
   46: r1 ^= r3
   47: r1 ^= r4
   48: r1 ^= r5
   49: r1 ^= r6
   50: r1 ^= r7
   51: r1 ^= r8
   52: r0 = *(u64 *)(r10 - 0x10)
   53: *(u64 *)(r0 + 0x0) = r1
   54: w0 = 0x1
   55: exit
   56: w0 = 0x0
   57: exit
        ; insn 2: MapFd total
