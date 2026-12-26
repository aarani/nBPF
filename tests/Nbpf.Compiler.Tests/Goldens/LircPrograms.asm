object Nbpf.Compiler.Fixtures.LircPrograms

LircPrograms.Decode:  ; 18 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x7
    9: w2 = *(u32 *)(r6 + 0x0)
   10: w2 &= -0x1000000
   11: if w2 != 0x1000000 goto +0x4
   12: r2 = *(u64 *)(r1 + 0x0)
   13: r3 = 0x1
   14: r2 += r3
   15: *(u64 *)(r1 + 0x0) = r2
   16: w0 = 0x0
   17: exit
        ; insn 2: MapFd seen
