object Nbpf.Compiler.Fixtures.KfuncPacket

KfuncPacket.Slice:  ; 28 slots, stack 32 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r2 = 0x0
    3: r3 = r10
    4: r3 += -0x10
    5: call kfunc bpf_dynptr_from_skb
    6: if w0 != 0x0 goto +0x13
    7: *(u64 *)(r10 - 0x18) = 0x0
    8: r1 = r10
    9: r1 += -0x10
   10: r2 = 0x0
   11: r3 = r10
   12: r3 += -0x18
   13: r4 = 0x8
   14: call kfunc bpf_dynptr_slice
   15: r6 = r0
   16: *(u32 *)(r10 - 0x20) = 0x0
   17: r1 = map[seen] ll
   19: r2 = r10
   20: r2 += -0x20
   21: call 0x1
   22: if r6 == 0x0 goto +0x3
   23: if r0 == 0x0 goto +0x2
   24: r1 = *(u64 *)(r6 + 0x0)
   25: *(u64 *)(r0 + 0x0) = r1
   26: w0 = 0x0
   27: exit
        ; insn 5: Kfunc bpf_dynptr_from_skb
        ; insn 14: Kfunc bpf_dynptr_slice
        ; insn 17: MapFd seen
