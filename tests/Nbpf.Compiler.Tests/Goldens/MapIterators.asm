object Nbpf.Compiler.Fixtures.MapIterators

MapIterators.Entries:  ; 28 slots, stack 16 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x8)
    1: r3 = *(u64 *)(r1 + 0x10)
    2: r6 = *(u64 *)(r1 + 0x18)
    3: if r2 == 0x0 goto +0x16
    4: if r3 == 0x0 goto +0x15
    5: if r6 == 0x0 goto +0x14
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r3 + 0x0)
    9: *(u32 *)(r10 - 0x10) = w2
   10: r2 = *(u64 *)(r1 + 0x0)
   11: r2 += 0x10
   12: r2 = *(u64 *)(r2 + 0x0)
   13: *(u32 *)(r10 - 0xc) = w2
   14: r2 = *(u64 *)(r6 + 0x0)
   15: *(u64 *)(r10 - 0x8) = r2
   16: r1 = *(u64 *)(r1 + 0x0)
   17: r1 += 0x0
   18: r1 = *(u64 *)(r1 + 0x0)
   19: r2 = r10
   20: r2 += -0x10
   21: r3 = 0x10
   22: call 0x7f
   23: r1 = *(u64 *)(r10 - 0x8)
   24: r1 *= 0x2
   25: *(u64 *)(r6 + 0x0) = r1
   26: w0 = 0x0
   27: exit
        ; insn 11: CoreFieldOffset bpf_iter_meta.seq_num
        ; insn 17: CoreFieldOffset bpf_iter_meta.seq

MapIterators.Maps:  ; 37 slots, stack 24 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x18) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: r7 = *(u64 *)(r6 + 0x8)
    4: if r7 == 0x0 goto +0x1e
    5: r1 = *(u64 *)(r6 + 0x0)
    6: r1 += 0x0
    7: r1 = *(u64 *)(r1 + 0x0)
    8: r2 = global[__str0] ll
   10: r3 = r7
   11: r3 += 0x5c
   12: w3 = *(u32 *)(r3 + 0x0)
   13: *(u64 *)(r10 - 0x8) = r3
   14: r3 = 0x8
   15: r4 = r10
   16: r4 += -0x8
   17: r5 = 0x8
   18: call 0x7e
   19: r1 = *(u64 *)(r6 + 0x0)
   20: r1 += 0x10
   21: r1 = *(u64 *)(r1 + 0x0)
   22: if r1 != 0x0 goto +0xc
   23: r1 = *(u64 *)(r6 + 0x0)
   24: r1 += 0x0
   25: r1 = *(u64 *)(r1 + 0x0)
   26: r2 = 0x0
   27: *(u64 *)(r10 - 0x18) = r7
   28: *(u32 *)(r10 - 0x10) = w2
   29: *(u32 *)(r10 - 0xc) = 0x0
   30: r2 = r10
   31: r2 += -0x18
   32: r3 = 0x10
   33: r4 = 0x0
   34: call 0x96
   35: w0 = 0x0
   36: exit
        ; insn 6: CoreFieldOffset bpf_iter_meta.seq
        ; insn 8: GlobalData __str0
        ; insn 11: CoreFieldOffset bpf_map.id
        ; insn 20: CoreFieldOffset bpf_iter_meta.seq_num
        ; insn 24: CoreFieldOffset bpf_iter_meta.seq
        ; insn 26: CoreTypeId bpf_map
