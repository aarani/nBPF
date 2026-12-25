object Nbpf.Compiler.Fixtures.TracingMaps

TracingMaps.OnSyscall:  ; 28 slots, stack 8 bytes (0 spilled)
    0: call TracingMaps.IsTheTest
    1: r1 = r0
    2: if w1 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: call 0x9e
    6: r1 = r0
    7: r2 = 0x64
    8: *(u64 *)(r10 - 0x8) = r2
    9: r2 = r1
   10: r1 = map[perTask] ll
   12: r3 = r10
   13: r3 += -0x8
   14: r4 = 0x1
   15: call 0x9c
   16: r1 = r0
   17: if r1 == 0x0 goto +0x8
   18: r2 = *(u64 *)(r1 + 0x0)
   19: r3 = 0x1
   20: r2 += r3
   21: *(u64 *)(r1 + 0x0) = r2
   22: r1 = *(u64 *)(r1 + 0x0)
   23: r2 = r1
   24: r1 = 0x5
   25: call TracingMaps.Store
   26: w0 = 0x0
   27: exit
        ; insn 0: Call TracingMaps.IsTheTest
        ; insn 10: MapFd perTask
        ; insn 25: Call TracingMaps.Store

TracingMaps.OnSleep:  ; 88 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: call TracingMaps.IsTheTest
    2: r1 = r0
    3: if w1 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: r1 = 0x0
    7: r3 = r1
    8: r1 = r6
    9: r2 = map[stacks] ll
   11: call 0x1b
   12: r1 = r0
   13: r2 = r1
   14: r1 = 0x0
   15: call TracingMaps.Store
   16: r1 = 0x100
   17: r3 = r1
   18: r1 = r6
   19: r2 = map[userStacks] ll
   21: call 0x1b
   22: r1 = r0
   23: r2 = r1
   24: r1 = 0x3
   25: call TracingMaps.Store
   26: r1 = map[cgroups] ll
   28: r2 = 0x0
   29: call 0x25
   30: r1 = r0
   31: r2 = r1
   32: r1 = 0x1
   33: call TracingMaps.Store
   34: r1 = 0xffffffff ll
   36: r2 = r1
   37: r1 = map[counters] ll
   39: call 0x16
   40: r1 = r0
   41: r2 = r1
   42: r1 = 0x2
   43: call TracingMaps.Store
   44: *(u64 *)(r10 - 0x18) = 0x0
   45: *(u64 *)(r10 - 0x10) = 0x0
   46: *(u64 *)(r10 - 0x8) = 0x0
   47: r1 = 0xffffffff ll
   49: r2 = r1
   50: r1 = map[counters] ll
   52: r3 = r10
   53: r3 += -0x18
   54: r4 = 0x18
   55: call 0x37
   56: r1 = r0
   57: if r1 != 0x0 goto +0x4
   58: r1 = *(u64 *)(r10 - 0x18)
   59: r2 = r1
   60: r1 = 0x4
   61: call TracingMaps.Store
   62: call 0x9e
   63: r6 = r0
   64: r2 = r6
   65: r1 = map[perTask] ll
   67: call 0x9d
   68: r1 = r0
   69: if r1 != 0x0 goto +0xb
   70: r2 = r6
   71: r1 = map[perTask] ll
   73: r3 = 0x0
   74: r4 = 0x0
   75: call 0x9c
   76: r1 = r0
   77: if r1 == 0x0 goto +0x1
   78: goto +0x2
   79: r1 = 0x1
   80: goto +0x2
   81: r2 = 0x0
   82: r1 = r2
   83: r2 = r1
   84: r1 = 0x8
   85: call TracingMaps.Store
   86: w0 = 0x0
   87: exit
        ; insn 1: Call TracingMaps.IsTheTest
        ; insn 9: MapFd stacks
        ; insn 15: Call TracingMaps.Store
        ; insn 19: MapFd userStacks
        ; insn 25: Call TracingMaps.Store
        ; insn 26: MapFd cgroups
        ; insn 33: Call TracingMaps.Store
        ; insn 37: MapFd counters
        ; insn 43: Call TracingMaps.Store
        ; insn 50: MapFd counters
        ; insn 61: Call TracingMaps.Store
        ; insn 65: MapFd perTask
        ; insn 71: MapFd perTask
        ; insn 85: Call TracingMaps.Store

TracingMaps.OnConnect:  ; 24 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: call TracingMaps.IsTheTest
    2: r1 = r0
    3: if w1 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: r2 = r6
    7: r1 = map[perSocket] ll
    9: r3 = 0x0
   10: r4 = 0x1
   11: call 0x6b
   12: r1 = r0
   13: if r1 == 0x0 goto +0x8
   14: r2 = *(u64 *)(r1 + 0x0)
   15: r3 = 0x1
   16: r2 += r3
   17: *(u64 *)(r1 + 0x0) = r2
   18: r1 = *(u64 *)(r1 + 0x0)
   19: r2 = r1
   20: r1 = 0x6
   21: call TracingMaps.Store
   22: w0 = 0x0
   23: exit
        ; insn 1: Call TracingMaps.IsTheTest
        ; insn 7: MapFd perSocket
        ; insn 21: Call TracingMaps.Store

TracingMaps.OnReceive:  ; 25 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r6 = *(u64 *)(r1 + 0x0)
    2: call TracingMaps.IsTheTest
    3: r1 = r0
    4: if w1 != 0x0 goto +0x2
    5: w0 = 0x0
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x736b62
    8: *(u32 *)(r10 - 0x4) = 0x1
    9: r1 = 0xffffffff ll
   11: r3 = r1
   12: r1 = r6
   13: r2 = map[packets] ll
   15: r4 = r10
   16: r4 += -0x8
   17: r5 = 0x8
   18: call 0x6f
   19: r1 = 0x1
   20: r2 = r1
   21: r1 = 0x7
   22: call TracingMaps.Store
   23: w0 = 0x0
   24: exit
        ; insn 2: Call TracingMaps.IsTheTest
        ; insn 13: MapFd packets
        ; insn 22: Call TracingMaps.Store

TracingMaps.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

TracingMaps.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[results] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd results
