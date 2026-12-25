object Nbpf.Compiler.Fixtures.KfuncObjects

KfuncObjects.Lists:  ; 87 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x4d
    8: r1 = 0x0
    9: r2 = 0x0
   10: call kfunc bpf_obj_new_impl
   11: r7 = r0
   12: if r7 == 0x0 goto +0x46
   13: r1 = 0x7
   14: *(u64 *)(r7 + 0x0) = r1
   15: r1 = 0x0
   16: r2 = 0x0
   17: call kfunc bpf_obj_new_impl
   18: r8 = r0
   19: if r8 == 0x0 goto +0x3a
   20: r1 = 0x9
   21: *(u64 *)(r8 + 0x0) = r1
   22: r1 = r6
   23: call 0x5d
   24: r1 = r6
   25: r1 += 0x8
   26: r2 = r7
   27: r2 += 0x8
   28: r3 = 0x0
   29: r4 = 0x0
   30: call kfunc bpf_list_push_front_impl
   31: r1 = r6
   32: r1 += 0x8
   33: r2 = r8
   34: r2 += 0x8
   35: r3 = 0x0
   36: r4 = 0x0
   37: call kfunc bpf_list_push_back_impl
   38: r1 = r6
   39: r1 += 0x8
   40: call kfunc bpf_list_pop_front
   41: r1 = r0
   42: if r1 == 0x0 goto +0x3
   43: r1 -= 0x8
   44: r8 = r1
   45: goto +0x2
   46: r1 = 0x0
   47: r8 = r1
   48: r1 = r6
   49: r1 += 0x8
   50: call kfunc bpf_list_pop_back
   51: r1 = r0
   52: if r1 == 0x0 goto +0x3
   53: r1 -= 0x8
   54: r9 = r1
   55: goto +0x2
   56: r1 = 0x0
   57: r9 = r1
   58: r1 = r6
   59: call 0x5e
   60: if r8 == 0x0 goto +0x7
   61: r1 = *(u64 *)(r8 + 0x0)
   62: r2 = r1
   63: r1 = 0x0
   64: call KfuncObjects.Store
   65: r1 = r8
   66: r2 = 0x0
   67: call kfunc bpf_obj_drop_impl
   68: if r9 == 0x0 goto +0x7
   69: r1 = *(u64 *)(r9 + 0x0)
   70: r2 = r1
   71: r1 = 0x1
   72: call KfuncObjects.Store
   73: r1 = r9
   74: r2 = 0x0
   75: call kfunc bpf_obj_drop_impl
   76: w0 = 0x0
   77: exit
   78: r1 = r7
   79: r2 = 0x0
   80: call kfunc bpf_obj_drop_impl
   81: w0 = 0x0
   82: exit
   83: w0 = 0x0
   84: exit
   85: w0 = 0x0
   86: exit
        ; insn 1: MapFd states
        ; insn 8: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 10: Kfunc bpf_obj_new_impl
        ; insn 15: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 17: Kfunc bpf_obj_new_impl
        ; insn 30: Kfunc bpf_list_push_front_impl
        ; insn 37: Kfunc bpf_list_push_back_impl
        ; insn 40: Kfunc bpf_list_pop_front
        ; insn 50: Kfunc bpf_list_pop_back
        ; insn 64: Call KfuncObjects.Store
        ; insn 67: Kfunc bpf_obj_drop_impl
        ; insn 72: Call KfuncObjects.Store
        ; insn 75: Kfunc bpf_obj_drop_impl
        ; insn 80: Kfunc bpf_obj_drop_impl

