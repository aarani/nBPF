object Nbpf.Compiler.Fixtures.LoopNested

LoopNested.Run:  ; 44 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x21
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w2 = *(u8 *)(r2 + 0x0)
   17: r3 = 0x0
   18: w4 = 0x0
   19: if w4 < 0x8 goto +0x3
   20: *(u64 *)(r1 + 0x0) = r3
   21: w0 = 0x1
   22: exit
   23: w6 = 0x0
   24: r7 = r3
   25: if w6 < 0x8 goto +0x5
   26: r8 = r4
   27: w8 += 0x1
   28: r4 = r8
   29: r3 = r7
   30: goto -0xc
   31: r3 = r4
   32: w3 *= w6
   33: w3 += w2
   34: w3 = w3
   35: r8 = r7
   36: r8 += r3
   37: r3 = r6
   38: w3 += 0x1
   39: r6 = r3
   40: r7 = r8
   41: goto -0x11
   42: w0 = 0x0
   43: exit
        ; insn 2: MapFd total
