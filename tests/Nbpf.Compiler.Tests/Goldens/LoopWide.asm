object Nbpf.Compiler.Fixtures.LoopWide

LoopWide.Run:  ; 30 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x14
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w1 = *(u8 *)(r1 + 0x0)
   16: r2 = 0x0
   17: r3 = 0x0
   18: if r3 < 0x28 goto +0x3
   19: *(u64 *)(r0 + 0x0) = r2
   20: w0 = 0x1
   21: exit
   22: r4 = r3
   23: r4 *= 0x3
   24: r4 += r1
   25: r2 += r4
   26: r3 += 0x1
   27: goto -0xa
   28: w0 = 0x0
   29: exit
        ; insn 2: MapFd total
