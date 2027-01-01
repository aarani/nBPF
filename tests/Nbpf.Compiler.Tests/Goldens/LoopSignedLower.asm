object Nbpf.Compiler.Fixtures.LoopSignedLower

LoopSignedLower.Run:  ; 56 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x2e
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w2 = *(u8 *)(r1 + 0x0)
   16: w2 &= 0x7
   17: w1 = *(u8 *)(r1 + 0x0)
   18: w1 <<= 0x18
   19: w1 s>>= 0x18
   20: r3 = 0x0
   21: if w2 s<= w1 goto +0x9
   22: w4 = 0xa
   23: if w4 s<= w2 goto +0x7
   24: if w4 s<= 0x0 goto +0x6
   25: r5 = r4
   26: r5 <<= 0x20
   27: r5 s>>= 0x20
   28: r3 += r5
   29: w4 -= 0x1
   30: goto -0x8
   31: if w1 s>= w2 goto +0x9
   32: w4 = 0xa
   33: if w4 s<= w2 goto +0x7
   34: if w4 s<= 0x0 goto +0x6
   35: r5 = r4
   36: r5 <<= 0x20
   37: r5 s>>= 0x20
   38: r3 += r5
   39: w4 -= 0x1
   40: goto -0x8
   41: if w2 s< w1 goto +0x9
   42: w1 = 0xa
   43: if w1 s< w2 goto +0x7
   44: if w1 s< 0x0 goto +0x6
   45: r4 = r1
   46: r4 <<= 0x20
   47: r4 s>>= 0x20
   48: r3 += r4
   49: w1 -= 0x1
   50: goto -0x8
   51: *(u64 *)(r0 + 0x0) = r3
   52: w0 = 0x1
   53: exit
   54: w0 = 0x0
   55: exit
        ; insn 2: MapFd total
