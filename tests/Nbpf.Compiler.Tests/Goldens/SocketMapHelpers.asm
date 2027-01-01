object Nbpf.Compiler.Fixtures.SocketMapHelpers

SocketMapHelpers.Enroll:  ; 39 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: if w1 != 0x5 goto +0x22
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r1 = r6
    5: r2 = map[socks] ll
    7: r3 = r10
    8: r3 += -0x8
    9: r4 = 0x0
   10: call 0x35
   11: r7 = r0
   12: *(u64 *)(r10 - 0x10) = 0x2a
   13: r1 = r6
   14: r2 = map[named] ll
   16: r3 = r10
   17: r3 += -0x10
   18: r4 = 0x1
   19: call 0x46
   20: r6 = r0
   21: *(u32 *)(r10 - 0x18) = 0x0
   22: r1 = map[seen] ll
   24: r2 = r10
   25: r2 += -0x18
   26: call 0x1
   27: if r0 == 0x0 goto +0x1
   28: *(u64 *)(r0 + 0x0) = r7
   29: *(u32 *)(r10 - 0x18) = 0x1
   30: r1 = map[seen] ll
   32: r2 = r10
   33: r2 += -0x18
   34: call 0x1
   35: if r0 == 0x0 goto +0x1
   36: *(u64 *)(r0 + 0x0) = r6
   37: w0 = 0x1
   38: exit
        ; insn 5: MapFd socks
        ; insn 14: MapFd named
        ; insn 22: MapFd seen
        ; insn 30: MapFd seen

SocketMapHelpers.Forward:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r2 = map[socks] ll
    2: r3 = 0x1
    3: r4 = 0x1
    4: call 0x3c
    5: w0 = w0
    6: exit
        ; insn 0: MapFd socks

SocketMapHelpers.ForwardByName:  ; 9 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x7
    1: r2 = map[named] ll
    3: r3 = r10
    4: r3 += -0x8
    5: r4 = 0x1
    6: call 0x47
    7: w0 = w0
    8: exit
        ; insn 1: MapFd named

SocketMapHelpers.Relay:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r2 = map[socks] ll
    2: r3 = 0x1
    3: r4 = 0x1
    4: call 0x34
    5: w0 = w0
    6: exit
        ; insn 0: MapFd socks

SocketMapHelpers.RelayByName:  ; 9 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x7
    1: r2 = map[named] ll
    3: r3 = r10
    4: r3 += -0x8
    5: r4 = 0x1
    6: call 0x48
    7: w0 = w0
    8: exit
        ; insn 1: MapFd named
