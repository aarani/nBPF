object Nbpf.Compiler.Fixtures.LoopOverPacket

LoopOverPacket.Run:  ; 36 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x19
    9: r2 = 0x0
   10: w3 = 0x0
   11: if w3 >= 0x14 goto +0xa
   12: w4 = *(u32 *)(r6 + 0x0)
   13: w7 = *(u32 *)(r6 + 0x4)
   14: r8 = r3
   15: w8 += 0xe
   16: if w8 > 0xfffe goto +0x5
   17: w8 = w8
   18: r4 += r8
   19: r8 = r4
   20: r8 += 0x1
   21: if r8 <= r7 goto +0x3
   22: *(u64 *)(r1 + 0x0) = r2
   23: w0 = 0x1
   24: exit
   25: w4 = *(u8 *)(r4 + 0x0)
   26: w4 = w4
   27: r7 = r2
   28: r7 += r4
   29: r4 = r3
   30: w4 += 0x1
   31: r3 = r4
   32: r2 = r7
   33: goto -0x17
   34: w0 = 0x0
   35: exit
        ; insn 2: MapFd total
