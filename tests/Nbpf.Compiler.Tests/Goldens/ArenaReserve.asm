object Nbpf.Compiler.Fixtures.ArenaReserve

ArenaReserve.Reserve:  ; 41 slots, stack 0 bytes (0 spilled)
    0: call ArenaReserve.IsTheTest
    1: if w0 != 0x0 goto +0x2
    2: w0 = 0x0
    3: exit
    4: r1 = global[address] ll
    6: r2 = *(u64 *)(r1 + 0x0)
    7: r1 = map[memory] ll
    9: r3 = 0x1
   10: call kfunc bpf_arena_reserve_pages
   11: r0 <<= 0x20
   12: r0 s>>= 0x20
   13: r1 = global[first] ll
   15: *(u64 *)(r1 + 0x0) = r0
   16: r1 = global[address] ll
   18: r2 = *(u64 *)(r1 + 0x0)
   19: r1 = map[memory] ll
   21: r3 = 0x1
   22: call kfunc bpf_arena_reserve_pages
   23: r0 <<= 0x20
   24: r0 s>>= 0x20
   25: r1 = global[again] ll
   27: *(u64 *)(r1 + 0x0) = r0
   28: r1 = global[address] ll
   30: r2 = *(u64 *)(r1 + 0x0)
   31: r1 = map[memory] ll
   33: r3 = 0x1
   34: r4 = -0x1
   35: r5 = 0x0
   36: call kfunc bpf_arena_alloc_pages
   37: r1 = global[allocated] ll
   39: *(u64 *)(r1 + 0x0) = r0
   40: goto -0x27
        ; insn 0: Call ArenaReserve.IsTheTest
        ; insn 4: GlobalData address
        ; insn 7: MapFd memory
        ; insn 10: Kfunc bpf_arena_reserve_pages
        ; insn 13: GlobalData first
        ; insn 16: GlobalData address
        ; insn 19: MapFd memory
        ; insn 22: Kfunc bpf_arena_reserve_pages
        ; insn 25: GlobalData again
        ; insn 28: GlobalData address
        ; insn 31: MapFd memory
        ; insn 36: Kfunc bpf_arena_alloc_pages
        ; insn 37: GlobalData allocated

ArenaReserve.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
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
   15: w0 = 0x1
   16: if r1 == r2 goto +0x1
   17: w0 = 0x0
   18: exit
   19: w0 = 0x0
   20: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
