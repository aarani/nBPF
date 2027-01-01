object Nbpf.Compiler.Fixtures.ReuseportHelpers

ReuseportHelpers.Pick:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r2 = map[workers] ll
    3: r3 = r10
    4: r3 += -0x8
    5: r4 = 0x0
    6: call 0x52
    7: if r0 != 0x0 goto +0x2
    8: w0 = 0x1
    9: exit
   10: w0 = 0x0
   11: exit
        ; insn 1: MapFd workers
