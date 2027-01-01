object Nbpf.Compiler.Fixtures.SocketVerdicts

SocketVerdicts.Verdict:  ; 20 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x2a
    2: r1 = r6
    3: r2 = map[socks] ll
    5: r3 = 0x0
    6: r4 = 0x1
    7: call 0x34
    8: if w0 != 0x1 goto +0x9
    9: r1 = r6
   10: r2 = map[named] ll
   12: r3 = r10
   13: r3 += -0x8
   14: r4 = 0x0
   15: call 0x48
   16: w0 = w0
   17: exit
   18: w0 = 0x1
   19: exit
        ; insn 3: MapFd socks
        ; insn 10: MapFd named
