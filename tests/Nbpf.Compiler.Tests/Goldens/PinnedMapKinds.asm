object Nbpf.Compiler.Fixtures.PinnedMapKinds

PinnedMapKinds.Redirect:  ; 47 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r2 = 0xffffffff ll
    3: r3 = r2
    4: r2 = map[pinnedEvents] ll
    6: r4 = r10
    7: r4 += -0x8
    8: r5 = 0x4
    9: call 0x19
   10: *(u32 *)(r10 - 0x10) = 0x0
   11: r1 = map[pinnedArrays] ll
   13: r2 = r10
   14: r2 += -0x10
   15: call 0x1
   16: r1 = r0
   17: if r1 == 0x0 goto +0xa
   18: *(u32 *)(r10 - 0x10) = 0x0
   19: r2 = r10
   20: r2 += -0x10
   21: call 0x1
   22: r1 = r0
   23: if r1 == 0x0 goto +0x4
   24: r2 = *(u64 *)(r1 + 0x0)
   25: r3 = 0x1
   26: r2 += r3
   27: *(u64 *)(r1 + 0x0) = r2
   28: *(u32 *)(r10 - 0x10) = 0x1
   29: r1 = map[pinnedRoutes] ll
   31: r2 = r10
   32: r2 += -0x10
   33: call 0x1
   34: r1 = r0
   35: if r1 == 0x0 goto +0x2
   36: w0 = 0x2
   37: exit
   38: r1 = 0x0
   39: r3 = r1
   40: r1 = map[pinnedPorts] ll
   42: r2 = 0x1
   43: call 0x33
   44: r1 = r0
   45: w0 = w1
   46: exit
        ; insn 4: MapFd pinnedEvents
        ; insn 11: MapFd pinnedArrays
        ; insn 29: MapFd pinnedRoutes
        ; insn 40: MapFd pinnedPorts

PinnedMapKinds.Stack:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r2 = 0x0
    1: r3 = r2
    2: r2 = map[pinnedStacks] ll
    4: call 0x1b
    5: r1 = r0
    6: w1 = w1
    7: w0 = w1
    8: exit
        ; insn 2: MapFd pinnedStacks

PinnedMapKinds.Connect:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r2 = r1
    2: r1 = map[pinnedStorage] ll
    4: r3 = 0x0
    5: r4 = 0x1
    6: call 0x6b
    7: r1 = r0
    8: if r1 == 0x0 goto +0x4
    9: r2 = *(u64 *)(r1 + 0x0)
   10: r3 = 0x1
   11: r2 += r3
   12: *(u64 *)(r1 + 0x0) = r2
   13: w0 = 0x0
   14: exit
        ; insn 2: MapFd pinnedStorage
