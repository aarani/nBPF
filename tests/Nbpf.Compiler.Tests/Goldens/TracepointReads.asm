object Nbpf.Compiler.Fixtures.TracepointReads

TracepointReads.OnExec:  ; 59 slots, stack 88 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x2d
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ScriptHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x28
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
   27: r3 = r6
   28: r3 += r1
   29: r1 = r10
   30: r1 += -0x50
   31: r2 = 0x40
   32: call 0x73
   33: *(u32 *)(r10 - 0x58) = 0x0
   34: r1 = map[path] ll
   36: r2 = r10
   37: r2 += -0x58
   38: r3 = r10
   39: r3 += -0x50
   40: r4 = 0x0
   41: call 0x2
   42: w2 = *(u32 *)(r6 + 0x8)
   43: w2 >>= 0x10
   44: r2 <<= 0x20
   45: r2 s>>= 0x20
   46: r1 = 0x0
   47: call TracepointReads.Store
   48: w6 = *(u32 *)(r6 + 0xc)
   49: call 0xe
   50: w2 = 0x1
   51: if w6 == w0 goto +0x1
   52: w2 = 0x0
   53: r2 <<= 0x20
   54: r2 s>>= 0x20
   55: r1 = 0x1
   56: call TracepointReads.Store
   57: w0 = 0x0
   58: exit
        ; insn 8: GlobalData ScriptLow
        ; insn 13: GlobalData ScriptHigh
        ; insn 25: CoreFieldOffset trace_event_raw_sched_process_exec.__data_loc_filename
        ; insn 34: MapFd path
        ; insn 42: CoreFieldOffset trace_event_raw_sched_process_exec.__data_loc_filename
        ; insn 47: Call TracepointReads.Store
        ; insn 48: CoreFieldOffset trace_event_raw_sched_process_exec.pid
        ; insn 56: Call TracepointReads.Store

TracepointReads.OnOpen:  ; 21 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: call TracepointReads.IsTheThread
    2: if w0 == 0x0 goto +0x2
    3: r1 = *(u64 *)(r6 + 0x10)
    4: if w1 == -0x64 goto +0x2
    5: w0 = 0x0
    6: exit
    7: *(u32 *)(r10 - 0x8) = 0x2
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: if r0 == 0x0 goto +0x3
   14: r1 = *(u64 *)(r0 + 0x0)
   15: r1 += 0x1
   16: *(u64 *)(r0 + 0x0) = r1
   17: r2 = *(u64 *)(r6 + 0x20)
   18: r1 = 0x3
   19: call TracepointReads.Store
   20: goto -0x10
        ; insn 1: Call TracepointReads.IsTheThread
        ; insn 8: MapFd seen
        ; insn 19: Call TracepointReads.Store

TracepointReads.OnSwitch:  ; 46 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: call TracepointReads.IsTheThread
    3: if w0 == 0x0 goto +0x28
    4: *(u64 *)(r10 - 0x10) = 0x0
    5: *(u64 *)(r10 - 0x8) = 0x0
    6: r3 = r6
    7: r3 += 0x8
    8: r1 = r10
    9: r1 += -0x10
   10: r2 = 0x10
   11: call 0x71
   12: r1 = *(u64 *)(r10 - 0x10)
   13: r2 = global[ExpectedLow] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x1b
   17: r1 = *(u64 *)(r10 - 0x8)
   18: r2 = 0xffffffff ll
   20: r1 &= r2
   21: r2 = global[ExpectedHigh] ll
   23: r2 = *(u64 *)(r2 + 0x0)
   24: if r1 != r2 goto +0x13
   25: r3 = r6
   26: r3 += 0x8
   27: r3 += 0x0
   28: r1 = r10
   29: r1 += -0x18
   30: r2 = 0x1
   31: call 0x71
   32: w1 = *(u8 *)(r10 - 0x18)
   33: r2 = global[ExpectedLow] ll
   35: r2 = *(u64 *)(r2 + 0x0)
   36: w2 &= 0xff
   37: if w1 != w2 goto +0x6
   38: w6 = *(u32 *)(r6 + 0x18)
   39: call 0xe
   40: if w6 != w0 goto +0x3
   41: r1 = 0x4
   42: r2 = 0x1
   43: call TracepointReads.Store
   44: w0 = 0x0
   45: exit
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 7: CoreFieldOffset trace_event_raw_sched_switch.prev_comm
        ; insn 13: GlobalData ExpectedLow
        ; insn 21: GlobalData ExpectedHigh
        ; insn 26: CoreFieldOffset trace_event_raw_sched_switch.prev_comm
        ; insn 33: GlobalData ExpectedLow
        ; insn 38: CoreFieldOffset trace_event_raw_sched_switch.prev_pid
        ; insn 43: Call TracepointReads.Store

