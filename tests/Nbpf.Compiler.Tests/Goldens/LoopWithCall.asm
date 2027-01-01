object Nbpf.Compiler.Fixtures.LoopWithCall

LoopWithCall.Run:  ; 39 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x1c
    9: w1 = *(u32 *)(r6 + 0x0)
   10: w2 = *(u32 *)(r6 + 0x4)
   11: r3 = r1
   12: r3 += 0x1
   13: if r3 <= r2 goto +0x2
   14: w0 = 0x2
   15: exit
   16: w6 = *(u8 *)(r1 + 0x0)
   17: r1 = 0x0
   18: w2 = 0x0
   19: r8 = r2
   20: r9 = r1
   21: if w8 < 0x8 goto +0x3
   22: *(u64 *)(r7 + 0x0) = r9
   23: w0 = 0x1
   24: exit
   25: r1 = r8
   26: r2 = r6
   27: call LoopWithCall.Mix
   28: r1 = r0
   29: w1 = w1
   30: r2 = r9
   31: r2 += r1
   32: r1 = r8
   33: w1 += 0x1
   34: r8 = r1
   35: r9 = r2
   36: goto -0x10
   37: w0 = 0x0
   38: exit
        ; insn 2: MapFd total
        ; insn 27: Call LoopWithCall.Mix

LoopWithCall.Mix:  ; 5 slots, stack 0 bytes (0 spilled)
    0: w1 *= 0x1f
    1: w2 += 0x7
    2: w1 ^= w2
    3: w0 = w1
    4: exit
