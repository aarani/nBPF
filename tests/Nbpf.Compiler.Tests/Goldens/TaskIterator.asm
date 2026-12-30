object Nbpf.Compiler.Fixtures.TaskIterator

TaskIterator.Tasks:  ; 73 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r7 = *(u64 *)(r6 + 0x8)
    4: if r7 == 0x0 goto +0x34
    5: r1 = r7
    6: r1 += 0xaf4
    7: w8 = *(u32 *)(r1 + 0x0)
    8: call 0xe
    9: r1 = r0
   10: r1 >>= 0x20
   11: w1 = w1
   12: if w8 != w1 goto +0x19
   13: r1 = *(u64 *)(r6 + 0x0)
   14: r1 += 0x0
   15: r1 = *(u64 *)(r1 + 0x0)
   16: r2 = global[__str1] ll
   18: r3 = r7
   19: r3 += 0xaf0
   20: w3 = *(u32 *)(r3 + 0x0)
   21: w3 = w3
   22: r3 <<= 0x20
   23: r3 s>>= 0x20
   24: r4 = r7
   25: r4 += 0xaf4
   26: w4 = *(u32 *)(r4 + 0x0)
   27: w4 = w4
   28: r4 <<= 0x20
   29: r4 s>>= 0x20
   30: *(u64 *)(r10 - 0x18) = r3
   31: *(u64 *)(r10 - 0x10) = r4
   32: r3 = 0xc
   33: r4 = r10
   34: r4 += -0x18
   35: r5 = 0x10
   36: call 0x7e
   37: goto +0x11
   38: r1 = *(u64 *)(r6 + 0x0)
   39: r1 += 0x0
   40: r1 = *(u64 *)(r1 + 0x0)
   41: r2 = global[__str2] ll
   43: r3 = r7
   44: r3 += 0xaf0
   45: w3 = *(u32 *)(r3 + 0x0)
   46: w3 = w3
   47: r3 <<= 0x20
   48: r3 s>>= 0x20
   49: *(u64 *)(r10 - 0x20) = r3
   50: r3 = 0xa
   51: r4 = r10
   52: r4 += -0x20
   53: r5 = 0x8
   54: call 0x7e
   55: w0 = 0x0
   56: exit
   57: r1 = *(u64 *)(r6 + 0x0)
   58: r1 += 0x0
   59: r1 = *(u64 *)(r1 + 0x0)
   60: r2 = global[__str0] ll
   62: r3 = *(u64 *)(r6 + 0x0)
   63: r3 += 0x8
   64: r3 = *(u64 *)(r3 + 0x0)
   65: *(u64 *)(r10 - 0x8) = r3
   66: r3 = 0x9
   67: r4 = r10
   68: r4 += -0x8
   69: r5 = 0x8
   70: call 0x7e
   71: w0 = 0x0
   72: exit
        ; insn 6: CoreFieldOffset task_struct.tgid
        ; insn 14: CoreFieldOffset bpf_iter_meta.seq
        ; insn 16: GlobalData __str1
        ; insn 19: CoreFieldOffset task_struct.pid
        ; insn 25: CoreFieldOffset task_struct.tgid
        ; insn 39: CoreFieldOffset bpf_iter_meta.seq
        ; insn 41: GlobalData __str2
        ; insn 44: CoreFieldOffset task_struct.pid
        ; insn 58: CoreFieldOffset bpf_iter_meta.seq
        ; insn 60: GlobalData __str0
        ; insn 63: CoreFieldOffset bpf_iter_meta.session_id
