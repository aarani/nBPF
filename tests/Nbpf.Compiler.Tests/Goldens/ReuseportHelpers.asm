object Nbpf.Compiler.Fixtures.ReuseportHelpers

ReuseportHelpers.Pick:  ; 14 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x1
    1: r2 = 0x0
    2: r4 = r2
    3: r2 = map[workers] ll
    5: r3 = r10
    6: r3 += -0x8
    7: call 0x52
    8: r1 = r0
    9: if r1 != 0x0 goto +0x2
   10: w0 = 0x1
   11: exit
   12: w0 = 0x0
   13: exit
        ; insn 3: MapFd workers
