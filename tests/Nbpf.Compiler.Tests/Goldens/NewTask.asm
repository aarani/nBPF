object Nbpf.Compiler.Fixtures.NewTask

NewTask.Woken:  ; 40 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: call NewTask.IsTheTest
    2: if w0 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: w7 = 0x0
    6: r8 = r6
    7: r1 = r8
    8: call NewTask.Pid
    9: if w0 s<= 0x1 goto +0x4
   10: r8 += 0xb00
   11: r8 = *(u64 *)(r8 + 0x0)
   12: w7 += 0x1
   13: if w7 < 0x10 goto -0x7
   14: r2 = r7
   15: r1 = 0x0
   16: call NewTask.Store
   17: r1 = r6
   18: call NewTask.Tgid
   19: r0 <<= 0x20
   20: r0 s>>= 0x20
   21: r2 = r0
   22: r1 = 0x1
   23: call NewTask.Store
   24: call 0x23
   25: r1 = r0
   26: call NewTask.Tgid
   27: r0 <<= 0x20
   28: r0 s>>= 0x20
   29: r2 = r0
   30: r1 = 0x2
   31: call NewTask.Store
   32: r1 = r6
   33: call NewTask.Pid
   34: r0 <<= 0x20
   35: r0 s>>= 0x20
   36: r2 = r0
   37: r1 = 0x3
   38: call NewTask.Store
   39: goto -0x25
        ; insn 1: Call NewTask.IsTheTest
        ; insn 8: Call NewTask.Pid
        ; insn 10: CoreFieldOffset task_struct.real_parent
        ; insn 16: Call NewTask.Store
        ; insn 18: Call NewTask.Tgid
        ; insn 23: Call NewTask.Store
        ; insn 26: Call NewTask.Tgid
        ; insn 31: Call NewTask.Store
        ; insn 33: Call NewTask.Pid
        ; insn 38: Call NewTask.Store

NewTask.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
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

NewTask.Pid:  ; 3 slots, stack 0 bytes (0 spilled)
    0: r1 += 0xaf0
    1: w0 = *(u32 *)(r1 + 0x0)
    2: exit
        ; insn 0: CoreFieldOffset task_struct.pid

NewTask.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

NewTask.Tgid:  ; 9 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 += 0xaf4
    2: r3 = r1
    3: r1 = r10
    4: r1 += -0x8
    5: r2 = 0x4
    6: call 0x71
    7: w0 = *(u32 *)(r10 - 0x8)
    8: exit
        ; insn 1: CoreFieldOffset task_struct.tgid
