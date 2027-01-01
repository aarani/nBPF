object Nbpf.Compiler.Fixtures.TcClassifier

TcClassifier.Classify:  ; 22 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0xc
    8: w1 = *(u32 *)(r6 + 0x4c)
    9: w2 = *(u32 *)(r6 + 0x50)
   10: r3 = r1
   11: r3 += 0x1
   12: if r3 > r2 goto +0x7
   13: r2 = *(u64 *)(r0 + 0x0)
   14: r2 += 0x1
   15: *(u64 *)(r0 + 0x0) = r2
   16: w1 = *(u8 *)(r1 + 0x0)
   17: if w1 != 0xff goto +0x2
   18: w0 = 0x2
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 2: MapFd seen
