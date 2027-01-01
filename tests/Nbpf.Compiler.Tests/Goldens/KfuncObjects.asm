object Nbpf.Compiler.Fixtures.KfuncObjects

KfuncObjects.Lists:  ; 74 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x40
    8: r1 = 0x0
    9: r2 = 0x0
   10: call kfunc bpf_obj_new_impl
   11: r7 = r0
   12: if r7 == 0x0 goto +0x3b
   13: *(u64 *)(r7 + 0x0) = 0x7
   14: r1 = 0x0
   15: r2 = 0x0
   16: call kfunc bpf_obj_new_impl
   17: r8 = r0
   18: if r8 == 0x0 goto +0x32
   19: *(u64 *)(r8 + 0x0) = 0x9
   20: r1 = r6
   21: call 0x5d
   22: r1 = r6
   23: r1 += 0x8
   24: r7 += 0x8
   25: r2 = r7
   26: r3 = 0x0
   27: r4 = 0x0
   28: call kfunc bpf_list_push_front_impl
   29: r1 = r6
   30: r1 += 0x8
   31: r8 += 0x8
   32: r2 = r8
   33: r3 = 0x0
   34: r4 = 0x0
   35: call kfunc bpf_list_push_back_impl
   36: r1 = r6
   37: r1 += 0x8
   38: call kfunc bpf_list_pop_front
   39: r8 = r0
   40: if r8 == 0x0 goto +0x2
   41: r8 -= 0x8
   42: goto +0x1
   43: r8 = 0x0
   44: r1 = r6
   45: r1 += 0x8
   46: call kfunc bpf_list_pop_back
   47: r9 = r0
   48: if r9 == 0x0 goto +0x2
   49: r9 -= 0x8
   50: goto +0x1
   51: r9 = 0x0
   52: r1 = r6
   53: call 0x5e
   54: if r8 == 0x0 goto +0x6
   55: r2 = *(u64 *)(r8 + 0x0)
   56: r1 = 0x0
   57: call KfuncObjects.Store
   58: r1 = r8
   59: r2 = 0x0
   60: call kfunc bpf_obj_drop_impl
   61: if r9 == 0x0 goto +0xa
   62: r2 = *(u64 *)(r9 + 0x0)
   63: r1 = 0x1
   64: call KfuncObjects.Store
   65: r1 = r9
   66: r2 = 0x0
   67: call kfunc bpf_obj_drop_impl
   68: goto +0x3
   69: r1 = r7
   70: r2 = 0x0
   71: call kfunc bpf_obj_drop_impl
   72: w0 = 0x0
   73: exit
        ; insn 1: MapFd states
        ; insn 8: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 10: Kfunc bpf_obj_new_impl
        ; insn 14: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 16: Kfunc bpf_obj_new_impl
        ; insn 28: Kfunc bpf_list_push_front_impl
        ; insn 35: Kfunc bpf_list_push_back_impl
        ; insn 38: Kfunc bpf_list_pop_front
        ; insn 46: Kfunc bpf_list_pop_back
        ; insn 57: Call KfuncObjects.Store
        ; insn 60: Kfunc bpf_obj_drop_impl
        ; insn 64: Call KfuncObjects.Store
        ; insn 67: Kfunc bpf_obj_drop_impl
        ; insn 71: Kfunc bpf_obj_drop_impl

KfuncObjects.Tree:  ; 51 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r6 = r0
    7: if r6 == 0x0 goto +0x29
    8: r1 = r6
    9: r2 = 0x5
   10: call KfuncObjects.Add
   11: r1 = r6
   12: r2 = 0x3
   13: call KfuncObjects.Add
   14: r1 = r6
   15: r2 = 0x8
   16: call KfuncObjects.Add
   17: r1 = r6
   18: call 0x5d
   19: r1 = r6
   20: r1 += 0x18
   21: call kfunc bpf_rbtree_first
   22: if r0 == 0x0 goto +0x2
   23: r0 -= 0x8
   24: goto +0x1
   25: r0 = 0x0
   26: if r0 == 0x0 goto +0x14
   27: r1 = r6
   28: r1 += 0x18
   29: r0 += 0x8
   30: r2 = r0
   31: call kfunc bpf_rbtree_remove
   32: r7 = r0
   33: if r7 == 0x0 goto +0x2
   34: r7 -= 0x8
   35: goto +0x1
   36: r7 = 0x0
   37: r1 = r6
   38: call 0x5e
   39: if r7 == 0x0 goto +0x9
   40: r2 = *(u64 *)(r7 + 0x0)
   41: r1 = 0x2
   42: call KfuncObjects.Store
   43: r1 = r7
   44: r2 = 0x0
   45: call kfunc bpf_obj_drop_impl
   46: goto +0x2
   47: r1 = r6
   48: call 0x5e
   49: w0 = 0x0
   50: exit
        ; insn 1: MapFd states
        ; insn 10: Call KfuncObjects.Add
        ; insn 13: Call KfuncObjects.Add
        ; insn 16: Call KfuncObjects.Add
        ; insn 21: Kfunc bpf_rbtree_first
        ; insn 31: Kfunc bpf_rbtree_remove
        ; insn 42: Call KfuncObjects.Store
        ; insn 45: Kfunc bpf_obj_drop_impl

KfuncObjects.References:  ; 21 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x0
    1: r2 = 0x0
    2: call kfunc bpf_obj_new_impl
    3: r6 = r0
    4: if r6 == 0x0 goto +0xe
    5: r1 = r6
    6: r2 = 0x0
    7: call kfunc bpf_refcount_acquire_impl
    8: r7 = r0
    9: if r7 == 0x0 goto +0x6
   10: r1 = 0x5
   11: r2 = 0x1
   12: call KfuncObjects.Store
   13: r1 = r7
   14: r2 = 0x0
   15: call kfunc bpf_obj_drop_impl
   16: r1 = r6
   17: r2 = 0x0
   18: call kfunc bpf_obj_drop_impl
   19: w0 = 0x0
   20: exit
        ; insn 0: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Counted
        ; insn 2: Kfunc bpf_obj_new_impl
        ; insn 7: Kfunc bpf_refcount_acquire_impl
        ; insn 12: Call KfuncObjects.Store
        ; insn 15: Kfunc bpf_obj_drop_impl
        ; insn 18: Kfunc bpf_obj_drop_impl

KfuncObjects.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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

KfuncObjects.Add:  ; 23 slots, stack 0 bytes (0 spilled)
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
   12: r3 = func KfuncObjects.Less@8 ll
   14: r8 += 0x8
   15: r2 = r8
   16: r4 = 0x0
   17: r5 = 0x0
   18: call kfunc bpf_rbtree_add_impl
   19: r1 = r7
   20: call 0x5e
   21: r0 = 0x0
   22: exit
        ; insn 2: CoreTypeIdLocal Nbpf.Compiler.Fixtures.TreeItem
        ; insn 4: Kfunc bpf_obj_new_impl
        ; insn 12: Function KfuncObjects.Less@8
        ; insn 18: Kfunc bpf_rbtree_add_impl

KfuncObjects.Less@8:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 - 0x8)
    1: r2 = *(u64 *)(r2 - 0x8)
    2: w0 = 0x1
    3: if r1 < r2 goto +0x1
    4: w0 = 0x0
    5: exit
