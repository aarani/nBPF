object Nbpf.Compiler.Fixtures.LinkedNodes

LinkedNodes.Visit:  ; 21 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[nodes] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x8) += r2
   10: r1 = map[parents] ll
   12: r2 = r10
   13: r2 += -0x8
   14: call 0x1
   15: r1 = r0
   16: if r1 == 0x0 goto +0x2
   17: w0 = 0x1
   18: exit
   19: w0 = 0x2
   20: exit
        ; insn 1: MapFd nodes
        ; insn 10: MapFd parents
