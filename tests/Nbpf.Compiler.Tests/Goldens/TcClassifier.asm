object Nbpf.Compiler.Fixtures.TcClassifier

TcClassifier.Classify:  ; 33 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x14
    9: w2 = *(u32 *)(r6 + 0x4c)
   10: w3 = *(u32 *)(r6 + 0x50)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 > r3 goto +0x11
   14: w2 = *(u8 *)(r2 + 0x0)
   15: *(u8 *)(r10 - 0x8) = w2
   16: goto +0x2
   17: w0 = 0x0
   18: exit
   19: r2 = *(u64 *)(r1 + 0x0)
   20: r3 = 0x1
   21: r2 += r3
   22: *(u64 *)(r1 + 0x0) = r2
   23: w1 = *(u8 *)(r10 - 0x8)
   24: if w1 == 0xff goto +0x2
   25: w0 = 0x0
   26: exit
   27: w0 = 0x2
   28: exit
   29: w0 = 0x0
   30: exit
   31: *(u8 *)(r10 - 0x8) = 0x0
   32: goto -0x10
        ; insn 2: MapFd seen
