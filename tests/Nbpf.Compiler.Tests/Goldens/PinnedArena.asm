object Nbpf.Compiler.Fixtures.PinnedArena

PinnedArena.Bump:  ; 14 slots, stack 0 bytes (0 spilled)
    0: r1 = global[kept] ll
    2: r2 = map[pinnedMemory] ll
    4: r1 = addr_space_cast(r1, 0, 1)
    5: r1 = *(u64 *)(r1 + 0x0)
    6: r2 = 0x1
    7: r1 += r2
    8: r2 = global[kept] ll
   10: r2 = addr_space_cast(r2, 0, 1)
   11: *(u64 *)(r2 + 0x0) = r1
   12: w0 = 0x0
   13: exit
        ; insn 0: GlobalData kept
        ; insn 2: MapFd pinnedMemory
        ; insn 8: GlobalData kept
