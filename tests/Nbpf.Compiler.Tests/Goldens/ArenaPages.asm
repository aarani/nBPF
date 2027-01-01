object Nbpf.Compiler.Fixtures.ArenaPages

ArenaPages.Allocate:  ; 42 slots, stack 16 bytes (0 spilled)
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
   20: if w3 == 0x0 goto +0x13
   21: r1 = global[page] ll
   23: r1 = *(u64 *)(r1 + 0x0)
   24: if r1 != 0x0 goto +0xf
   25: r1 = map[memory] ll
   27: r2 = 0x0
   28: r3 = 0x1
   29: r4 = -0x1
   30: r5 = 0x0
   31: call kfunc bpf_arena_alloc_pages
   32: if r0 == 0x0 goto +0x7
   33: r1 = map[memory] ll
   35: r1 = addr_space_cast(r0, 0, 1)
   36: *(u64 *)(r1 + 0x0) = 0x6e627066
   37: r1 = global[page] ll
   39: *(u64 *)(r1 + 0x0) = r0
   40: w0 = 0x0
   41: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 21: GlobalData page
        ; insn 25: MapFd memory
        ; insn 31: Kfunc bpf_arena_alloc_pages
        ; insn 33: MapFd memory
        ; insn 37: GlobalData page

ArenaPages.Free:  ; 34 slots, stack 16 bytes (0 spilled)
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
   20: if w3 == 0x0 goto +0xb
   21: r1 = global[page] ll
   23: r1 = *(u64 *)(r1 + 0x0)
   24: if r1 == 0x0 goto +0x7
   25: r1 = global[page] ll
   27: r2 = *(u64 *)(r1 + 0x0)
   28: r1 = map[memory] ll
   30: r3 = 0x1
   31: call kfunc bpf_arena_free_pages
   32: w0 = 0x0
   33: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh
        ; insn 21: GlobalData page
        ; insn 25: GlobalData page
        ; insn 28: MapFd memory
        ; insn 31: Kfunc bpf_arena_free_pages
