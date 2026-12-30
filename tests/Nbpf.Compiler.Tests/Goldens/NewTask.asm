object Nbpf.Compiler.Fixtures.NewTask

NewTask.Woken:  ; 56 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: call NewTask.IsTheTest
    2: r1 = r0
    3: if w1 != 0x0 goto +0x2
    4: w0 = 0x0
    5: exit
    6: w1 = 0x0
    7: r7 = r1
    8: r8 = r6
    9: if w7 >= 0x10 goto +0xc
   10: r1 = r8
   11: call NewTask.Pid
   12: r1 = r0
   13: if w1 s<= 0x1 goto +0x8
   14: r1 = r8
   15: r1 += 0xb00
   16: r1 = *(u64 *)(r1 + 0x0)
   17: r2 = r7
   18: w2 += 0x1
   19: r7 = r2
   20: r8 = r1
   21: goto -0xd
   22: w1 = w7
   23: r2 = r1
   24: r1 = 0x0
   25: call NewTask.Store
   26: r1 = r6
   27: call NewTask.Tgid
   28: r1 = r0
   29: w1 = w1
   30: r1 <<= 0x20
   31: r1 s>>= 0x20
   32: r2 = r1
   33: r1 = 0x1
   34: call NewTask.Store
   35: call 0x23
   36: r1 = r0
   37: call NewTask.Tgid
   38: r1 = r0
   39: w1 = w1
   40: r1 <<= 0x20
   41: r1 s>>= 0x20
   42: r2 = r1
   43: r1 = 0x2
   44: call NewTask.Store
   45: r1 = r6
   46: call NewTask.Pid
   47: r1 = r0
   48: w1 = w1
   49: r1 <<= 0x20
   50: r1 s>>= 0x20
   51: r2 = r1
   52: r1 = 0x3
   53: call NewTask.Store
   54: w0 = 0x0
   55: exit
        ; insn 1: Call NewTask.IsTheTest
        ; insn 11: Call NewTask.Pid
        ; insn 15: CoreFieldOffset task_struct.real_parent
        ; insn 25: Call NewTask.Store
        ; insn 27: Call NewTask.Tgid
        ; insn 34: Call NewTask.Store
        ; insn 37: Call NewTask.Tgid
        ; insn 44: Call NewTask.Store
        ; insn 46: Call NewTask.Pid
        ; insn 53: Call NewTask.Store

NewTask.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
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

NewTask.Pid:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 += 0xaf0
    1: w1 = *(u32 *)(r1 + 0x0)
    2: w0 = w1
    3: exit
        ; insn 0: CoreFieldOffset task_struct.pid

NewTask.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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

NewTask.Tgid:  ; 10 slots, stack 8 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: r1 += 0xaf4
    2: r3 = r1
    3: r1 = r10
    4: r1 += -0x8
    5: r2 = 0x4
    6: call 0x71
    7: w1 = *(u32 *)(r10 - 0x8)
    8: w0 = w1
    9: exit
        ; insn 1: CoreFieldOffset task_struct.tgid
