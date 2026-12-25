object Nbpf.Compiler.Fixtures.ArenaPages

ArenaPages.Allocate:  ; 32 slots, stack 0 bytes (0 spilled)
    0: call ArenaPages.IsTheTest
    1: r1 = r0
    2: if w1 == 0x0 goto +0x1b
    3: r1 = global[page] ll
    5: r1 = *(u64 *)(r1 + 0x0)
    6: if r1 != 0x0 goto +0x17
    7: r1 = 0x0
    8: r2 = 0x0
    9: r5 = r2
   10: r2 = r1
   11: r1 = map[memory] ll
   13: r3 = 0x1
   14: r4 = -0x1
   15: call kfunc bpf_arena_alloc_pages
   16: r1 = r0
   17: if r1 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: r2 = map[memory] ll
   22: r2 = addr_space_cast(r1, 0, 1)
   23: r3 = 0x6e627066
   24: *(u64 *)(r2 + 0x0) = r3
   25: r2 = global[page] ll
   27: *(u64 *)(r2 + 0x0) = r1
   28: w0 = 0x0
   29: exit
   30: w0 = 0x0
   31: exit
        ; insn 0: Call ArenaPages.IsTheTest
        ; insn 3: GlobalData page
        ; insn 11: MapFd memory
        ; insn 15: Kfunc bpf_arena_alloc_pages
        ; insn 20: MapFd memory
        ; insn 25: GlobalData page

ArenaPages.Free:  ; 17 slots, stack 0 bytes (0 spilled)
    0: call ArenaPages.IsTheTest
    1: r1 = r0
    2: if w1 == 0x0 goto +0xc
    3: r1 = global[page] ll
    5: r1 = *(u64 *)(r1 + 0x0)
    6: if r1 == 0x0 goto +0x8
    7: r1 = global[page] ll
    9: r1 = *(u64 *)(r1 + 0x0)
   10: r2 = r1
   11: r1 = map[memory] ll
   13: r3 = 0x1
   14: call kfunc bpf_arena_free_pages
   15: w0 = 0x0
   16: exit
        ; insn 0: Call ArenaPages.IsTheTest
        ; insn 3: GlobalData page
        ; insn 7: GlobalData page
        ; insn 11: MapFd memory
        ; insn 14: Kfunc bpf_arena_free_pages

ArenaPages.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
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
