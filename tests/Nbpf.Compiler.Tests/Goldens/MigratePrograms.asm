object Nbpf.Compiler.Fixtures.MigratePrograms

MigratePrograms.Move:  ; 24 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x3
    8: r1 = *(u64 *)(r0 + 0x0)
    9: r1 += 0x1
   10: *(u64 *)(r0 + 0x0) = r1
   11: r6 = *(u64 *)(r6 + 0x30)
   12: if r6 == 0x0 goto +0x9
   13: *(u32 *)(r10 - 0x8) = 0x1
   14: r1 = map[seen] ll
   16: r2 = r10
   17: r2 += -0x8
   18: call 0x1
   19: if r0 == 0x0 goto +0x2
   20: w1 = *(u32 *)(r6 + 0x4)
   21: *(u64 *)(r0 + 0x0) = r1
   22: w0 = 0x1
   23: exit
        ; insn 2: MapFd seen
        ; insn 14: MapFd seen
