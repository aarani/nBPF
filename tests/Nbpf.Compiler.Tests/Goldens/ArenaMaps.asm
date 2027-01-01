object Nbpf.Compiler.Fixtures.ArenaMaps

ArenaMaps.Bump:  ; 31 slots, stack 0 bytes (0 spilled)
    0: r1 = global[counter] ll
    2: r2 = map[memory] ll
    4: r1 = addr_space_cast(r1, 0, 1)
    5: r1 = *(u64 *)(r1 + 0x0)
    6: r1 += 0x1
    7: r2 = global[counter] ll
    9: r2 = addr_space_cast(r2, 0, 1)
   10: *(u64 *)(r2 + 0x0) = r1
   11: r1 = global[address] ll
   13: r1 = *(u64 *)(r1 + 0x0)
   14: r2 = 0x0
   15: w3 = 0x0
   16: if r1 == 0x0 goto +0x8
   17: r4 = addr_space_cast(r1, 0, 1)
   18: r5 = *(u64 *)(r4 + 0x0)
   19: r2 += r5
   20: r5 += 0x1
   21: *(u64 *)(r4 + 0x0) = r5
   22: r1 = *(u64 *)(r4 + 0x8)
   23: w3 += 0x1
   24: if w3 s< 0x10 goto -0x9
   25: r1 = global[seen] ll
   27: r1 = addr_space_cast(r1, 0, 1)
   28: *(u64 *)(r1 + 0x0) = r2
   29: w0 = 0x0
   30: exit
        ; insn 0: GlobalData counter
        ; insn 2: MapFd memory
        ; insn 7: GlobalData counter
        ; insn 11: GlobalData address
        ; insn 25: GlobalData seen
