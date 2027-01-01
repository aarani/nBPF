object Nbpf.Compiler.Fixtures.SockOpsHelpers

SockOpsHelpers.Options:  ; 48 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w7 = *(u32 *)(r6 + 0x0)
    2: if w7 == 0x4 goto +0x28
    3: if w7 == 0x5 goto +0x27
    4: if w7 != 0xe goto +0x5
    5: r1 = r6
    6: r2 = 0x4
    7: r3 = 0x0
    8: call 0x90
    9: goto +0x24
   10: if w7 != 0xf goto +0xb
   11: *(u32 *)(r10 - 0x8) = 0x0
   12: *(u8 *)(r10 - 0x8) = 0xc8
   13: *(u8 *)(r10 - 0x7) = 0x4
   14: *(u16 *)(r10 - 0x6) = 0x1234
   15: r1 = r6
   16: r2 = r10
   17: r2 += -0x8
   18: r3 = 0x4
   19: r4 = 0x0
   20: call 0x8f
   21: goto +0x18
   22: if w7 != 0xd goto +0x17
   23: *(u32 *)(r10 - 0x10) = 0x0
   24: *(u8 *)(r10 - 0x10) = 0xc8
   25: r1 = r6
   26: r2 = r10
   27: r2 += -0x10
   28: r3 = 0x4
   29: r4 = 0x0
   30: call 0x8e
   31: r7 = r0
   32: *(u32 *)(r10 - 0x18) = 0x0
   33: r1 = map[seen] ll
   35: r2 = r10
   36: r2 += -0x18
   37: call 0x1
   38: if r0 == 0x0 goto +0x7
   39: if r7 != 0x4 goto +0x6
   40: w1 = *(u16 *)(r10 - 0xe)
   41: *(u64 *)(r0 + 0x0) = r1
   42: goto +0x3
   43: r1 = r6
   44: r2 = 0x50
   45: call 0x3b
   46: w0 = 0x1
   47: exit
        ; insn 33: MapFd seen
