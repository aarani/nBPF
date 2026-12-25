object Nbpf.Compiler.Fixtures.ArenaMaps

ArenaMaps.Bump:  ; 40 slots, stack 0 bytes (0 spilled)
    0: r1 = global[counter] ll
    2: r2 = map[memory] ll
    4: r1 = addr_space_cast(r1, 0, 1)
    5: r1 = *(u64 *)(r1 + 0x0)
    6: r2 = 0x1
    7: r1 += r2
    8: r2 = global[counter] ll
   10: r2 = addr_space_cast(r2, 0, 1)
   11: *(u64 *)(r2 + 0x0) = r1
   12: r1 = global[address] ll
   14: r1 = *(u64 *)(r1 + 0x0)
   15: r2 = 0x0
   16: w3 = 0x0
   17: if w3 s>= 0x10 goto +0x10
   18: if r1 == 0x0 goto +0xf
   19: r4 = addr_space_cast(r1, 0, 1)
   20: r6 = *(u64 *)(r4 + 0x0)
   21: r7 = r2
   22: r7 += r6
   23: r6 = *(u64 *)(r4 + 0x0)
   24: r8 = 0x1
   25: r6 += r8
   26: *(u64 *)(r4 + 0x0) = r6
   27: r4 = *(u64 *)(r4 + 0x8)
   28: r6 = r3
   29: w6 += 0x1
   30: r3 = r6
   31: r1 = r4
   32: r2 = r7
   33: goto -0x11
   34: r1 = global[seen] ll
   36: r1 = addr_space_cast(r1, 0, 1)
   37: *(u64 *)(r1 + 0x0) = r2
   38: w0 = 0x0
   39: exit
        ; insn 0: GlobalData counter
        ; insn 2: MapFd memory
        ; insn 8: GlobalData counter
        ; insn 12: GlobalData address
        ; insn 34: GlobalData seen
