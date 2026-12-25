object Nbpf.Compiler.Fixtures.TcFlags

TcFlags.Reads:  ; 38 slots, stack 8 bytes (0 spilled)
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
   15: if r7 == 0x0 goto +0x14
   16: if r8 == 0x0 goto +0x13
   17: r1 = 0x80000000 ll
   19: r4 = r1
   20: r1 = r6
   21: r2 = 0x0
   22: r3 = 0x0
   23: call 0x32
   24: r1 = r0
   25: *(u64 *)(r7 + 0x0) = r1
   26: r1 = 0x1
   27: r4 = r1
   28: r1 = r6
   29: r2 = 0x0
   30: r3 = 0x1
   31: call 0x32
   32: r1 = r0
   33: *(u64 *)(r8 + 0x0) = r1
   34: w0 = 0x0
   35: exit
   36: w0 = 0x0
   37: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
