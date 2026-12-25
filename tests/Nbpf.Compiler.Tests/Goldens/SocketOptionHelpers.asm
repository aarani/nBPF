object Nbpf.Compiler.Fixtures.SocketOptionHelpers

SocketOptionHelpers.Prioritize:  ; 38 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: if w1 == 0x4 goto +0x2
    3: w0 = 0x1
    4: exit
    5: *(u32 *)(r10 - 0x8) = 0x4
    6: r1 = r6
    7: r2 = 0x1
    8: r3 = 0xc
    9: r4 = r10
   10: r4 += -0x8
   11: r5 = 0x4
   12: call 0x31
   13: r1 = r0
   14: r2 = r1
   15: r1 = 0x0
   16: call SocketOptionHelpers.Set
   17: *(u32 *)(r10 - 0x10) = 0x0
   18: r1 = r6
   19: r2 = 0x1
   20: r3 = 0xc
   21: r4 = r10
   22: r4 += -0x10
   23: r5 = 0x4
   24: call 0x39
   25: r1 = r0
   26: r2 = r1
   27: r1 = 0x1
   28: call SocketOptionHelpers.Set
   29: w1 = *(u32 *)(r10 - 0x10)
   30: w1 = w1
   31: r1 <<= 0x20
   32: r1 s>>= 0x20
   33: r2 = r1
   34: r1 = 0x2
   35: call SocketOptionHelpers.Set
   36: w0 = 0x1
   37: exit
        ; insn 16: Call SocketOptionHelpers.Set
        ; insn 28: Call SocketOptionHelpers.Set
        ; insn 35: Call SocketOptionHelpers.Set

SocketOptionHelpers.OnKeepalive:  ; 43 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x18)
    1: if w2 != 0x1 goto +0x27
    2: w2 = *(u32 *)(r1 + 0x1c)
    3: if w2 != 0x9 goto +0x25
    4: r6 = *(u64 *)(r1 + 0x0)
    5: if r6 == 0x0 goto +0x21
    6: *(u32 *)(r10 - 0x8) = 0x6
    7: r1 = r6
    8: r2 = 0x1
    9: r3 = 0xc
   10: r4 = r10
   11: r4 += -0x8
   12: r5 = 0x4
   13: call 0x31
   14: r1 = r0
   15: r2 = r1
   16: r1 = 0x3
   17: call SocketOptionHelpers.Set
   18: *(u32 *)(r10 - 0x10) = 0x0
   19: r1 = r6
   20: r2 = 0x1
   21: r3 = 0xc
   22: r4 = r10
   23: r4 += -0x10
   24: r5 = 0x4
   25: call 0x39
   26: r1 = r0
   27: r2 = r1
   28: r1 = 0x4
   29: call SocketOptionHelpers.Set
   30: w1 = *(u32 *)(r10 - 0x10)
   31: w1 = w1
   32: r1 <<= 0x20
   33: r1 s>>= 0x20
   34: r2 = r1
   35: r1 = 0x5
   36: call SocketOptionHelpers.Set
   37: w0 = 0x1
   38: exit
   39: w0 = 0x1
   40: exit
   41: w0 = 0x1
   42: exit
        ; insn 17: Call SocketOptionHelpers.Set
        ; insn 29: Call SocketOptionHelpers.Set
        ; insn 36: Call SocketOptionHelpers.Set

SocketOptionHelpers.Set:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen
