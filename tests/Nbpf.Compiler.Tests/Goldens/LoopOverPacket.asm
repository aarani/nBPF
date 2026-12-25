object Nbpf.Compiler.Fixtures.LoopOverPacket

LoopOverPacket.Run:  ; 41 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1c
    9: r2 = 0x0
   10: w3 = 0x0
   11: if w3 >= 0x14 goto +0xd
   12: w4 = *(u32 *)(r6 + 0x0)
   13: w7 = *(u32 *)(r6 + 0x4)
   14: r8 = r3
   15: w8 += 0xe
   16: if w8 > 0xfffe goto +0x16
   17: w8 = w8
   18: r4 += r8
   19: r8 = r4
   20: r8 += 0x1
   21: if r8 > r7 goto +0x11
   22: w4 = *(u8 *)(r4 + 0x0)
   23: *(u8 *)(r10 - 0x8) = w4
   24: goto +0x3
   25: *(u64 *)(r1 + 0x0) = r2
   26: w0 = 0x1
   27: exit
   28: w4 = *(u8 *)(r10 - 0x8)
   29: w4 = w4
   30: r7 = r2
   31: r7 += r4
   32: r4 = r3
   33: w4 += 0x1
   34: r3 = r4
   35: r2 = r7
   36: goto -0x1a
   37: w0 = 0x0
   38: exit
   39: *(u8 *)(r10 - 0x8) = 0x0
   40: goto -0x10
        ; insn 2: MapFd total
