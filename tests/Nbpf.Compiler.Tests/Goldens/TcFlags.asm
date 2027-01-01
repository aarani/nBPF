object Nbpf.Compiler.Fixtures.TcFlags

TcFlags.Reads:  ; 32 slots, stack 8 bytes (0 spilled)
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
   15: if r7 == 0x0 goto +0xe
   16: if r8 == 0x0 goto +0xd
   17: r4 = 0x80000000 ll
   19: r1 = r6
   20: r2 = 0x0
   21: r3 = 0x0
   22: call 0x32
   23: *(u64 *)(r7 + 0x0) = r0
   24: r1 = r6
   25: r2 = 0x0
   26: r3 = 0x1
   27: r4 = 0x1
   28: call 0x32
   29: *(u64 *)(r8 + 0x0) = r0
   30: w0 = 0x0
   31: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
