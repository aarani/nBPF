object Nbpf.Compiler.Fixtures.ArenaPages

ArenaPages.Allocate:  ; 23 slots, stack 0 bytes (0 spilled)
    0: call ArenaPages.IsTheTest
    1: if w0 == 0x0 goto +0x13
    2: r1 = global[page] ll
    4: r1 = *(u64 *)(r1 + 0x0)
    5: if r1 != 0x0 goto +0xf
    6: r1 = map[memory] ll
    8: r2 = 0x0
    9: r3 = 0x1
   10: r4 = -0x1
   11: r5 = 0x0
   12: call kfunc bpf_arena_alloc_pages
   13: if r0 == 0x0 goto +0x7
   14: r1 = map[memory] ll
   16: r1 = addr_space_cast(r0, 0, 1)
   17: *(u64 *)(r1 + 0x0) = 0x6e627066
   18: r1 = global[page] ll
   20: *(u64 *)(r1 + 0x0) = r0
   21: w0 = 0x0
   22: exit
        ; insn 0: Call ArenaPages.IsTheTest
        ; insn 2: GlobalData page
        ; insn 6: MapFd memory
        ; insn 12: Kfunc bpf_arena_alloc_pages
        ; insn 14: MapFd memory
        ; insn 18: GlobalData page

ArenaPages.Free:  ; 15 slots, stack 0 bytes (0 spilled)
    0: call ArenaPages.IsTheTest
    1: if w0 == 0x0 goto +0xb
    2: r1 = global[page] ll
    4: r1 = *(u64 *)(r1 + 0x0)
    5: if r1 == 0x0 goto +0x7
    6: r1 = global[page] ll
    8: r2 = *(u64 *)(r1 + 0x0)
    9: r1 = map[memory] ll
   11: r3 = 0x1
   12: call kfunc bpf_arena_free_pages
   13: w0 = 0x0
   14: exit
        ; insn 0: Call ArenaPages.IsTheTest
        ; insn 2: GlobalData page
        ; insn 6: GlobalData page
        ; insn 9: MapFd memory
        ; insn 12: Kfunc bpf_arena_free_pages

ArenaPages.IsTheTest:  ; 21 slots, stack 16 bytes (0 spilled)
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
