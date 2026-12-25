object Nbpf.Compiler.Fixtures.KfuncPacket

KfuncPacket.Slice:  ; 34 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = 0x0
    3: r3 = r10
    4: r3 += -0x10
    5: call kfunc bpf_dynptr_from_skb
    6: r1 = r0
    7: if w1 != 0x0 goto +0x18
    8: r1 = 0x0
    9: *(u64 *)(r10 - 0x18) = r1
   10: r1 = 0x0
   11: r2 = r1
   12: r1 = r10
   13: r1 += -0x10
   14: r3 = r10
   15: r3 += -0x18
   16: r4 = 0x8
   17: call kfunc bpf_dynptr_slice
   18: r6 = r0
   19: *(u32 *)(r10 - 0x20) = 0x0
   20: r1 = map[seen] ll
   22: r2 = r10
   23: r2 += -0x20
   24: call 0x1
   25: r1 = r0
   26: if r6 == 0x0 goto +0x3
   27: if r1 == 0x0 goto +0x2
   28: r2 = *(u64 *)(r6 + 0x0)
   29: *(u64 *)(r1 + 0x0) = r2
   30: w0 = 0x0
   31: exit
   32: w0 = 0x0
   33: exit
        ; insn 5: Kfunc bpf_dynptr_from_skb
        ; insn 17: Kfunc bpf_dynptr_slice
        ; insn 20: MapFd seen
