object Nbpf.Compiler.Fixtures.TailCalls

TailCalls.Entry:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x0
    2: call TailCalls.Count
    3: r1 = r6
    4: r2 = map[next] ll
    6: r3 = 0x1
    7: call 0xc
    8: r1 = 0x3
    9: call TailCalls.Count
   10: w0 = 0x2
   11: exit
        ; insn 2: Call TailCalls.Count
        ; insn 4: MapFd next
        ; insn 9: Call TailCalls.Count

TailCalls.Second:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x1
    2: call TailCalls.Count
    3: r1 = r6
    4: r2 = map[next] ll
    6: r3 = 0x2
    7: call 0xc
    8: r1 = 0x3
    9: call TailCalls.Count
   10: w0 = 0x2
   11: exit
        ; insn 2: Call TailCalls.Count
        ; insn 4: MapFd next
        ; insn 9: Call TailCalls.Count

TailCalls.Third:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x2
    1: call TailCalls.Count
    2: w0 = 0x1
    3: exit
        ; insn 1: Call TailCalls.Count

TailCalls.Count:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[ran] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: r0 = 0x0
   10: exit
        ; insn 1: MapFd ran
