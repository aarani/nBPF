object Nbpf.Compiler.Fixtures.SocketOptionHelpers

SocketOptionHelpers.Prioritize:  ; 33 slots, stack 16 bytes (0 spilled)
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
   13: r2 = r0
   14: r1 = 0x0
   15: call SocketOptionHelpers.Set
   16: *(u32 *)(r10 - 0x10) = 0x0
   17: r1 = r6
   18: r2 = 0x1
   19: r3 = 0xc
   20: r4 = r10
   21: r4 += -0x10
   22: r5 = 0x4
   23: call 0x39
   24: r2 = r0
   25: r1 = 0x1
   26: call SocketOptionHelpers.Set
   27: w2 = *(u32 *)(r10 - 0x10)
   28: r2 <<= 0x20
   29: r2 s>>= 0x20
   30: r1 = 0x2
   31: call SocketOptionHelpers.Set
   32: goto -0x1e
        ; insn 15: Call SocketOptionHelpers.Set
        ; insn 26: Call SocketOptionHelpers.Set
        ; insn 31: Call SocketOptionHelpers.Set

SocketOptionHelpers.OnKeepalive:  ; 35 slots, stack 16 bytes (0 spilled)
    0: w2 = *(u32 *)(r1 + 0x18)
    1: if w2 != 0x1 goto +0x1f
    2: w2 = *(u32 *)(r1 + 0x1c)
    3: if w2 != 0x9 goto +0x1d
    4: r6 = *(u64 *)(r1 + 0x0)
    5: if r6 == 0x0 goto +0x1b
    6: *(u32 *)(r10 - 0x8) = 0x6
    7: r1 = r6
    8: r2 = 0x1
    9: r3 = 0xc
   10: r4 = r10
   11: r4 += -0x8
   12: r5 = 0x4
   13: call 0x31
   14: r2 = r0
   15: r1 = 0x3
   16: call SocketOptionHelpers.Set
   17: *(u32 *)(r10 - 0x10) = 0x0
   18: r1 = r6
   19: r2 = 0x1
   20: r3 = 0xc
   21: r4 = r10
   22: r4 += -0x10
   23: r5 = 0x4
   24: call 0x39
   25: r2 = r0
   26: r1 = 0x4
   27: call SocketOptionHelpers.Set
   28: w2 = *(u32 *)(r10 - 0x10)
   29: r2 <<= 0x20
   30: r2 s>>= 0x20
   31: r1 = 0x5
   32: call SocketOptionHelpers.Set
   33: w0 = 0x1
   34: exit
        ; insn 16: Call SocketOptionHelpers.Set
        ; insn 27: Call SocketOptionHelpers.Set
        ; insn 32: Call SocketOptionHelpers.Set

SocketOptionHelpers.Set:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
