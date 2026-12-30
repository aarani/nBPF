object Nbpf.Compiler.Fixtures.LoopWithCall

LoopWithCall.Run:  ; 44 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x1f
    9: w1 = *(u32 *)(r6 + 0x0)
   10: w2 = *(u32 *)(r6 + 0x4)
   11: r3 = r1
   12: r3 += 0x1
   13: if r3 > r2 goto +0x1c
   14: w1 = *(u8 *)(r1 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w1
   16: goto +0x2
   17: w0 = 0x2
   18: exit
   19: w6 = *(u8 *)(r10 - 0x8)
   20: r1 = 0x0
   21: w2 = 0x0
   22: r8 = r2
   23: r9 = r1
   24: if w8 < 0x8 goto +0x3
   25: *(u64 *)(r7 + 0x0) = r9
   26: w0 = 0x1
   27: exit
   28: r1 = r8
   29: r2 = r6
   30: call LoopWithCall.Mix
   31: r1 = r0
   32: w1 = w1
   33: r2 = r9
   34: r2 += r1
   35: r1 = r8
   36: w1 += 0x1
   37: r8 = r1
   38: r9 = r2
   39: goto -0x10
   40: w0 = 0x0
   41: exit
   42: *(u8 *)(r10 - 0x8) = 0x0
   43: goto -0x1b
        ; insn 2: MapFd total
        ; insn 30: Call LoopWithCall.Mix

LoopWithCall.Mix:  ; 5 slots, stack 0 bytes (0 spilled)
    0: w1 *= 0x1f
    1: w2 += 0x7
    2: w1 ^= w2
    3: w0 = w1
    4: exit
