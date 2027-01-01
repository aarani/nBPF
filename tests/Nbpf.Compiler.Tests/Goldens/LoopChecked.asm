object Nbpf.Compiler.Fixtures.LoopChecked

LoopChecked.Run:  ; 40 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1d
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w2 = *(u8 *)(r2 + 0x0)
   17: r3 = 0x0
   18: if w2 <= 0x20 goto +0x2
   19: w0 = 0x2
   20: exit
   21: w4 = 0x0
   22: if w4 >= w2 goto +0x1
   23: if w4 < 0x20 goto +0x3
   24: *(u64 *)(r1 + 0x0) = r3
   25: w0 = 0x1
   26: exit
   27: r6 = r4
   28: w6 *= 0x3
   29: w6 += w2
   30: w6 = w6
   31: r7 = r3
   32: r7 += r6
   33: r6 = r4
   34: w6 += 0x1
   35: r4 = r6
   36: r3 = r7
   37: goto -0x10
   38: w0 = 0x0
   39: exit
        ; insn 2: MapFd total
