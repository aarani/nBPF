object Nbpf.Compiler.Fixtures.TaskIterator

TaskIterator.Tasks:  ; 65 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r7 = *(u64 *)(r6 + 0x8)
    4: if r7 == 0x0 goto +0x2d
    5: r1 = r7
    6: r1 += 0xaf4
    7: w8 = *(u32 *)(r1 + 0x0)
    8: call 0xe
    9: r0 >>= 0x20
   10: if w8 != w0 goto +0x16
   11: r1 = *(u64 *)(r6 + 0x0)
   12: r1 += 0x0
   13: r1 = *(u64 *)(r1 + 0x0)
   14: r2 = global[__str1] ll
   16: r3 = r7
   17: r3 += 0xaf0
   18: w3 = *(u32 *)(r3 + 0x0)
   19: r3 <<= 0x20
   20: r3 s>>= 0x20
   21: r7 += 0xaf4
   22: w4 = *(u32 *)(r7 + 0x0)
   23: r4 <<= 0x20
   24: r4 s>>= 0x20
   25: *(u64 *)(r10 - 0x18) = r3
   26: *(u64 *)(r10 - 0x10) = r4
   27: r3 = 0xc
   28: r4 = r10
   29: r4 += -0x18
   30: r5 = 0x10
   31: call 0x7e
   32: goto +0xf
   33: r1 = *(u64 *)(r6 + 0x0)
   34: r1 += 0x0
   35: r1 = *(u64 *)(r1 + 0x0)
   36: r2 = global[__str2] ll
   38: r7 += 0xaf0
   39: w3 = *(u32 *)(r7 + 0x0)
   40: r3 <<= 0x20
   41: r3 s>>= 0x20
   42: *(u64 *)(r10 - 0x20) = r3
   43: r3 = 0xa
   44: r4 = r10
   45: r4 += -0x20
   46: r5 = 0x8
   47: call 0x7e
   48: w0 = 0x0
   49: exit
   50: r1 = *(u64 *)(r6 + 0x0)
   51: r1 += 0x0
   52: r1 = *(u64 *)(r1 + 0x0)
   53: r2 = global[__str0] ll
   55: r3 = *(u64 *)(r6 + 0x0)
   56: r3 += 0x8
   57: r3 = *(u64 *)(r3 + 0x0)
   58: *(u64 *)(r10 - 0x8) = r3
   59: r3 = 0x9
   60: r4 = r10
   61: r4 += -0x8
   62: r5 = 0x8
   63: call 0x7e
   64: goto -0x11
        ; insn 6: CoreFieldOffset task_struct.tgid
        ; insn 12: CoreFieldOffset bpf_iter_meta.seq
        ; insn 14: GlobalData __str1
        ; insn 17: CoreFieldOffset task_struct.pid
        ; insn 21: CoreFieldOffset task_struct.tgid
        ; insn 34: CoreFieldOffset bpf_iter_meta.seq
        ; insn 36: GlobalData __str2
        ; insn 38: CoreFieldOffset task_struct.pid
        ; insn 51: CoreFieldOffset bpf_iter_meta.seq
        ; insn 53: GlobalData __str0
        ; insn 56: CoreFieldOffset bpf_iter_meta.session_id
