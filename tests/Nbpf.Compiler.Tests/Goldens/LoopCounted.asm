object Nbpf.Compiler.Fixtures.LoopCounted

LoopCounted.Run:  ; 20 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[total] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0xb
    7: r1 = 0x0
    8: w2 = 0x0
    9: goto +0x4
   10: r3 = r2
   11: w3 *= 0x3
   12: r1 += r3
   13: w2 += 0x1
   14: if w2 < 0x10 goto -0x5
   15: *(u64 *)(r0 + 0x0) = r1
   16: w0 = 0x1
   17: exit
   18: w0 = 0x0
   19: exit
        ; insn 1: MapFd total
