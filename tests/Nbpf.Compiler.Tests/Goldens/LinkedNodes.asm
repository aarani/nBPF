object Nbpf.Compiler.Fixtures.LinkedNodes

LinkedNodes.Visit:  ; 19 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[nodes] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x8) += r1
    9: r1 = map[parents] ll
   11: r2 = r10
   12: r2 += -0x8
   13: call 0x1
   14: if r0 == 0x0 goto +0x2
   15: w0 = 0x1
   16: exit
   17: w0 = 0x2
   18: exit
        ; insn 1: MapFd nodes
        ; insn 9: MapFd parents
