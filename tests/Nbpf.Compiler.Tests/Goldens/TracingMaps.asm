object Nbpf.Compiler.Fixtures.TracingMaps

TracingMaps.OnSyscall:  ; 20 slots, stack 8 bytes (0 spilled)
    0: call TracingMaps.IsTheTest
    1: if w0 == 0x0 goto +0x10
    2: call 0x9e
    3: *(u64 *)(r10 - 0x8) = 0x64
    4: r2 = r0
    5: r1 = map[perTask] ll
    7: r3 = r10
    8: r3 += -0x8
    9: r4 = 0x1
   10: call 0x9c
   11: if r0 == 0x0 goto +0x6
   12: r1 = *(u64 *)(r0 + 0x0)
   13: r1 += 0x1
   14: *(u64 *)(r0 + 0x0) = r1
   15: r2 = *(u64 *)(r0 + 0x0)
   16: r1 = 0x5
   17: call TracingMaps.Store
   18: w0 = 0x0
   19: exit
        ; insn 0: Call TracingMaps.IsTheTest
        ; insn 5: MapFd perTask
        ; insn 17: Call TracingMaps.Store

TracingMaps.OnSleep:  ; 71 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: call TracingMaps.IsTheTest
    2: if w0 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: r1 = r6
    6: r2 = map[stacks] ll
    8: r3 = 0x0
    9: call 0x1b
   10: r2 = r0
   11: r1 = 0x0
   12: call TracingMaps.Store
   13: r1 = r6
   14: r2 = map[userStacks] ll
   16: r3 = 0x100
   17: call 0x1b
   18: r2 = r0
   19: r1 = 0x3
   20: call TracingMaps.Store
   21: r1 = map[cgroups] ll
   23: r2 = 0x0
   24: call 0x25
   25: r2 = r0
   26: r1 = 0x1
   27: call TracingMaps.Store
   28: r2 = 0xffffffff ll
   30: r1 = map[counters] ll
   32: call 0x16
   33: r2 = r0
   34: r1 = 0x2
   35: call TracingMaps.Store
   36: *(u64 *)(r10 - 0x18) = 0x0
   37: *(u64 *)(r10 - 0x10) = 0x0
   38: *(u64 *)(r10 - 0x8) = 0x0
   39: r2 = 0xffffffff ll
   41: r1 = map[counters] ll
   43: r3 = r10
   44: r3 += -0x18
   45: r4 = 0x18
   46: call 0x37
   47: if r0 != 0x0 goto +0x3
   48: r2 = *(u64 *)(r10 - 0x18)
   49: r1 = 0x4
   50: call TracingMaps.Store
   51: call 0x9e
   52: r6 = r0
   53: r2 = r6
   54: r1 = map[perTask] ll
   56: call 0x9d
   57: if r0 != 0x0 goto +0x9
   58: r2 = r6
   59: r1 = map[perTask] ll
   61: r3 = 0x0
   62: r4 = 0x0
   63: call 0x9c
   64: if r0 != 0x0 goto +0x2
   65: r2 = 0x1
   66: goto +0x1
   67: r2 = 0x0
   68: r1 = 0x8
   69: call TracingMaps.Store
   70: goto -0x44
        ; insn 1: Call TracingMaps.IsTheTest
        ; insn 6: MapFd stacks
        ; insn 12: Call TracingMaps.Store
        ; insn 14: MapFd userStacks
        ; insn 20: Call TracingMaps.Store
        ; insn 21: MapFd cgroups
        ; insn 27: Call TracingMaps.Store
        ; insn 30: MapFd counters
        ; insn 35: Call TracingMaps.Store
        ; insn 41: MapFd counters
        ; insn 50: Call TracingMaps.Store
        ; insn 54: MapFd perTask
        ; insn 59: MapFd perTask
        ; insn 69: Call TracingMaps.Store

TracingMaps.OnConnect:  ; 18 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: call TracingMaps.IsTheTest
    2: if w0 == 0x0 goto +0xd
    3: r2 = r6
    4: r1 = map[perSocket] ll
    6: r3 = 0x0
    7: r4 = 0x1
    8: call 0x6b
    9: if r0 == 0x0 goto +0x6
   10: r1 = *(u64 *)(r0 + 0x0)
   11: r1 += 0x1
   12: *(u64 *)(r0 + 0x0) = r1
   13: r2 = *(u64 *)(r0 + 0x0)
   14: r1 = 0x6
   15: call TracingMaps.Store
   16: w0 = 0x0
   17: exit
        ; insn 1: Call TracingMaps.IsTheTest
        ; insn 4: MapFd perSocket
        ; insn 15: Call TracingMaps.Store

TracingMaps.OnReceive:  ; 21 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r6 = *(u64 *)(r1 + 0x0)
    2: call TracingMaps.IsTheTest
    3: if w0 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: *(u32 *)(r10 - 0x8) = 0x736b62
    7: *(u32 *)(r10 - 0x4) = 0x1
    8: r3 = 0xffffffff ll
   10: r1 = r6
   11: r2 = map[packets] ll
   13: r4 = r10
   14: r4 += -0x8
   15: r5 = 0x8
   16: call 0x6f
   17: r1 = 0x7
   18: r2 = 0x1
   19: call TracingMaps.Store
   20: goto -0x11
        ; insn 2: Call TracingMaps.IsTheTest
        ; insn 11: MapFd packets
        ; insn 19: Call TracingMaps.Store

TracingMaps.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

TracingMaps.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[results] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd results
