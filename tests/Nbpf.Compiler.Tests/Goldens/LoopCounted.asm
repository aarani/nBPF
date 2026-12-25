object Nbpf.Compiler.Fixtures.LoopCounted

LoopCounted.Run:  ; 26 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x10
    8: r2 = 0x0
    9: w3 = 0x0
   10: if w3 < 0x10 goto +0x3
   11: *(u64 *)(r1 + 0x0) = r2
   12: w0 = 0x1
   13: exit
   14: r4 = r3
   15: w4 *= 0x3
   16: w4 = w4
   17: r6 = r2
   18: r6 += r4
   19: r4 = r3
   20: w4 += 0x1
   21: r3 = r4
   22: r2 = r6
   23: goto -0xe
   24: w0 = 0x0
   25: exit
        ; insn 1: MapFd total