KfuncObjects.Tree:  ; 64 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x36
    8: r1 = 0x5
    9: r2 = r1
   10: r1 = r6
   11: call KfuncObjects.Add
   12: r1 = 0x3
   13: r2 = r1
   14: r1 = r6
   15: call KfuncObjects.Add
   16: r1 = 0x8
   17: r2 = r1
   18: r1 = r6
   19: call KfuncObjects.Add
   20: r1 = r6
   21: call 0x5d
   22: r1 = r6
   23: r1 += 0x18
   24: call kfunc bpf_rbtree_first
   25: r1 = r0
   26: if r1 == 0x0 goto +0x2
   27: r1 -= 0x8
   28: goto +0x2
   29: r2 = 0x0
   30: r1 = r2
   31: if r1 == 0x0 goto +0x1a
   32: r2 = r6
   33: r2 += 0x18
   34: r1 += 0x8
   35: r0 = r1
   36: r1 = r2
   37: r2 = r0
   38: call kfunc bpf_rbtree_remove
   39: r1 = r0
   40: if r1 == 0x0 goto +0x3
   41: r1 -= 0x8
   42: r7 = r1
   43: goto +0x2
   44: r1 = 0x0
   45: r7 = r1
   46: r1 = r6
   47: call 0x5e
   48: if r7 == 0x0 goto +0x7
   49: r1 = *(u64 *)(r7 + 0x0)
   50: r2 = r1
   51: r1 = 0x2
   52: call KfuncObjects.Store
   53: r1 = r7
   54: r2 = 0x0
   55: call kfunc bpf_obj_drop_impl
   56: w0 = 0x0
   57: exit
   58: r1 = r6
   59: call 0x5e
   60: w0 = 0x0
   61: exit
   62: w0 = 0x0
   63: exit
        ; insn 1: MapFd states
        ; insn 11: Call KfuncObjects.Add
        ; insn 15: Call KfuncObjects.Add
        ; insn 19: Call KfuncObjects.Add
        ; insn 24: Kfunc bpf_rbtree_first
        ; insn 38: Kfunc bpf_rbtree_remove
        ; insn 52: Call KfuncObjects.Store
        ; insn 55: Kfunc bpf_obj_drop_impl

KfuncObjects.References:  ; 24 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x0
    1: r2 = 0x0
    2: call kfunc bpf_obj_new_impl
    3: r6 = r0
    4: if r6 == 0x0 goto +0x11
    5: r1 = r6
    6: r2 = 0x0
    7: call kfunc bpf_refcount_acquire_impl
    8: r7 = r0
    9: if r7 == 0x0 goto +0x7
   10: r1 = 0x1
   11: r2 = r1
   12: r1 = 0x5
   13: call KfuncObjects.Store
   14: r1 = r7
   15: r2 = 0x0
   16: call kfunc bpf_obj_drop_impl
   17: r1 = r6
   18: r2 = 0x0
   19: call kfunc bpf_obj_drop_impl
   20: w0 = 0x0
   21: exit
   22: w0 = 0x0
   23: exit
        ; insn 0: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Counted
        ; insn 2: Kfunc bpf_obj_new_impl
        ; insn 7: Kfunc bpf_refcount_acquire_impl
        ; insn 13: Call KfuncObjects.Store
        ; insn 16: Kfunc bpf_obj_drop_impl
        ; insn 19: Kfunc bpf_obj_drop_impl

KfuncObjects.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen

KfuncObjects.Add:  ; 28 slots, stack 0 bytes (0 spilled)
    0: r7 = r1
    1: r6 = r2
    2: r1 = 0x0
    3: r2 = 0x0
    4: call kfunc bpf_obj_new_impl
    5: r8 = r0
    6: if r8 == 0x0 goto +0x13
    7: *(u64 *)(r8 + 0x0) = r6
    8: r1 = r7
    9: call 0x5d
   10: r1 = r7
   11: r1 += 0x18
   12: r2 = func KfuncObjects.Less@8 ll
   14: r3 = r8
   15: r3 += 0x8
   16: r0 = r2
   17: r2 = r3
   18: r3 = r0
   19: r4 = 0x0
   20: r5 = 0x0
   21: call kfunc bpf_rbtree_add_impl
   22: r1 = r7
   23: call 0x5e
   24: r0 = 0x0
   25: exit
   26: r0 = 0x0
   27: exit
        ; insn 2: CoreTypeIdLocal Nbpf.Compiler.Fixtures.TreeItem
        ; insn 4: Kfunc bpf_obj_new_impl
        ; insn 12: Function KfuncObjects.Less@8
        ; insn 21: Kfunc bpf_rbtree_add_impl

KfuncObjects.Less@8:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 - 0x8)
    1: r2 = *(u64 *)(r2 - 0x8)
    2: w3 = 0x1
    3: if r1 < r2 goto +0x1
    4: w3 = 0x0
    5: w0 = w3
    6: exit
