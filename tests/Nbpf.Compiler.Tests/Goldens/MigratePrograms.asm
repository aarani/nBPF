object Nbpf.Compiler.Fixtures.MigratePrograms

MigratePrograms.Move:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x4
    9: r2 = *(u64 *)(r1 + 0x0)
   10: r3 = 0x1
   11: r2 += r3
   12: *(u64 *)(r1 + 0x0) = r2
   13: r6 = *(u64 *)(r6 + 0x30)
   14: if r6 == 0x0 goto +0xb
   15: *(u32 *)(r10 - 0x8) = 0x1
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x1
   21: r1 = r0
   22: if r1 == 0x0 goto +0x3
   23: w2 = *(u32 *)(r6 + 0x4)
   24: w2 = w2
   25: *(u64 *)(r1 + 0x0) = r2
   26: w0 = 0x1
   27: exit
        ; insn 2: MapFd seen
        ; insn 16: MapFd seen
