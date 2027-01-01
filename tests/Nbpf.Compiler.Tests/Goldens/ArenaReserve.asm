object Nbpf.Compiler.Fixtures.ArenaReserve

ArenaReserve.Reserve:  ; 60 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x8
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: goto +0x1
   19: w3 = 0x0
   20: if w3 != 0x0 goto +0x2
   21: w0 = 0x0
   22: exit
   23: r1 = global[address] ll
   25: r2 = *(u64 *)(r1 + 0x0)
   26: r1 = map[memory] ll
   28: r3 = 0x1
   29: call kfunc bpf_arena_reserve_pages
   30: r0 <<= 0x20
   31: r0 s>>= 0x20
   32: r1 = global[first] ll
   34: *(u64 *)(r1 + 0x0) = r0
   35: r1 = global[address] ll
   37: r2 = *(u64 *)(r1 + 0x0)
   38: r1 = map[memory] ll
   40: r3 = 0x1
   41: call kfunc bpf_arena_reserve_pages
   42: r0 <<= 0x20
   43: r0 s>>= 0x20
   44: r1 = global[again] ll
   46: *(u64 *)(r1 + 0x0) = r0
   47: r1 = global[address] ll
   49: r2 = *(u64 *)(r1 + 0x0)
   50: r1 = map[memory] ll
   52: r3 = 0x1
   53: r4 = -0x1
   54: r5 = 0x0
   55: call kfunc bpf_arena_alloc_pages
   56: r1 = global[allocated] ll
   58: *(u64 *)(r1 + 0x0) = r0
   59: goto -0x27
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 23: GlobalData address
        ; insn 26: MapFd memory
        ; insn 29: Kfunc bpf_arena_reserve_pages
        ; insn 32: GlobalData first
        ; insn 35: GlobalData address
        ; insn 38: MapFd memory
        ; insn 41: Kfunc bpf_arena_reserve_pages
        ; insn 44: GlobalData again
        ; insn 47: GlobalData address
        ; insn 50: MapFd memory
        ; insn 55: Kfunc bpf_arena_alloc_pages
        ; insn 56: GlobalData allocated
