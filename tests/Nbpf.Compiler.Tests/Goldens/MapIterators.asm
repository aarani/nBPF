object Nbpf.Compiler.Fixtures.MapIterators

MapIterators.Entries:  ; 32 slots, stack 16 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x8)
    1: r3 = *(u64 *)(r1 + 0x10)
    2: r6 = *(u64 *)(r1 + 0x18)
    3: if r2 == 0x0 goto +0x1a
    4: if r3 == 0x0 goto +0x19
    5: if r6 == 0x0 goto +0x18
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r3 + 0x0)
    9: *(u32 *)(r10 - 0x10) = w2
   10: r2 = *(u64 *)(r1 + 0x0)
   11: r2 += 0x10
   12: r2 = *(u64 *)(r2 + 0x0)
   13: w2 = w2
   14: *(u32 *)(r10 - 0xc) = w2
   15: r2 = *(u64 *)(r6 + 0x0)
   16: *(u64 *)(r10 - 0x8) = r2
   17: r1 = *(u64 *)(r1 + 0x0)
   18: r1 += 0x0
   19: r1 = *(u64 *)(r1 + 0x0)
   20: r2 = r10
   21: r2 += -0x10
   22: r3 = 0x10
   23: call 0x7f
   24: r1 = *(u64 *)(r10 - 0x8)
   25: r2 = 0x2
   26: r1 *= r2
   27: *(u64 *)(r6 + 0x0) = r1
   28: w0 = 0x0
   29: exit
   30: w0 = 0x0
   31: exit
        ; insn 11: CoreFieldOffset bpf_iter_meta.seq_num
        ; insn 18: CoreFieldOffset bpf_iter_meta.seq

MapIterators.Maps:  ; 41 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r7 = *(u64 *)(r6 + 0x8)
    4: if r7 == 0x0 goto +0x22
    5: r1 = *(u64 *)(r6 + 0x0)
    6: r1 += 0x0
    7: r1 = *(u64 *)(r1 + 0x0)
    8: r2 = global[__str0] ll
   10: r3 = r7
   11: r3 += 0x5c
   12: w3 = *(u32 *)(r3 + 0x0)
   13: w3 = w3
   14: *(u64 *)(r10 - 0x8) = r3
   15: r3 = 0x8
   16: r4 = r10
   17: r4 += -0x8
   18: r5 = 0x8
   19: call 0x7e
   20: r1 = *(u64 *)(r6 + 0x0)
   21: r1 += 0x10
   22: r1 = *(u64 *)(r1 + 0x0)
   23: if r1 != 0x0 goto +0xd
   24: r1 = *(u64 *)(r6 + 0x0)
   25: r1 += 0x0
   26: r1 = *(u64 *)(r1 + 0x0)
   27: r2 = 0x0
   28: r3 = 0x0
   29: *(u64 *)(r10 - 0x18) = r7
   30: *(u32 *)(r10 - 0x10) = w3
   31: *(u32 *)(r10 - 0xc) = 0x0
   32: r4 = r2
   33: r2 = r10
   34: r2 += -0x18
   35: r3 = 0x10
   36: call 0x96
   37: w0 = 0x0
   38: exit
   39: w0 = 0x0
   40: exit
        ; insn 6: CoreFieldOffset bpf_iter_meta.seq
        ; insn 8: GlobalData __str0
        ; insn 11: CoreFieldOffset bpf_map.id
        ; insn 21: CoreFieldOffset bpf_iter_meta.seq_num
        ; insn 25: CoreFieldOffset bpf_iter_meta.seq
        ; insn 28: CoreTypeId bpf_map
