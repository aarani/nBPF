object Nbpf.Compiler.Fixtures.TcClassifier

TcClassifier.Classify:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x11
    9: w2 = *(u32 *)(r6 + 0x4c)
   10: w3 = *(u32 *)(r6 + 0x50)
   11: r4 = r2
   12: r4 += 0x1
   13: if r4 <= r3 goto +0x2
   14: w0 = 0x0
   15: exit
   16: r3 = *(u64 *)(r1 + 0x0)
   17: r4 = 0x1
   18: r3 += r4
   19: *(u64 *)(r1 + 0x0) = r3
   20: w1 = *(u8 *)(r2 + 0x0)
   21: if w1 == 0xff goto +0x2
   22: w0 = 0x0
   23: exit
   24: w0 = 0x2
   25: exit
   26: w0 = 0x0
   27: exit
        ; insn 2: MapFd seen
