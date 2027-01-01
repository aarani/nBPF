object Nbpf.Compiler.Fixtures.KfuncCasts

KfuncCasts.Cast:  ; 73 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u64 *)(r10 - 0x18) = 0x0
    4: r1 = r6
    5: call kfunc bpf_cast_to_kern_ctx
    6: r0 += 0x70
    7: r3 = r0
    8: r1 = r10
    9: r1 += -0x8
   10: r2 = 0x4
   11: call 0x71
   12: w1 = *(u32 *)(r10 - 0x8)
   13: w3 = *(u32 *)(r6 + 0x0)
   14: w2 = 0x1
   15: if w1 == w3 goto +0x1
   16: w2 = 0x0
   17: r2 <<= 0x20
   18: r2 s>>= 0x20
   19: r1 = 0x0
   20: call KfuncCasts.Store
   21: call 0x23
   22: r2 = 0x0
   23: r1 = r0
   24: call kfunc bpf_rdonly_cast
   25: r6 = r0
   26: r3 = r6
   27: r3 += 0xd10
   28: r3 += 0x0
   29: r1 = r10
   30: r1 += -0x10
   31: r2 = 0x1
   32: call 0x71
   33: w1 = *(u8 *)(r10 - 0x10)
   34: if w1 != 0x6e goto +0xb
   35: r6 += 0xd10
   36: r6 += 0x5
   37: r3 = r6
   38: r1 = r10
   39: r1 += -0x18
   40: r2 = 0x1
   41: call 0x71
   42: w1 = *(u8 *)(r10 - 0x18)
   43: if w1 != 0x63 goto +0x2
   44: r2 = 0x1
   45: goto +0x1
   46: r2 = 0x0
   47: r1 = 0x1
   48: call KfuncCasts.Store
   49: *(u32 *)(r10 - 0x20) = 0x0
   50: r1 = map[works] ll
   52: r2 = r10
   53: r2 += -0x20
   54: call 0x1
   55: r6 = r0
   56: if r6 == 0x0 goto +0xe
   57: r1 = r6
   58: r2 = map[works] ll
   60: r3 = 0x0
   61: call kfunc bpf_wq_init
   62: if w0 != 0x0 goto +0x8
   63: r2 = func KfuncCasts.Ran#1 ll
   65: r1 = r6
   66: r3 = 0x0
   67: call kfunc bpf_wq_set_callback
   68: r1 = r6
   69: r2 = 0x0
   70: call kfunc bpf_wq_start
   71: w0 = 0x0
   72: exit
        ; insn 5: Kfunc bpf_cast_to_kern_ctx
        ; insn 6: CoreFieldOffset sk_buff.len
        ; insn 20: Call KfuncCasts.Store
        ; insn 22: CoreTypeId task_struct
        ; insn 24: Kfunc bpf_rdonly_cast
        ; insn 27: CoreFieldOffset task_struct.comm
        ; insn 35: CoreFieldOffset task_struct.comm
        ; insn 48: Call KfuncCasts.Store
        ; insn 50: MapFd works
        ; insn 58: MapFd works
        ; insn 61: Kfunc bpf_wq_init
        ; insn 63: Function KfuncCasts.Ran#1
        ; insn 67: Kfunc bpf_wq_set_callback
        ; insn 70: Kfunc bpf_wq_start

KfuncCasts.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

KfuncCasts.Ran#1:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r3 + 0x10)
    1: r1 += 0x1
    2: *(u64 *)(r3 + 0x10) = r1
    3: r0 = 0x0
    4: exit
