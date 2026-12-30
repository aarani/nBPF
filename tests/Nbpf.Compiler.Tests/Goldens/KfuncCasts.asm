object Nbpf.Compiler.Fixtures.KfuncCasts

KfuncCasts.Cast:  ; 84 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: r1 = r6
    5: call kfunc bpf_cast_to_kern_ctx
    6: r1 = r0
    7: r1 += 0x70
    8: r3 = r1
    9: r1 = r10
   10: r1 += -0x8
   11: r2 = 0x4
   12: call 0x71
   13: w1 = *(u32 *)(r10 - 0x8)
   14: w2 = *(u32 *)(r6 + 0x0)
   15: w3 = 0x1
   16: if w1 == w2 goto +0x1
   17: w3 = 0x0
   18: w1 = w3
   19: r1 <<= 0x20
   20: r1 s>>= 0x20
   21: r2 = r1
   22: r1 = 0x0
   23: call KfuncCasts.Store
   24: call 0x23
   25: r1 = r0
   26: r2 = 0x0
   27: call kfunc bpf_rdonly_cast
   28: r6 = r0
   29: r1 = r6
   30: r1 += 0xd10
   31: r1 += 0x0
   32: r3 = r1
   33: r1 = r10
   34: r1 += -0x10
   35: r2 = 0x1
   36: call 0x71
   37: w1 = *(u8 *)(r10 - 0x10)
   38: if w1 != 0x6e goto +0xc
   39: r1 = r6
   40: r1 += 0xd10
   41: r1 += 0x5
   42: r3 = r1
   43: r1 = r10
   44: r1 += -0x18
   45: r2 = 0x1
   46: call 0x71
   47: w1 = *(u8 *)(r10 - 0x18)
   48: if w1 != 0x63 goto +0x2
   49: r1 = 0x1
   50: goto +0x2
   51: r2 = 0x0
   52: r1 = r2
   53: r2 = r1
   54: r1 = 0x1
   55: call KfuncCasts.Store
   56: *(u32 *)(r10 - 0x20) = 0x0
   57: r1 = map[works] ll
   59: r2 = r10
   60: r2 += -0x20
   61: call 0x1
   62: r6 = r0
   63: if r6 == 0x0 goto +0x12
   64: r1 = r6
   65: r2 = map[works] ll
   67: r3 = 0x0
   68: call kfunc bpf_wq_init
   69: r1 = r0
   70: if w1 != 0x0 goto +0x9
   71: r1 = func KfuncCasts.Ran#1 ll
   73: r2 = r1
   74: r1 = r6
   75: r3 = 0x0
   76: call kfunc bpf_wq_set_callback
   77: r1 = r6
   78: r2 = 0x0
   79: call kfunc bpf_wq_start
   80: w0 = 0x0
   81: exit
   82: w0 = 0x0
   83: exit
        ; insn 5: Kfunc bpf_cast_to_kern_ctx
        ; insn 7: CoreFieldOffset sk_buff.len
        ; insn 23: Call KfuncCasts.Store
        ; insn 26: CoreTypeId task_struct
        ; insn 27: Kfunc bpf_rdonly_cast
        ; insn 30: CoreFieldOffset task_struct.comm
        ; insn 40: CoreFieldOffset task_struct.comm
        ; insn 55: Call KfuncCasts.Store
        ; insn 57: MapFd works
        ; insn 65: MapFd works
        ; insn 68: Kfunc bpf_wq_init
        ; insn 71: Function KfuncCasts.Ran#1
        ; insn 76: Kfunc bpf_wq_set_callback
        ; insn 79: Kfunc bpf_wq_start

KfuncCasts.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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

KfuncCasts.Ran#1:  ; 9 slots, stack 0 bytes (0 spilled)
    0: r1 = r2
    1: r2 = r3
    2: r1 = *(u64 *)(r2 + 0x10)
    3: r3 = 0x1
    4: r1 += r3
    5: *(u64 *)(r2 + 0x10) = r1
    6: r1 = 0x0
    7: r0 = r1
    8: exit
