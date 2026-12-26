object Nbpf.Compiler.Fixtures.SocketVerdicts

SocketVerdicts.Verdict:  ; 25 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x2a
    2: *(u64 *)(r10 - 0x8) = r1
    3: r1 = 0x1
    4: r4 = r1
    5: r1 = r6
    6: r2 = map[socks] ll
    8: r3 = 0x0
    9: call 0x34
   10: r1 = r0
   11: if w1 != 0x1 goto +0xb
   12: r1 = 0x0
   13: r4 = r1
   14: r1 = r6
   15: r2 = map[named] ll
   17: r3 = r10
   18: r3 += -0x8
   19: call 0x48
   20: r1 = r0
   21: w0 = w1
   22: exit
   23: w0 = 0x1
   24: exit
        ; insn 6: MapFd socks
        ; insn 15: MapFd named
