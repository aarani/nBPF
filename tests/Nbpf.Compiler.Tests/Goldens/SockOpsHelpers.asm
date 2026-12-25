object Nbpf.Compiler.Fixtures.SockOpsHelpers

SockOpsHelpers.Options:  ; 54 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: if w7 == 0x4 goto +0x2e
    3: if w7 == 0x5 goto +0x2d
    4: if w7 != 0xe goto +0x6
    5: r1 = 0x0
    6: r3 = r1
    7: r1 = r6
    8: r2 = 0x4
    9: call 0x90
   10: goto +0x29
   11: if w7 != 0xf goto +0xc
   12: *(u32 *)(r10 - 0x8) = 0x0
   13: *(u8 *)(r10 - 0x8) = 0xc8
   14: *(u8 *)(r10 - 0x7) = 0x4
   15: *(u16 *)(r10 - 0x6) = 0x1234
   16: r1 = 0x0
   17: r4 = r1
   18: r1 = r6
   19: r2 = r10
   20: r2 += -0x8
   21: r3 = 0x4
   22: call 0x8f
   23: goto +0x1c
   24: if w7 != 0xd goto +0x1b
   25: *(u32 *)(r10 - 0x10) = 0x0
   26: *(u8 *)(r10 - 0x10) = 0xc8
   27: r1 = 0x0
   28: r4 = r1
   29: r1 = r6
   30: r2 = r10
   31: r2 += -0x10
   32: r3 = 0x4
   33: call 0x8e
   34: r7 = r0
   35: *(u32 *)(r10 - 0x18) = 0x0
   36: r1 = map[seen] ll
   38: r2 = r10
   39: r2 += -0x18
   40: call 0x1
   41: r1 = r0
   42: if r1 == 0x0 goto +0x9
   43: r2 = 0x4
   44: if r7 != r2 goto +0x7
   45: w2 = *(u16 *)(r10 - 0xe)
   46: w2 = w2
   47: *(u64 *)(r1 + 0x0) = r2
   48: goto +0x3
   49: r1 = r6
   50: r2 = 0x50
   51: call 0x3b
   52: w0 = 0x1
   53: exit
        ; insn 36: MapFd seen