TracepointReads.OnState:  ; 40 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: call TracepointReads.IsTheThread
    3: if w0 == 0x0 goto +0x2
    4: w1 = *(u32 *)(r6 + 0x14)
    5: if w1 == 0x2 goto +0x2
    6: w0 = 0x0
    7: exit
    8: *(u32 *)(r10 - 0x8) = 0x0
    9: r3 = r6
   10: r3 += 0x24
   11: r1 = r10
   12: r1 += -0x8
   13: r2 = 0x4
   14: call 0x71
   15: w2 = *(u16 *)(r6 + 0x1a)
   16: r1 = 0x5
   17: call TracepointReads.Store
   18: w2 = *(u32 *)(r10 - 0x8)
   19: r1 = 0x6
   20: call TracepointReads.Store
   21: r3 = r6
   22: r3 += 0x24
   23: r3 += 0x0
   24: r1 = r10
   25: r1 += -0x10
   26: r2 = 0x1
   27: call 0x71
   28: w2 = *(u8 *)(r10 - 0x10)
   29: r1 = 0x7
   30: call TracepointReads.Store
   31: r1 = *(u64 *)(r6 + 0x8)
   32: w2 = 0x1
   33: if r1 > 0x0 goto +0x1
   34: w2 = 0x0
   35: r2 <<= 0x20
   36: r2 s>>= 0x20
   37: r1 = 0x8
   38: call TracepointReads.Store
   39: goto -0x22
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 4: CoreFieldOffset trace_event_raw_inet_sock_set_state.newstate
        ; insn 10: CoreFieldOffset trace_event_raw_inet_sock_set_state.daddr
        ; insn 15: CoreFieldOffset trace_event_raw_inet_sock_set_state.dport
        ; insn 17: Call TracepointReads.Store
        ; insn 20: Call TracepointReads.Store
        ; insn 22: CoreFieldOffset trace_event_raw_inet_sock_set_state.daddr
        ; insn 30: Call TracepointReads.Store
        ; insn 31: CoreFieldOffset trace_event_raw_inet_sock_set_state.skaddr
        ; insn 38: Call TracepointReads.Store

TracepointReads.OnLock:  ; 22 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: call TracepointReads.IsTheThread
    3: if w0 == 0x0 goto +0x10
    4: r1 = 0x1
    5: if w1 != 0x0 goto +0x2
    6: r3 = *(u64 *)(r6 + 0x8)
    7: goto +0x1
    8: r3 = *(u64 *)(r6 + 0x8)
    9: if r3 == 0x0 goto +0xa
   10: r3 += 0x188
   11: r1 = r10
   12: r1 += -0x8
   13: r2 = 0x4
   14: call 0x71
   15: w1 = *(u32 *)(r10 - 0x8)
   16: if w1 s<= 0x0 goto +0x3
   17: r1 = 0x9
   18: r2 = 0x1
   19: call TracepointReads.Store
   20: w0 = 0x0
   21: exit
        ; insn 2: Call TracepointReads.IsTheThread
        ; insn 4: CoreFieldExists trace_event_raw_mmap_lock_start_locking.mm
        ; insn 6: CoreFieldOffset trace_event_raw_mmap_lock.mm
        ; insn 8: CoreFieldOffset trace_event_raw_mmap_lock_start_locking.mm
        ; insn 10: CoreFieldOffset mm_struct.map_count
        ; insn 19: Call TracepointReads.Store

TracepointReads.OnNewTask:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: call TracepointReads.IsTheThread
    2: if w0 == 0x0 goto +0x7
    3: w2 = *(u16 *)(r6 + 0x28)
    4: w2 <<= 0x10
    5: w2 s>>= 0x10
    6: r2 <<= 0x20
    7: r2 s>>= 0x20
    8: r1 = 0xa
    9: call TracepointReads.Store
   10: w0 = 0x0
   11: exit
        ; insn 1: Call TracepointReads.IsTheThread
        ; insn 3: CoreFieldOffset trace_event_raw_task_newtask.oom_score_adj
        ; insn 9: Call TracepointReads.Store

TracepointReads.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

TracepointReads.IsTheThread:  ; 21 slots, stack 16 bytes (0 spilled)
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
