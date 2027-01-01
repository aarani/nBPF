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
    9: if w2 < 0x10 goto +0x3
   10: *(u64 *)(r0 + 0x0) = r1
   11: w0 = 0x1
   12: exit
   13: r3 = r2
   14: w3 *= 0x3
   15: r1 += r3
   16: w2 += 0x1
   17: goto -0x9
   18: w0 = 0x0
   19: exit
        ; insn 1: MapFd total
