object Nbpf.Compiler.Fixtures.BadMapFlags

BadMapFlags.Pass:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[array] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: w0 = 0x2
    9: exit
   10: w0 = 0x0
   11: exit
        ; insn 1: MapFd array
