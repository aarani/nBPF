object Nbpf.Compiler.Fixtures.TcFields

TcFields.Reads:  ; 38 slots, stack 8 bytes (0 spilled)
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
   21: r1 = r0
   22: if r7 == 0x0 goto +0xd
   23: if r8 == 0x0 goto +0xc
   24: if r1 == 0x0 goto +0xb
   25: w2 = *(u32 *)(r6 + 0x0)
   26: w2 = w2
   27: *(u64 *)(r7 + 0x0) = r2
   28: w2 = *(u32 *)(r6 + 0x10)
   29: w2 = w2
   30: *(u64 *)(r8 + 0x0) = r2
   31: w2 = *(u32 *)(r6 + 0x28)
   32: w2 = w2
   33: *(u64 *)(r1 + 0x0) = r2
   34: w0 = 0x0
   35: exit
   36: w0 = 0x0
   37: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
