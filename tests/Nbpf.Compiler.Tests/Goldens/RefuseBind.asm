object Nbpf.Compiler.Fixtures.RefuseBind

RefuseBind.Bind:  ; 14 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[refused] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r1 = -0xd
   11: call 0xbb
   12: w0 = 0x0
   13: exit
        ; insn 1: MapFd refused
