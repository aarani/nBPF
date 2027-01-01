object Nbpf.Compiler.Fixtures.LoopWide

LoopWide.Run:  ; 39 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1c
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w3 = *(u32 *)(r6 + 0x4)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w2 = *(u8 *)(r2 + 0x0)
   17: r3 = 0x0
   18: r4 = 0x0
   19: r6 = 0x28
   20: if r4 < r6 goto +0x3
   21: *(u64 *)(r1 + 0x0) = r3
   22: w0 = 0x1
   23: exit
   24: r6 = 0x3
   25: r7 = r4
   26: r7 *= r6
   27: w6 = w2
   28: r7 += r6
   29: r6 = r3
   30: r6 += r7
   31: r7 = 0x1
   32: r8 = r4
   33: r8 += r7
   34: r4 = r8
   35: r3 = r6
   36: goto -0x12
   37: w0 = 0x0
   38: exit
        ; insn 2: MapFd total
