object Nbpf.Compiler.Fixtures.LoopOverPacket

LoopOverPacket.Run:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[total] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x12
    8: r1 = 0x0
    9: w2 = 0x0
   10: if w2 >= 0x14 goto +0x8
   11: w3 = *(u32 *)(r6 + 0x0)
   12: w4 = *(u32 *)(r6 + 0x4)
   13: r5 = r2
   14: w5 += 0xe
   15: r3 += r5
   16: r5 = r3
   17: r5 += 0x1
   18: if r5 <= r4 goto +0x3
   19: *(u64 *)(r0 + 0x0) = r1
   20: w0 = 0x1
   21: exit
   22: w3 = *(u8 *)(r3 + 0x0)
   23: r1 += r3
   24: w2 += 0x1
   25: goto -0x10
   26: w0 = 0x0
   27: exit
        ; insn 2: MapFd total
