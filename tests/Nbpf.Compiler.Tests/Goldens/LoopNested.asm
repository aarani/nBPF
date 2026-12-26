object Nbpf.Compiler.Fixtures.LoopNested

LoopNested.Run:  ; 49 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x24
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x21
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = 0x0
   21: w4 = 0x0
   22: if w4 < 0x8 goto +0x3
   23: *(u64 *)(r1 + 0x0) = r3
   24: w0 = 0x1
   25: exit
   26: w6 = 0x0
   27: r7 = r3
   28: if w6 < 0x8 goto +0x5
   29: r8 = r4
   30: w8 += 0x1
   31: r4 = r8
   32: r3 = r7
   33: goto -0xc
   34: r3 = r4
   35: w3 *= w6
   36: w3 += w2
   37: w3 = w3
   38: r8 = r7
   39: r8 += r3
   40: r3 = r6
   41: w3 += 0x1
   42: r6 = r3
   43: r7 = r8
   44: goto -0x11
   45: w0 = 0x0
   46: exit
   47: *(u8 *)(r10 - 0x8) = 0x0
   48: goto -0x20
        ; insn 2: MapFd total
