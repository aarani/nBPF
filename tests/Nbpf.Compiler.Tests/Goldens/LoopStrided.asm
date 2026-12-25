object Nbpf.Compiler.Fixtures.LoopStrided

LoopStrided.Run:  ; 40 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1b
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x18
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w2 = *(u8 *)(r10 - 0x8)
   20: r3 = 0x0
   21: w4 = 0x0
   22: if w4 < 0x64 goto +0x3
   23: *(u64 *)(r1 + 0x0) = r3
   24: w0 = 0x1
   25: exit
   26: r6 = r4
   27: w6 += w2
   28: w6 = w6
   29: r7 = r3
   30: r7 += r6
   31: r6 = r4
   32: w6 += 0x7
   33: r4 = r6
   34: r3 = r7
   35: goto -0xe
   36: w0 = 0x0
   37: exit
   38: *(u8 *)(r10 - 0x8) = 0x0
   39: goto -0x17
        ; insn 2: MapFd total
