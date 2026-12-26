object Nbpf.Compiler.Fixtures.NewTaskTracepoints

NewTaskTracepoints.Raw:  ; 38 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r7 = *(u64 *)(r6 + 0x0)
    3: r8 = *(u64 *)(r6 + 0x8)
    4: call NewTaskTracepoints.IsTheTest
    5: r1 = r0
    6: if w1 != 0x0 goto +0x2
    7: w0 = 0x0
    8: exit
    9: r1 = r7
   10: r1 += 0xaf4
   11: r3 = r1
   12: r1 = r10
   13: r1 += -0x8
   14: r2 = 0x4
   15: call 0x71
   16: w1 = *(u32 *)(r10 - 0x8)
   17: w1 = w1
   18: r1 <<= 0x20
   19: r1 s>>= 0x20
   20: r2 = r1
   21: r1 = 0x0
   22: call NewTaskTracepoints.Store
   23: r2 = r8
   24: r1 = 0x1
   25: call NewTaskTracepoints.Store
   26: r1 = *(u64 *)(r6 + 0x8)
   27: r2 = r1
   28: r1 = 0x2
   29: call NewTaskTracepoints.Store
   30: call 0xe
   31: r1 = r0
   32: r1 >>= 0x20
   33: r2 = r1
   34: r1 = 0x6
   35: call NewTaskTracepoints.Store
   36: w0 = 0x0
   37: exit
        ; insn 4: Call NewTaskTracepoints.IsTheTest
        ; insn 10: CoreFieldOffset task_struct.tgid
        ; insn 22: Call NewTaskTracepoints.Store
        ; insn 25: Call NewTaskTracepoints.Store
        ; insn 29: Call NewTaskTracepoints.Store
        ; insn 35: Call NewTaskTracepoints.Store

NewTaskTracepoints.Typed:  ; 26 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r8 = *(u64 *)(r6 + 0x8)
    3: call NewTaskTracepoints.IsTheTest
    4: r1 = r0
    5: if w1 != 0x0 goto +0x2
    6: w0 = 0x0
    7: exit
    8: r1 = r7
    9: r1 += 0xaf4
   10: w1 = *(u32 *)(r1 + 0x0)
   11: w1 = w1
   12: r1 <<= 0x20
   13: r1 s>>= 0x20
   14: r2 = r1
   15: r1 = 0x3
   16: call NewTaskTracepoints.Store
   17: r2 = r8
   18: r1 = 0x4
   19: call NewTaskTracepoints.Store
   20: r1 = *(u64 *)(r6 + 0x8)
   21: r2 = r1
   22: r1 = 0x5
   23: call NewTaskTracepoints.Store
   24: w0 = 0x0
   25: exit
        ; insn 3: Call NewTaskTracepoints.IsTheTest
        ; insn 9: CoreFieldOffset task_struct.tgid
        ; insn 16: Call NewTaskTracepoints.Store
        ; insn 19: Call NewTaskTracepoints.Store
        ; insn 23: Call NewTaskTracepoints.Store

NewTaskTracepoints.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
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

NewTaskTracepoints.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
