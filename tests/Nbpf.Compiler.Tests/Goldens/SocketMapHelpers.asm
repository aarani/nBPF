object Nbpf.Compiler.Fixtures.SocketMapHelpers

SocketMapHelpers.Enroll:  ; 46 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x0)
    2: if w1 == 0x5 goto +0x2
    3: w0 = 0x1
    4: exit
    5: *(u32 *)(r10 - 0x8) = 0x0
    6: r1 = 0x0
    7: r4 = r1
    8: r1 = r6
    9: r2 = map[socks] ll
   11: r3 = r10
   12: r3 += -0x8
   13: call 0x35
   14: r7 = r0
   15: r1 = 0x2a
   16: *(u64 *)(r10 - 0x10) = r1
   17: r1 = 0x1
   18: r4 = r1
   19: r1 = r6
   20: r2 = map[named] ll
   22: r3 = r10
   23: r3 += -0x10
   24: call 0x46
   25: r6 = r0
   26: *(u32 *)(r10 - 0x18) = 0x0
   27: r1 = map[seen] ll
   29: r2 = r10
   30: r2 += -0x18
   31: call 0x1
   32: r1 = r0
   33: if r1 == 0x0 goto +0x1
   34: *(u64 *)(r1 + 0x0) = r7
   35: *(u32 *)(r10 - 0x18) = 0x1
   36: r1 = map[seen] ll
   38: r2 = r10
   39: r2 += -0x18
   40: call 0x1
   41: r1 = r0
   42: if r1 == 0x0 goto +0x1
   43: *(u64 *)(r1 + 0x0) = r6
   44: w0 = 0x1
   45: exit
        ; insn 9: MapFd socks
        ; insn 20: MapFd named
        ; insn 27: MapFd seen
        ; insn 36: MapFd seen

SocketMapHelpers.Forward:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x1
    1: r4 = r2
    2: r2 = map[socks] ll
    4: r3 = 0x1
    5: call 0x3c
    6: r1 = r0
    7: w0 = w1
    8: exit
        ; insn 2: MapFd socks

SocketMapHelpers.ForwardByName:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x7
    1: *(u64 *)(r10 - 0x8) = r2
    2: r2 = 0x1
    3: r4 = r2
    4: r2 = map[named] ll
    6: r3 = r10
    7: r3 += -0x8
    8: call 0x47
    9: r1 = r0
   10: w0 = w1
   11: exit
        ; insn 4: MapFd named

SocketMapHelpers.Relay:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x1
    1: r4 = r2
    2: r2 = map[socks] ll
    4: r3 = 0x1
    5: call 0x34
    6: r1 = r0
    7: w0 = w1
    8: exit
        ; insn 2: MapFd socks

SocketMapHelpers.RelayByName:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r2 = 0x7
    1: *(u64 *)(r10 - 0x8) = r2
    2: r2 = 0x1
    3: r4 = r2
    4: r2 = map[named] ll
    6: r3 = r10
    7: r3 += -0x8
    8: call 0x48
    9: r1 = r0
   10: w0 = w1
   11: exit
        ; insn 4: MapFd named
