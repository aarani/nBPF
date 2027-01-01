object Nbpf.Compiler.Fixtures.PinnedMapKinds

PinnedMapKinds.Redirect:  ; 41 slots, stack 16 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r3 = 0xffffffff ll
    3: r2 = map[pinnedEvents] ll
    5: r4 = r10
    6: r4 += -0x8
    7: r5 = 0x4
    8: call 0x19
    9: *(u32 *)(r10 - 0x10) = 0x0
   10: r1 = map[pinnedArrays] ll
   12: r2 = r10
   13: r2 += -0x10
   14: call 0x1
   15: if r0 == 0x0 goto +0x9
   16: *(u32 *)(r10 - 0x10) = 0x0
   17: r1 = r0
   18: r2 = r10
   19: r2 += -0x10
   20: call 0x1
   21: if r0 == 0x0 goto +0x3
   22: r1 = *(u64 *)(r0 + 0x0)
   23: r1 += 0x1
   24: *(u64 *)(r0 + 0x0) = r1
   25: *(u32 *)(r10 - 0x10) = 0x1
   26: r1 = map[pinnedRoutes] ll
   28: r2 = r10
   29: r2 += -0x10
   30: call 0x1
   31: if r0 == 0x0 goto +0x2
   32: w0 = 0x2
   33: exit
   34: r1 = map[pinnedPorts] ll
   36: r2 = 0x1
   37: r3 = 0x0
   38: call 0x33
   39: w0 = w0
   40: exit
        ; insn 3: MapFd pinnedEvents
        ; insn 10: MapFd pinnedArrays
        ; insn 26: MapFd pinnedRoutes
        ; insn 34: MapFd pinnedPorts

PinnedMapKinds.Stack:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r2 = map[pinnedStacks] ll
    2: r3 = 0x0
    3: call 0x1b
    4: w0 = w0
    5: exit
        ; insn 0: MapFd pinnedStacks

PinnedMapKinds.Connect:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r1 = map[pinnedStorage] ll
    3: r3 = 0x0
    4: r4 = 0x1
    5: call 0x6b
    6: if r0 == 0x0 goto +0x3
    7: r1 = *(u64 *)(r0 + 0x0)
    8: r1 += 0x1
    9: *(u64 *)(r0 + 0x0) = r1
   10: w0 = 0x0
   11: exit
        ; insn 1: MapFd pinnedStorage
