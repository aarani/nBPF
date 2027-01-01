object Nbpf.Compiler.Fixtures.TcHelpers

TcHelpers.Reads:  ; 55 slots, stack 24 bytes (8 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x10) = 0x1
    9: r1 = map[seen] ll
   11: r2 = r10
   12: r2 += -0x10
   13: call 0x1
   14: r8 = r0
   15: *(u32 *)(r10 - 0x10) = 0x2
   16: r1 = map[seen] ll
   18: r2 = r10
   19: r2 += -0x10
   20: call 0x1
   21: r9 = r0
   22: if r7 == 0x0 goto +0x1e
   23: if r8 == 0x0 goto +0x1d
   24: if r9 == 0x0 goto +0x1c
   25: *(u16 *)(r10 - 0x8) = 0x0
   26: r1 = r6
   27: r2 = 0xc
   28: r3 = r10
   29: r3 += -0x8
   30: r4 = 0x2
   31: call 0x1a
   32: *(u64 *)(r10 - 0x18) = r0
   33: r1 = r6
   34: r2 = 0x14
   35: call 0x27
   36: r1 = r0
   37: w2 = *(u32 *)(r6 + 0x4c)
   38: w3 = *(u32 *)(r6 + 0x50)
   39: r4 = r2
   40: r4 += 0x1
   41: if r4 <= r3 goto +0x2
   42: w0 = 0x2
   43: exit
   44: r0 = *(u64 *)(r10 - 0x18)
   45: if r0 != 0x0 goto +0x2
   46: w3 = *(u16 *)(r10 - 0x8)
   47: goto +0x1
   48: w3 = -0x1
   49: *(u64 *)(r7 + 0x0) = r3
   50: *(u64 *)(r8 + 0x0) = r1
   51: w1 = *(u8 *)(r2 + 0x0)
   52: *(u64 *)(r9 + 0x0) = r1
   53: w0 = 0x0
   54: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
