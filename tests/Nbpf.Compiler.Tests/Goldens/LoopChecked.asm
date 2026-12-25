object Nbpf.Compiler.Fixtures.LoopChecked

LoopChecked.Run:  ; 45 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x20
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x1d
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = 0x0
   21: if w2 <= 0x20 goto +0x2
   22: w0 = 0x2
   23: exit
   24: w4 = 0x0
   25: if w4 >= w2 goto +0x1
   26: if w4 < 0x20 goto +0x3
   27: *(u64 *)(r1 + 0x0) = r3
   28: w0 = 0x1
   29: exit
   30: r6 = r4
   31: w6 *= 0x3
   32: w6 += w2
   33: w6 = w6
   34: r7 = r3
   35: r7 += r6
   36: r6 = r4
   37: w6 += 0x1
   38: r4 = r6
   39: r3 = r7
   40: goto -0x10
   41: w0 = 0x0
   42: exit
   43: *(u8 *)(r10 - 0x8) = 0x0
   44: goto -0x1c
        ; insn 2: MapFd total
