object Nbpf.Compiler.Fixtures.LircPrograms

LircPrograms.Decode:  ; 16 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x6
    8: w1 = *(u32 *)(r6 + 0x0)
    9: w1 &= -0x1000000
   10: if w1 != 0x1000000 goto +0x3
   11: r1 = *(u64 *)(r0 + 0x0)
   12: r1 += 0x1
   13: *(u64 *)(r0 + 0x0) = r1
   14: w0 = 0x0
   15: exit
        ; insn 2: MapFd seen
