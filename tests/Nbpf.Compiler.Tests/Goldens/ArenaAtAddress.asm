object Nbpf.Compiler.Fixtures.ArenaAtAddress

ArenaAtAddress.Bump:  ; 13 slots, stack 0 bytes (0 spilled)
    0: r1 = global[address] ll
    2: r1 = *(u64 *)(r1 + 0x0)
    3: if r1 == 0x0 goto +0x7
    4: r2 = map[placed] ll
    6: r1 = addr_space_cast(r1, 0, 1)
    7: r2 = *(u64 *)(r1 + 0x0)
    8: r3 = 0x1
    9: r2 += r3
   10: *(u64 *)(r1 + 0x0) = r2
   11: w0 = 0x0
   12: exit
        ; insn 0: GlobalData address
        ; insn 4: MapFd placed
