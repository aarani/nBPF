object Nbpf.Compiler.Fixtures.NewTask

NewTask.Woken:  ; 41 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: call NewTask.IsTheTest
    2: if w0 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: w7 = 0x0
    6: r8 = r6
    7: if w7 >= 0x10 goto +0x7
    8: r1 = r8
    9: call NewTask.Pid
   10: if w0 s<= 0x1 goto +0x4
   11: r8 += 0xb00
   12: r8 = *(u64 *)(r8 + 0x0)
   13: w7 += 0x1
   14: goto -0x8
   15: r2 = r7
   16: r1 = 0x0
   17: call NewTask.Store
   18: r1 = r6
   19: call NewTask.Tgid
   20: r0 <<= 0x20
   21: r0 s>>= 0x20
   22: r2 = r0
   23: r1 = 0x1
   24: call NewTask.Store
   25: call 0x23
   26: r1 = r0
   27: call NewTask.Tgid
   28: r0 <<= 0x20
   29: r0 s>>= 0x20
   30: r2 = r0
   31: r1 = 0x2
   32: call NewTask.Store
   33: r1 = r6
   34: call NewTask.Pid
   35: r0 <<= 0x20
   36: r0 s>>= 0x20
   37: r2 = r0
   38: r1 = 0x3
   39: call NewTask.Store
   40: goto -0x26
        ; insn 1: Call NewTask.IsTheTest
        ; insn 9: Call NewTask.Pid
        ; insn 11: CoreFieldOffset task_struct.real_parent
        ; insn 17: Call NewTask.Store
        ; insn 19: Call NewTask.Tgid
        ; insn 24: Call NewTask.Store
        ; insn 27: Call NewTask.Tgid
        ; insn 32: Call NewTask.Store
        ; insn 34: Call NewTask.Pid
        ; insn 39: Call NewTask.Store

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
