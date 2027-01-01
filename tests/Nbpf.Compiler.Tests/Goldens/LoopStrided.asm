object Nbpf.Compiler.Fixtures.LoopStrided

LoopStrided.Run:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x12
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w2 = *(u32 *)(r6 + 0x4)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 <= r2 goto +0x2
   13: w0 = 0x2
   14: exit
   15: w1 = *(u8 *)(r1 + 0x0)
   16: r2 = 0x0
   17: w3 = 0x0
   18: r4 = r3
   19: w4 += w1
   20: r2 += r4
   21: w3 += 0x7
   22: if w3 < 0x64 goto -0x5
   23: *(u64 *)(r0 + 0x0) = r2
   24: w0 = 0x1
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 2: MapFd total
