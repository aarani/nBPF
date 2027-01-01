object Nbpf.Compiler.Fixtures.KernelPointerFields

KernelPointerFields.Look:  ; 32 slots, stack 8 bytes (0 spilled)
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
   13: r7 = r0
   14: if r6 == 0x0 goto +0xf
   15: if r7 == 0x0 goto +0xe
   16: r1 = *(u64 *)(r6 + 0x0)
   17: w2 = 0x1
   18: if r1 == 0x0 goto +0x1
   19: w2 = 0x0
   20: w8 = 0x1
   21: if w2 > 0x0 goto +0x1
   22: w8 = 0x0
   23: r8 <<= 0x20
   24: r8 s>>= 0x20
   25: r1 = r6
   26: call KernelPointerFields.IsEmpty
   27: if w0 == 0x0 goto +0x1
   28: r8 |= 0x2
   29: *(u64 *)(r7 + 0x0) = r8
   30: w0 = 0x0
   31: exit
        ; insn 1: MapFd holders
        ; insn 8: MapFd seen
        ; insn 26: Call KernelPointerFields.IsEmpty

KernelPointerFields.IsEmpty:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: w0 = 0x1
    2: if r1 == 0x0 goto +0x1
    3: w0 = 0x0
    4: exit
