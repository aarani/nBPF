object Nbpf.Compiler.Fixtures.RefuseBind

RefuseBind.Bind:  ; 13 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[refused] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r1 = -0xd
   10: call 0xbb
   11: w0 = 0x0
   12: exit
        ; insn 1: MapFd refused
