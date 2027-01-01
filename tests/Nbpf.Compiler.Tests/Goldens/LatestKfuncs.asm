object Nbpf.Compiler.Fixtures.LatestKfuncs

LatestKfuncs.Look:  ; 101 slots, stack 32 bytes (24 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x5b
    8: r1 = r6
    9: r2 = 0x5
   10: call LatestKfuncs.Add
   11: r1 = r6
   12: r2 = 0x3
   13: call LatestKfuncs.Add
   14: r1 = r6
   15: r2 = 0x8
   16: call LatestKfuncs.Add
   17: r7 = 0x0
   18: r8 = 0x0
   19: r0 = 0x0
   20: *(u64 *)(r10 - 0x10) = r0
   21: r0 = 0x0
   22: *(u64 *)(r10 - 0x18) = r0
   23: r0 = 0x0
   24: *(u64 *)(r10 - 0x20) = r0
   25: r1 = r6
   26: call 0x5d
   27: r1 = r6
   28: r1 += 0x8
   29: call kfunc bpf_list_front
   30: if r0 == 0x0 goto +0x2
   31: r0 -= 0x8
   32: goto +0x1
   33: r0 = 0x0
   34: if r0 == 0x0 goto +0x1
   35: r7 = *(u64 *)(r0 + 0x0)
   36: r1 = r6
   37: r1 += 0x8
   38: call kfunc bpf_list_back
   39: if r0 == 0x0 goto +0x2
   40: r0 -= 0x8
   41: goto +0x1
   42: r0 = 0x0
   43: if r0 == 0x0 goto +0x1
   44: r8 = *(u64 *)(r0 + 0x0)
   45: r1 = r6
   46: r1 += 0x18
   47: call kfunc bpf_rbtree_root
   48: r9 = r0
   49: if r9 == 0x0 goto +0x2
   50: r9 -= 0x8
   51: goto +0x1
   52: r9 = 0x0
   53: if r9 == 0x0 goto +0x1c
   54: r0 = *(u64 *)(r9 + 0x0)
   55: *(u64 *)(r10 - 0x10) = r0
   56: r1 = r6
   57: r1 += 0x18
   58: r2 = r9
   59: r2 += 0x8
   60: call kfunc bpf_rbtree_left
   61: r1 = r0
   62: if r1 == 0x0 goto +0x2
   63: r1 -= 0x8
   64: goto +0x1
   65: r1 = 0x0
   66: if r1 == 0x0 goto +0x2
   67: r0 = *(u64 *)(r1 + 0x0)
   68: *(u64 *)(r10 - 0x18) = r0
   69: r1 = r6
   70: r1 += 0x18
   71: r9 += 0x8
   72: r2 = r9
   73: call kfunc bpf_rbtree_right
   74: r1 = r0
   75: if r1 == 0x0 goto +0x2
   76: r1 -= 0x8
   77: goto +0x1
   78: r1 = 0x0
   79: if r1 == 0x0 goto +0x2
   80: r0 = *(u64 *)(r1 + 0x0)
   81: *(u64 *)(r10 - 0x20) = r0
   82: r1 = r6
   83: call 0x5e
   84: r2 = r7
   85: r1 = 0x0
   86: call LatestKfuncs.Store
   87: r2 = r8
   88: r1 = 0x1
   89: call LatestKfuncs.Store
   90: r1 = 0x2
   91: r2 = *(u64 *)(r10 - 0x10)
   92: call LatestKfuncs.Store
   93: r1 = 0x3
   94: r2 = *(u64 *)(r10 - 0x18)
   95: call LatestKfuncs.Store
   96: r1 = 0x4
   97: r2 = *(u64 *)(r10 - 0x20)
   98: call LatestKfuncs.Store
   99: w0 = 0x0
  100: exit
        ; insn 1: MapFd states
        ; insn 10: Call LatestKfuncs.Add
        ; insn 13: Call LatestKfuncs.Add
        ; insn 16: Call LatestKfuncs.Add
        ; insn 29: Kfunc bpf_list_front
        ; insn 38: Kfunc bpf_list_back
        ; insn 47: Kfunc bpf_rbtree_root
        ; insn 60: Kfunc bpf_rbtree_left
        ; insn 73: Kfunc bpf_rbtree_right
        ; insn 86: Call LatestKfuncs.Store
        ; insn 89: Call LatestKfuncs.Store
        ; insn 92: Call LatestKfuncs.Store
        ; insn 95: Call LatestKfuncs.Store
        ; insn 98: Call LatestKfuncs.Store

LatestKfuncs.Add:  ; 40 slots, stack 0 bytes (0 spilled)
    0: r7 = r1
    1: r6 = r2
    2: r1 = 0x0
    3: r2 = 0x0
    4: call kfunc bpf_obj_new_impl
    5: r8 = r0
    6: if r8 == 0x0 goto +0xe
    7: *(u64 *)(r8 + 0x0) = r6
    8: r1 = r7
    9: call 0x5d
   10: r1 = r7
   11: r1 += 0x18
   12: r3 = func LatestKfuncs.Less@8 ll
   14: r8 += 0x8
   15: r2 = r8
   16: r4 = 0x0
   17: r5 = 0x0
   18: call kfunc bpf_rbtree_add_impl
   19: r1 = r7
   20: call 0x5e
   21: r1 = 0x0
   22: r2 = 0x0
   23: call kfunc bpf_obj_new_impl
   24: r8 = r0
   25: if r8 == 0x0 goto +0xc
   26: *(u64 *)(r8 + 0x0) = r6
   27: r1 = r7
   28: call 0x5d
   29: r1 = r7
   30: r1 += 0x8
   31: r8 += 0x8
   32: r2 = r8
   33: r3 = 0x0
   34: r4 = 0x0
   35: call kfunc bpf_list_push_back_impl
   36: r1 = r7
   37: call 0x5e
   38: r0 = 0x0
   39: exit
        ; insn 2: CoreTypeIdLocal Nbpf.Compiler.Fixtures.TreeItem
        ; insn 4: Kfunc bpf_obj_new_impl
        ; insn 12: Function LatestKfuncs.Less@8
        ; insn 18: Kfunc bpf_rbtree_add_impl
        ; insn 21: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 23: Kfunc bpf_obj_new_impl
        ; insn 35: Kfunc bpf_list_push_back_impl

LatestKfuncs.Less@8:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 - 0x8)
    1: r2 = *(u64 *)(r2 - 0x8)
    2: w0 = 0x1
    3: if r1 < r2 goto +0x1
    4: w0 = 0x0
    5: exit

LatestKfuncs.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd seen
