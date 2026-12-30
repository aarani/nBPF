object Nbpf.Compiler.Fixtures.ArenaReserve

ArenaReserve.Reserve:  ; 52 slots, stack 0 bytes (0 spilled)
    0: call ArenaReserve.IsTheTest
    1: r1 = r0
    2: if w1 != 0x0 goto +0x2
    3: w0 = 0x0
    4: exit
    5: r1 = global[address] ll
    7: r1 = *(u64 *)(r1 + 0x0)
    8: r2 = r1
    9: r1 = map[memory] ll
   11: r3 = 0x1
   12: call kfunc bpf_arena_reserve_pages
   13: r1 = r0
   14: w1 = w1
   15: r1 <<= 0x20
   16: r1 s>>= 0x20
   17: r2 = global[first] ll
   19: *(u64 *)(r2 + 0x0) = r1
   20: r1 = global[address] ll
   22: r1 = *(u64 *)(r1 + 0x0)
   23: r2 = r1
   24: r1 = map[memory] ll
   26: r3 = 0x1
   27: call kfunc bpf_arena_reserve_pages
   28: r1 = r0
   29: w1 = w1
   30: r1 <<= 0x20
   31: r1 s>>= 0x20
   32: r2 = global[again] ll
   34: *(u64 *)(r2 + 0x0) = r1
   35: r1 = global[address] ll
   37: r1 = *(u64 *)(r1 + 0x0)
   38: r2 = 0x0
   39: r5 = r2
   40: r2 = r1
   41: r1 = map[memory] ll
   43: r3 = 0x1
   44: r4 = -0x1
   45: call kfunc bpf_arena_alloc_pages
   46: r1 = r0
   47: r2 = global[allocated] ll
   49: *(u64 *)(r2 + 0x0) = r1
   50: w0 = 0x0
   51: exit
        ; insn 0: Call ArenaReserve.IsTheTest
        ; insn 5: GlobalData address
        ; insn 9: MapFd memory
        ; insn 12: Kfunc bpf_arena_reserve_pages
        ; insn 17: GlobalData first
        ; insn 20: GlobalData address
        ; insn 24: MapFd memory
        ; insn 27: Kfunc bpf_arena_reserve_pages
        ; insn 32: GlobalData again
        ; insn 35: GlobalData address
        ; insn 41: MapFd memory
        ; insn 45: Kfunc bpf_arena_alloc_pages
        ; insn 47: GlobalData allocated

ArenaReserve.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
