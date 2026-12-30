object Nbpf.Compiler.Fixtures.LoopWide

LoopWide.Run:  ; 44 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1f
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x1c
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = 0x0
   21: r4 = 0x0
   22: r6 = 0x28
   23: if r4 < r6 goto +0x3
   24: *(u64 *)(r1 + 0x0) = r3
   25: w0 = 0x1
   26: exit
   27: r6 = 0x3
   28: r7 = r4
   29: r7 *= r6
   30: w6 = w2
   31: r7 += r6
   32: r6 = r3
   33: r6 += r7
   34: r7 = 0x1
   35: r8 = r4
   36: r8 += r7
   37: r4 = r8
   38: r3 = r6
   39: goto -0x12
   40: w0 = 0x0
   41: exit
   42: *(u8 *)(r10 - 0x8) = 0x0
   43: goto -0x1b
        ; insn 2: MapFd total
