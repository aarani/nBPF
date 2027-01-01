object Nbpf.Compiler.Fixtures.LoopSignedLimit

LoopSignedLimit.Run:  ; 53 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x2b
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r1 = map[limit] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: if r0 == 0x0 goto +0x24
   15: w1 = *(u32 *)(r0 + 0x0)
   16: if w1 s<= 0x40 goto +0x2
   17: w0 = 0x2
   18: exit
   19: r2 = 0x0
   20: w3 = 0x0
   21: if w3 s>= w1 goto +0x1
   22: if w3 s< 0x40 goto +0x16
   23: r4 = r1
   24: if w4 s<= 0x0 goto +0x1
   25: if w4 s<= 0x40 goto +0xc
   26: r5 = 0x0
   27: r0 = r1
   28: r0 <<= 0x20
   29: r0 s>>= 0x20
   30: if r5 s>= r0 goto +0x1
   31: if r5 s< 0x40 goto +0x3
   32: *(u64 *)(r6 + 0x0) = r2
   33: w0 = 0x1
   34: exit
   35: r2 += 0x5f5e100
   36: r5 += 0x1
   37: goto -0xb
   38: r5 = r4
   39: r5 <<= 0x20
   40: r5 s>>= 0x20
   41: r5 *= 0x2710
   42: r2 += r5
   43: w4 -= 0x1
   44: goto -0x15
   45: r4 = r3
   46: r4 <<= 0x20
   47: r4 s>>= 0x20
   48: r2 += r4
   49: w3 += 0x1
   50: goto -0x1e
   51: w0 = 0x0
   52: exit
        ; insn 1: MapFd total
        ; insn 9: MapFd limit
