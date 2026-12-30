object Nbpf.Compiler.Fixtures.TracepointReads

TracepointReads.OnExec:  ; 70 slots, stack 88 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ScriptLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x38
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ScriptHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x33
   17: *(u64 *)(r10 - 0x50) = 0x0
   18: *(u64 *)(r10 - 0x48) = 0x0
   19: *(u64 *)(r10 - 0x40) = 0x0
   20: *(u64 *)(r10 - 0x38) = 0x0
   21: *(u64 *)(r10 - 0x30) = 0x0
   22: *(u64 *)(r10 - 0x28) = 0x0
   23: *(u64 *)(r10 - 0x20) = 0x0
   24: *(u64 *)(r10 - 0x18) = 0x0
   25: w1 = *(u32 *)(r6 + 0x8)
   26: w1 &= 0xffff
   27: w1 = w1
   28: r2 = r6
   29: r2 += r1
   30: r3 = r2
   31: r1 = r10
   32: r1 += -0x50
   33: r2 = 0x40
   34: call 0x73
   35: r1 = 0x0
   36: *(u32 *)(r10 - 0x58) = 0x0
   37: r4 = r1
   38: r1 = map[path] ll
   40: r2 = r10
   41: r2 += -0x58
   42: r3 = r10
   43: r3 += -0x50
   44: call 0x2
   45: w1 = *(u32 *)(r6 + 0x8)
   46: w1 >>= 0x10
   47: w1 = w1
   48: r1 <<= 0x20
   49: r1 s>>= 0x20
   50: r2 = r1
   51: r1 = 0x0
   52: call TracepointReads.Store
   53: w6 = *(u32 *)(r6 + 0xc)
   54: call 0xe
   55: r1 = r0
   56: w1 = w1
   57: w2 = 0x1
   58: if w6 == w1 goto +0x1
   59: w2 = 0x0
   60: w1 = w2
   61: r1 <<= 0x20
   62: r1 s>>= 0x20
   63: r2 = r1
   64: r1 = 0x1
   65: call TracepointReads.Store
   66: w0 = 0x0
   67: exit
   68: w0 = 0x0
   69: exit
        ; insn 8: GlobalData ScriptLow
        ; insn 13: GlobalData ScriptHigh
        ; insn 25: CoreFieldOffset trace_event_raw_sched_process_exec.__data_loc_filename
        ; insn 38: MapFd path
        ; insn 45: CoreFieldOffset trace_event_raw_sched_process_exec.__data_loc_filename
        ; insn 52: Call TracepointReads.Store
        ; insn 53: CoreFieldOffset trace_event_raw_sched_process_exec.pid
        ; insn 65: Call TracepointReads.Store

TracepointReads.OnOpen:  ; 27 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: call TracepointReads.IsTheThread
    2: r1 = r0
    3: if w1 == 0x0 goto +0x3
    4: r1 = *(u64 *)(r6 + 0x10)
    5: w1 = w1
    6: if w1 == -0x64 goto +0x2
    7: w0 = 0x0
    8: exit
    9: *(u32 *)(r10 - 0x8) = 0x2
   10: r1 = map[seen] ll
   12: r2 = r10
   13: r2 += -0x8
   14: call 0x1
   15: r1 = r0
   16: if r1 == 0x0 goto +0x4
   17: r2 = *(u64 *)(r1 + 0x0)
   18: r3 = 0x1
   19: r2 += r3
   20: *(u64 *)(r1 + 0x0) = r2
   21: r1 = *(u64 *)(r6 + 0x20)
   22: r2 = r1
   23: r1 = 0x3
   24: call TracepointReads.Store
   25: w0 = 0x0
   26: exit
        ; insn 1: Call TracepointReads.IsTheThread
        ; insn 10: MapFd seen
        ; insn 24: Call TracepointReads.Store

TracepointReads.OnSwitch:  ; 55 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: call TracepointReads.IsTheThread
    3: r1 = r0
    4: if w1 != 0x0 goto +0x2
    5: w0 = 0x0
    6: exit
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: r1 = r6
   10: r1 += 0x8
   11: r3 = r1
   12: r1 = r10
   13: r1 += -0x10
   14: r2 = 0x10
   15: call 0x71
   16: r1 = *(u64 *)(r10 - 0x10)
   17: r2 = global[ExpectedLow] ll
   19: r2 = *(u64 *)(r2 + 0x0)
   20: if r1 != r2 goto +0x20
   21: r1 = *(u64 *)(r10 - 0x8)
   22: r2 = 0xffffffff ll
   24: r1 &= r2
   25: r2 = global[ExpectedHigh] ll
   27: r2 = *(u64 *)(r2 + 0x0)
   28: if r1 != r2 goto +0x18
   29: r1 = r6
   30: r1 += 0x8
   31: r1 += 0x0
   32: r3 = r1
   33: r1 = r10
   34: r1 += -0x18
   35: r2 = 0x1
   36: call 0x71
   37: w1 = *(u8 *)(r10 - 0x18)
   38: r2 = global[ExpectedLow] ll
   40: r2 = *(u64 *)(r2 + 0x0)
   41: w2 = w2
   42: w2 &= 0xff
   43: if w1 != w2 goto +0x9
   44: w6 = *(u32 *)(r6 + 0x18)
   45: call 0xe
   46: r1 = r0
   47: w1 = w1
   48: if w6 != w1 goto +0x4
   49: r1 = 0x1
   50: r2 = r1
   51: r1 = 0x4
   52: call TracepointReads.Store
   53: w0 = 0x0
   54: exit
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 10: CoreFieldOffset trace_event_raw_sched_switch.prev_comm
        ; insn 17: GlobalData ExpectedLow
        ; insn 25: GlobalData ExpectedHigh
        ; insn 30: CoreFieldOffset trace_event_raw_sched_switch.prev_comm
        ; insn 38: GlobalData ExpectedLow
        ; insn 44: CoreFieldOffset trace_event_raw_sched_switch.prev_pid
        ; insn 52: Call TracepointReads.Store

