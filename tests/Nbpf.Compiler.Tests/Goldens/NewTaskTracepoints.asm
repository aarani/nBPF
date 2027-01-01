object Nbpf.Compiler.Fixtures.NewTaskTracepoints

NewTaskTracepoints.Raw:  ; 31 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r7 = *(u64 *)(r6 + 0x0)
    3: r8 = *(u64 *)(r6 + 0x8)
    4: call NewTaskTracepoints.IsTheTest
    5: if w0 != 0x0 goto +0x2
    6: w0 = 0x0
    7: exit
    8: r7 += 0xaf4
    9: r3 = r7
   10: r1 = r10
   11: r1 += -0x8
   12: r2 = 0x4
   13: call 0x71
   14: w2 = *(u32 *)(r10 - 0x8)
   15: r2 <<= 0x20
   16: r2 s>>= 0x20
   17: r1 = 0x0
   18: call NewTaskTracepoints.Store
   19: r2 = r8
   20: r1 = 0x1
   21: call NewTaskTracepoints.Store
   22: r2 = *(u64 *)(r6 + 0x8)
   23: r1 = 0x2
   24: call NewTaskTracepoints.Store
   25: call 0xe
   26: r0 >>= 0x20
   27: r2 = r0
   28: r1 = 0x6
   29: call NewTaskTracepoints.Store
   30: goto -0x19
        ; insn 4: Call NewTaskTracepoints.IsTheTest
        ; insn 8: CoreFieldOffset task_struct.tgid
        ; insn 18: Call NewTaskTracepoints.Store
        ; insn 21: Call NewTaskTracepoints.Store
        ; insn 24: Call NewTaskTracepoints.Store
        ; insn 29: Call NewTaskTracepoints.Store

NewTaskTracepoints.Typed:  ; 20 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r8 = *(u64 *)(r6 + 0x8)
    3: call NewTaskTracepoints.IsTheTest
    4: if w0 != 0x0 goto +0x2
    5: w0 = 0x0
    6: exit
    7: r7 += 0xaf4
    8: w2 = *(u32 *)(r7 + 0x0)
    9: r2 <<= 0x20
   10: r2 s>>= 0x20
   11: r1 = 0x3
   12: call NewTaskTracepoints.Store
   13: r2 = r8
   14: r1 = 0x4
   15: call NewTaskTracepoints.Store
   16: r2 = *(u64 *)(r6 + 0x8)
   17: r1 = 0x5
   18: call NewTaskTracepoints.Store
   19: goto -0xf
        ; insn 3: Call NewTaskTracepoints.IsTheTest
        ; insn 7: CoreFieldOffset task_struct.tgid
        ; insn 12: Call NewTaskTracepoints.Store
        ; insn 15: Call NewTaskTracepoints.Store
        ; insn 18: Call NewTaskTracepoints.Store

NewTaskTracepoints.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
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

NewTaskTracepoints.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
