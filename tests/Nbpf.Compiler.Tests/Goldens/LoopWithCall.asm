object Nbpf.Compiler.Fixtures.LoopWithCall

LoopWithCall.Run:  ; 31 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x14
    9: w1 = *(u32 *)(r6 + 0x0)
   10: w2 = *(u32 *)(r6 + 0x4)
   11: r3 = r1
   12: r3 += 0x1
   13: if r3 <= r2 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w6 = *(u8 *)(r1 + 0x0)
   17: r8 = 0x0
   18: w9 = 0x0
   19: goto +0x5
   20: r1 = r9
   21: r2 = r6
   22: call LoopWithCall.Mix
   23: r8 += r0
   24: w9 += 0x1
   25: if w9 < 0x8 goto -0x6
   26: *(u64 *)(r7 + 0x0) = r8
   27: w0 = 0x1
   28: exit
   29: w0 = 0x0
   30: exit
        ; insn 2: MapFd total
        ; insn 22: Call LoopWithCall.Mix

LoopWithCall.Mix:  ; 5 slots, stack 0 bytes (0 spilled)
    0: w1 *= 0x1f
    1: w2 += 0x7
    2: w1 ^= w2
    3: r0 = r1
    4: exit
