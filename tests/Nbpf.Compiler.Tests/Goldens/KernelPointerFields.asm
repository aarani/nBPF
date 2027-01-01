object Nbpf.Compiler.Fixtures.KernelPointerFields

KernelPointerFields.Look:  ; 33 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[holders] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: *(u32 *)(r10 - 0x8) = 0x0
    8: r1 = map[seen] ll
   10: r2 = r10
   11: r2 += -0x8
   12: call 0x1
   13: if r6 == 0x0 goto +0x11
   14: if r0 == 0x0 goto +0x10
   15: r1 = *(u64 *)(r6 + 0x0)
   16: w2 = 0x1
   17: if r1 == 0x0 goto +0x1
   18: w2 = 0x0
   19: w1 = 0x1
   20: if w2 > 0x0 goto +0x1
   21: w1 = 0x0
   22: r1 <<= 0x20
   23: r1 s>>= 0x20
   24: r2 = *(u64 *)(r6 + 0x0)
   25: w3 = 0x1
   26: if r2 == 0x0 goto +0x1
   27: w3 = 0x0
   28: if w3 == 0x0 goto +0x1
   29: r1 |= 0x2
   30: *(u64 *)(r0 + 0x0) = r1
   31: w0 = 0x0
   32: exit
        ; insn 1: MapFd holders
        ; insn 8: MapFd seen
