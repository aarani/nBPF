object Nbpf.Compiler.Fixtures.TcHelpers

TcHelpers.Reads:  ; 61 slots, stack 24 bytes (8 spilled)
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
   21: *(u64 *)(r10 - 0x18) = r0
   22: if r7 == 0x0 goto +0x24
   23: if r8 == 0x0 goto +0x23
   24: r0 = *(u64 *)(r10 - 0x18)
   25: if r0 == 0x0 goto +0x21
   26: *(u16 *)(r10 - 0x8) = 0x0
   27: r1 = r6
   28: r2 = 0xc
   29: r3 = r10
   30: r3 += -0x8
   31: r4 = 0x2
   32: call 0x1a
   33: r9 = r0
   34: r1 = r6
   35: r2 = 0x14
   36: call 0x27
   37: r1 = r0
   38: w2 = *(u32 *)(r6 + 0x4c)
   39: w3 = *(u32 *)(r6 + 0x50)
   40: r4 = r2
   41: r4 += 0x1
   42: if r4 <= r3 goto +0x2
   43: w0 = 0x2
   44: exit
   45: if r9 != 0x0 goto +0x2
   46: w3 = *(u16 *)(r10 - 0x8)
   47: goto +0x2
   48: w4 = -0x1
   49: r3 = r4
   50: w3 = w3
   51: *(u64 *)(r7 + 0x0) = r3
   52: *(u64 *)(r8 + 0x0) = r1
   53: w1 = *(u8 *)(r2 + 0x0)
   54: w1 = w1
   55: r0 = *(u64 *)(r10 - 0x18)
   56: *(u64 *)(r0 + 0x0) = r1
   57: w0 = 0x0
   58: exit
   59: w0 = 0x0
   60: exit
        ; insn 2: MapFd seen
        ; insn 9: MapFd seen
        ; insn 16: MapFd seen
