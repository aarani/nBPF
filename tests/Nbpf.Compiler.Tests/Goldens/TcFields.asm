object Nbpf.Compiler.Fixtures.TcFields

TcFields.Reads:  ; 32 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x8) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x8) = 0x1
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: r8 = r0
   15: *(u32 *)(r10 - 0x8) = 0x2
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x8
   20: call 0x1
   21: if r7 == 0x0 goto +0x8
   22: if r8 == 0x0 goto +0x7
   23: if r0 == 0x0 goto +0x6
   24: w1 = *(u32 *)(r6 + 0x0)
   25: *(u64 *)(r7 + 0x0) = r1
   26: w1 = *(u32 *)(r6 + 0x10)
   27: *(u64 *)(r8 + 0x0) = r1
   28: w1 = *(u32 *)(r6 + 0x28)
   29: *(u64 *)(r0 + 0x0) = r1
   30: w0 = 0x0
   31: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
