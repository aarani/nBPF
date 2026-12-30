object Nbpf.Compiler.Fixtures.LatestKfuncs

LatestKfuncs.Look:  ; 146 slots, stack 56 bytes (48 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[states] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: *(u64 *)(r10 - 0x10) = r0
    7: r0 = *(u64 *)(r10 - 0x10)
    8: if r0 == 0x0 goto +0x87
    9: r1 = 0x5
   10: r2 = r1
   11: r1 = *(u64 *)(r10 - 0x10)
   12: call LatestKfuncs.Add
   13: r1 = 0x3
   14: r2 = r1
   15: r1 = *(u64 *)(r10 - 0x10)
   16: call LatestKfuncs.Add
   17: r1 = 0x8
   18: r2 = r1
   19: r1 = *(u64 *)(r10 - 0x10)
   20: call LatestKfuncs.Add
   21: r7 = 0x0
   22: r8 = 0x0
   23: r9 = 0x0
   24: r6 = 0x0
   25: r0 = 0x0
   26: *(u64 *)(r10 - 0x18) = r0
   27: r1 = *(u64 *)(r10 - 0x10)
   28: call 0x5d
   29: r0 = *(u64 *)(r10 - 0x10)
   30: r1 = r0
   31: r1 += 0x8
   32: call kfunc bpf_list_front
   33: r1 = r0
   34: if r1 == 0x0 goto +0x2
   35: r1 -= 0x8
   36: goto +0x2
   37: r2 = 0x0
   38: r1 = r2
   39: if r1 != 0x0 goto +0x1
   40: goto +0x2
   41: r1 = *(u64 *)(r1 + 0x0)
   42: r7 = r1
   43: r0 = *(u64 *)(r10 - 0x10)
   44: r1 = r0
   45: r1 += 0x8
   46: call kfunc bpf_list_back
   47: r1 = r0
   48: if r1 == 0x0 goto +0x2
   49: r1 -= 0x8
   50: goto +0x2
   51: r2 = 0x0
   52: r1 = r2
   53: if r1 != 0x0 goto +0x3
   54: r0 = r8
   55: *(u64 *)(r10 - 0x20) = r0
   56: goto +0x3
   57: r1 = *(u64 *)(r1 + 0x0)
   58: r0 = r1
   59: *(u64 *)(r10 - 0x20) = r0
   60: r0 = *(u64 *)(r10 - 0x10)
   61: r1 = r0
   62: r1 += 0x18
   63: call kfunc bpf_rbtree_root
   64: r1 = r0
   65: if r1 == 0x0 goto +0x3
   66: r1 -= 0x8
   67: r8 = r1
   68: goto +0x2
   69: r1 = 0x0
   70: r8 = r1
   71: if r8 != 0x0 goto +0x8
   72: r0 = r9
   73: *(u64 *)(r10 - 0x28) = r0
   74: r0 = r6
   75: *(u64 *)(r10 - 0x30) = r0
   76: r5 = *(u64 *)(r10 - 0x18)
   77: r0 = r5
   78: *(u64 *)(r10 - 0x38) = r0
   79: goto +0x2d
   80: r9 = *(u64 *)(r8 + 0x0)
   81: r0 = *(u64 *)(r10 - 0x10)
   82: r1 = r0
   83: r1 += 0x18
   84: r2 = r8
   85: r2 += 0x8
   86: call kfunc bpf_rbtree_left
   87: r1 = r0
   88: if r1 == 0x0 goto +0x2
   89: r1 -= 0x8
   90: goto +0x2
   91: r2 = 0x0
   92: r1 = r2
   93: if r1 != 0x0 goto +0x1
   94: goto +0x2
   95: r1 = *(u64 *)(r1 + 0x0)
   96: r6 = r1
   97: r0 = *(u64 *)(r10 - 0x10)
   98: r1 = r0
   99: r1 += 0x18
  100: r2 = r8
  101: r2 += 0x8
  102: call kfunc bpf_rbtree_right
  103: r1 = r0
  104: if r1 == 0x0 goto +0x2
  105: r1 -= 0x8
  106: goto +0x2
  107: r2 = 0x0
  108: r1 = r2
  109: if r1 != 0x0 goto +0x8
  110: r0 = r9
  111: *(u64 *)(r10 - 0x28) = r0
  112: r0 = r6
  113: *(u64 *)(r10 - 0x30) = r0
  114: r5 = *(u64 *)(r10 - 0x18)
  115: r0 = r5
  116: *(u64 *)(r10 - 0x38) = r0
  117: goto +0x7
  118: r1 = *(u64 *)(r1 + 0x0)
  119: r0 = r9
  120: *(u64 *)(r10 - 0x28) = r0
  121: r0 = r6
  122: *(u64 *)(r10 - 0x30) = r0
  123: r0 = r1
  124: *(u64 *)(r10 - 0x38) = r0
  125: r1 = *(u64 *)(r10 - 0x10)
  126: call 0x5e
  127: r2 = r7
  128: r1 = 0x0
  129: call LatestKfuncs.Store
  130: r1 = 0x1
  131: r2 = *(u64 *)(r10 - 0x20)
  132: call LatestKfuncs.Store
  133: r1 = 0x2
  134: r2 = *(u64 *)(r10 - 0x28)
  135: call LatestKfuncs.Store
  136: r1 = 0x3
  137: r2 = *(u64 *)(r10 - 0x30)
  138: call LatestKfuncs.Store
  139: r1 = 0x4
  140: r2 = *(u64 *)(r10 - 0x38)
  141: call LatestKfuncs.Store
  142: w0 = 0x0
  143: exit
  144: w0 = 0x0
  145: exit
        ; insn 1: MapFd states
        ; insn 12: Call LatestKfuncs.Add
        ; insn 16: Call LatestKfuncs.Add
        ; insn 20: Call LatestKfuncs.Add
        ; insn 32: Kfunc bpf_list_front
        ; insn 46: Kfunc bpf_list_back
        ; insn 63: Kfunc bpf_rbtree_root
        ; insn 86: Kfunc bpf_rbtree_left
        ; insn 102: Kfunc bpf_rbtree_right
        ; insn 129: Call LatestKfuncs.Store
        ; insn 132: Call LatestKfuncs.Store
        ; insn 135: Call LatestKfuncs.Store
        ; insn 138: Call LatestKfuncs.Store
        ; insn 141: Call LatestKfuncs.Store

LatestKfuncs.Add:  ; 43 slots, stack 0 bytes (0 spilled)
    0: r7 = r1
    1: r6 = r2
    2: r1 = 0x0
    3: r2 = 0x0
    4: call kfunc bpf_obj_new_impl
    5: r8 = r0
    6: if r8 == 0x0 goto +0x11
    7: *(u64 *)(r8 + 0x0) = r6
    8: r1 = r7
    9: call 0x5d
   10: r1 = r7
   11: r1 += 0x18
   12: r2 = func LatestKfuncs.Less@8 ll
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
   24: r1 = 0x0
   25: r2 = 0x0
   26: call kfunc bpf_obj_new_impl
   27: r8 = r0
   28: if r8 == 0x0 goto +0xc
   29: *(u64 *)(r8 + 0x0) = r6
   30: r1 = r7
   31: call 0x5d
   32: r1 = r7
   33: r1 += 0x8
   34: r2 = r8
   35: r2 += 0x8
   36: r3 = 0x0
   37: r4 = 0x0
   38: call kfunc bpf_list_push_back_impl
   39: r1 = r7
   40: call 0x5e
   41: r0 = 0x0
   42: exit
        ; insn 2: CoreTypeIdLocal Nbpf.Compiler.Fixtures.TreeItem
        ; insn 4: Kfunc bpf_obj_new_impl
        ; insn 12: Function LatestKfuncs.Less@8
        ; insn 21: Kfunc bpf_rbtree_add_impl
        ; insn 24: CoreTypeIdLocal Nbpf.Compiler.Fixtures.Item
        ; insn 26: Kfunc bpf_obj_new_impl
        ; insn 38: Kfunc bpf_list_push_back_impl

LatestKfuncs.Less@8:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 - 0x8)
    1: r2 = *(u64 *)(r2 - 0x8)
    2: w3 = 0x1
    3: if r1 < r2 goto +0x1
    4: w3 = 0x0
    5: w0 = w3
    6: exit

LatestKfuncs.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