TracepointReads.OnState:  ; 53 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: call TracepointReads.IsTheThread
    3: r1 = r0
    4: if w1 == 0x0 goto +0x2
    5: w1 = *(u32 *)(r6 + 0x14)
    6: if w1 == 0x2 goto +0x2
    7: w0 = 0x0
    8: exit
    9: *(u32 *)(r10 - 0x8) = 0x0
   10: r1 = r6
   11: r1 += 0x24
   12: r3 = r1
   13: r1 = r10
   14: r1 += -0x8
   15: r2 = 0x4
   16: call 0x71
   17: w1 = *(u16 *)(r6 + 0x1a)
   18: w1 = w1
   19: r2 = r1
   20: r1 = 0x5
   21: call TracepointReads.Store
   22: w1 = *(u32 *)(r10 - 0x8)
   23: w1 = w1
   24: r2 = r1
   25: r1 = 0x6
   26: call TracepointReads.Store
   27: r1 = r6
   28: r1 += 0x24
   29: r1 += 0x0
   30: r3 = r1
   31: r1 = r10
   32: r1 += -0x10
   33: r2 = 0x1
   34: call 0x71
   35: w1 = *(u8 *)(r10 - 0x10)
   36: w1 = w1
   37: r2 = r1
   38: r1 = 0x7
   39: call TracepointReads.Store
   40: r1 = *(u64 *)(r6 + 0x8)
   41: r2 = 0x0
   42: w3 = 0x1
   43: if r1 > r2 goto +0x1
   44: w3 = 0x0
   45: w1 = w3
   46: r1 <<= 0x20
   47: r1 s>>= 0x20
   48: r2 = r1
   49: r1 = 0x8
   50: call TracepointReads.Store
   51: w0 = 0x0
   52: exit
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 5: CoreFieldOffset trace_event_raw_inet_sock_set_state.newstate
        ; insn 11: CoreFieldOffset trace_event_raw_inet_sock_set_state.daddr
        ; insn 17: CoreFieldOffset trace_event_raw_inet_sock_set_state.dport
        ; insn 21: Call TracepointReads.Store
        ; insn 26: Call TracepointReads.Store
        ; insn 28: CoreFieldOffset trace_event_raw_inet_sock_set_state.daddr
        ; insn 39: Call TracepointReads.Store
        ; insn 40: CoreFieldOffset trace_event_raw_inet_sock_set_state.skaddr
        ; insn 50: Call TracepointReads.Store

TracepointReads.OnLock:  ; 28 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: call TracepointReads.IsTheThread
    3: r1 = r0
    4: if w1 != 0x0 goto +0x2
    5: w0 = 0x0
    6: exit
    7: r1 = 0x1
    8: if w1 != 0x0 goto +0x2
    9: r1 = *(u64 *)(r6 + 0x8)
   10: goto +0x2
   11: r2 = *(u64 *)(r6 + 0x8)
   12: r1 = r2
   13: if r1 == 0x0 goto +0xc
   14: r1 += 0x188
   15: r3 = r1
   16: r1 = r10
   17: r1 += -0x8
   18: r2 = 0x4
   19: call 0x71
   20: w1 = *(u32 *)(r10 - 0x8)
   21: if w1 s<= 0x0 goto +0x4
   22: r1 = 0x1
   23: r2 = r1
   24: r1 = 0x9
   25: call TracepointReads.Store
   26: w0 = 0x0
   27: exit
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 7: CoreFieldExists trace_event_raw_mmap_lock_start_locking.mm
        ; insn 9: CoreFieldOffset trace_event_raw_mmap_lock.mm
        ; insn 11: CoreFieldOffset trace_event_raw_mmap_lock_start_locking.mm
        ; insn 14: CoreFieldOffset mm_struct.map_count
        ; insn 25: Call TracepointReads.Store

TracepointReads.OnNewTask:  ; 15 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: call TracepointReads.IsTheThread
    2: r1 = r0
    3: if w1 == 0x0 goto +0x9
    4: w1 = *(u16 *)(r6 + 0x28)
    5: w1 <<= 0x10
    6: w1 s>>= 0x10
    7: w1 = w1
    8: r1 <<= 0x20
    9: r1 s>>= 0x20
   10: r2 = r1
   11: r1 = 0xa
   12: call TracepointReads.Store
   13: w0 = 0x0
   14: exit
        ; insn 1: Call TracepointReads.IsTheThread
        ; insn 4: CoreFieldOffset trace_event_raw_task_newtask.oom_score_adj
        ; insn 12: Call TracepointReads.Store

TracepointReads.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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

TracepointReads.IsTheThread:  ; 22 slots, stack 16 bytes (0 spilled)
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
