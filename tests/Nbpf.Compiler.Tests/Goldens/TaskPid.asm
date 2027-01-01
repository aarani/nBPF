object Nbpf.Compiler.Fixtures.TaskPid

TaskPid.Run:  ; 341 slots, stack 200 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x18) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x30) = 0x0
    6: *(u64 *)(r10 - 0x38) = 0x0
    7: *(u64 *)(r10 - 0x40) = 0x0
    8: *(u64 *)(r10 - 0x48) = 0x0
    9: *(u64 *)(r10 - 0x50) = 0x0
   10: *(u64 *)(r10 - 0x58) = 0x0
   11: *(u64 *)(r10 - 0x60) = 0x0
   12: *(u64 *)(r10 - 0x68) = 0x0
   13: *(u64 *)(r10 - 0x70) = 0x0
   14: *(u64 *)(r10 - 0x78) = 0x0
   15: *(u64 *)(r10 - 0x80) = 0x0
   16: *(u64 *)(r10 - 0x88) = 0x0
   17: *(u64 *)(r10 - 0x90) = 0x0
   18: *(u64 *)(r10 - 0x98) = 0x0
   19: *(u64 *)(r10 - 0xa0) = 0x0
   20: *(u64 *)(r10 - 0xa8) = 0x0
   21: *(u64 *)(r10 - 0xb0) = 0x0
   22: *(u64 *)(r10 - 0xb8) = 0x0
   23: *(u64 *)(r10 - 0xc0) = 0x0
   24: r1 = *(u64 *)(r1 + 0x10)
   25: r2 = global[MarkerPid] ll
   27: w2 = *(u32 *)(r2 + 0x0)
   28: if w1 != w2 goto +0x136
   29: call 0x23
   30: r6 = r0
   31: call 0xe
   32: r7 = r0
   33: *(u32 *)(r10 - 0xc8) = 0x0
   34: r1 = map[counts] ll
   36: r2 = r10
   37: r2 += -0xc8
   38: call 0x1
   39: if r0 == 0x0 goto +0x2
   40: r1 = 0x1
   41: lock *(u64 *)(r0 + 0x0) += r1
   42: r3 = r6
   43: r3 += 0xaf0
   44: r1 = r10
   45: r1 += -0x18
   46: r2 = 0x4
   47: call 0x71
   48: w1 = *(u32 *)(r10 - 0x18)
   49: if w1 != w7 goto +0x12
   50: r3 = r6
   51: r3 += 0xaf4
   52: r1 = r10
   53: r1 += -0x20
   54: r2 = 0x4
   55: call 0x71
   56: w1 = *(u32 *)(r10 - 0x20)
   57: r7 >>= 0x20
   58: if w1 != w7 goto +0x9
   59: *(u32 *)(r10 - 0xc8) = 0x1
   60: r1 = map[counts] ll
   62: r2 = r10
   63: r2 += -0xc8
   64: call 0x1
   65: if r0 == 0x0 goto +0x2
   66: r1 = 0x1
   67: lock *(u64 *)(r0 + 0x0) += r1
   68: r3 = r6
   69: r3 += 0xb30
   70: r1 = r10
   71: r1 += -0x28
   72: r2 = 0x8
   73: call 0x71
   74: r3 = *(u64 *)(r10 - 0x28)
   75: r3 += 0xaf0
   76: r1 = r10
   77: r1 += -0x30
   78: r2 = 0x4
   79: call 0x71
   80: w7 = *(u32 *)(r10 - 0x30)
   81: r3 = r6
   82: r3 += 0xaf4
   83: r1 = r10
   84: r1 += -0x38
   85: r2 = 0x4
   86: call 0x71
   87: w1 = *(u32 *)(r10 - 0x38)
   88: if w7 != w1 goto +0x9
   89: *(u32 *)(r10 - 0xc8) = 0x2
   90: r1 = map[counts] ll
   92: r2 = r10
   93: r2 += -0xc8
   94: call 0x1
   95: if r0 == 0x0 goto +0x2
   96: r1 = 0x1
   97: lock *(u64 *)(r0 + 0x0) += r1
   98: r1 = global[EnumCheck] ll
  100: w1 = *(u32 *)(r1 + 0x0)
  101: if w1 == 0x0 goto +0x12
  102: r3 = r6
  103: r3 += 0xc00
  104: r3 += 0x10
  105: r1 = r10
  106: r1 += -0x40
  107: r2 = 0x4
  108: call 0x71
  109: w1 = *(u32 *)(r10 - 0x40)
  110: if w1 > 0x4 goto +0x9
  111: *(u32 *)(r10 - 0xc8) = 0x4
  112: r1 = map[counts] ll
  114: r2 = r10
  115: r2 += -0xc8
  116: call 0x1
  117: if r0 == 0x0 goto +0x2
  118: r1 = 0x1
  119: lock *(u64 *)(r0 + 0x0) += r1
  120: r3 = r6
  121: r3 += 0xd10
  122: r3 += 0x0
  123: r1 = r10
  124: r1 += -0x48
  125: r2 = 0x1
  126: call 0x71
  127: w7 = *(u8 *)(r10 - 0x48)
  128: r3 = r6
  129: r3 += 0xd10
  130: r3 += 0x1
  131: r1 = r10
  132: r1 += -0x50
  133: r2 = 0x1
  134: call 0x71
  135: w1 = *(u8 *)(r10 - 0x50)
  136: r1 <<= 0x8
  137: r7 |= r1
  138: r3 = r6
  139: r3 += 0xd10
  140: r3 += 0x2
  141: r1 = r10
  142: r1 += -0x58
  143: r2 = 0x1
  144: call 0x71
  145: w1 = *(u8 *)(r10 - 0x58)
  146: r1 <<= 0x10
  147: r7 |= r1
  148: r3 = r6
  149: r3 += 0xd10
  150: r3 += 0x3
  151: r1 = r10
  152: r1 += -0x60
  153: r2 = 0x1
  154: call 0x71
  155: w1 = *(u8 *)(r10 - 0x60)
  156: r1 <<= 0x18
  157: r7 |= r1
  158: r3 = r6
  159: r3 += 0xd10
  160: r3 += 0x4
  161: r1 = r10
  162: r1 += -0x68
  163: r2 = 0x1
  164: call 0x71
  165: w1 = *(u8 *)(r10 - 0x68)
  166: r1 <<= 0x20
  167: r7 |= r1
  168: r3 = r6
  169: r3 += 0xd10
  170: r3 += 0x5
  171: r1 = r10
  172: r1 += -0x70
  173: r2 = 0x1
  174: call 0x71
  175: w1 = *(u8 *)(r10 - 0x70)
  176: r1 <<= 0x28
  177: r7 |= r1
  178: r3 = r6
  179: r3 += 0xd10
  180: r3 += 0x6
  181: r1 = r10
  182: r1 += -0x78
  183: r2 = 0x1
  184: call 0x71
  185: w1 = *(u8 *)(r10 - 0x78)
  186: r1 <<= 0x30
  187: r7 |= r1
  188: r3 = r6
  189: r3 += 0xd10
  190: r3 += 0x7
  191: r1 = r10
  192: r1 += -0x80
  193: r2 = 0x1
  194: call 0x71
  195: w1 = *(u8 *)(r10 - 0x80)
  196: r1 <<= 0x38
  197: r7 |= r1
  198: r1 = global[ExpectedComm] ll
  200: r1 = *(u64 *)(r1 + 0x0)
  201: if r7 != r1 goto +0x9
  202: *(u32 *)(r10 - 0xc8) = 0x5
  203: r1 = map[counts] ll
  205: r2 = r10
  206: r2 += -0xc8
  207: call 0x1
  208: if r0 == 0x0 goto +0x2
  209: r1 = 0x1
  210: lock *(u64 *)(r0 + 0x0) += r1
  211: r3 = r6
  212: r3 += 0x20
  213: r1 = r10
  214: r1 += -0x88
  215: r2 = 0x8
  216: call 0x71
  217: r1 = *(u64 *)(r10 - 0x88)
  218: if r1 == 0x0 goto +0x1f
  219: r3 = r6
  220: r3 += 0xaa8
  221: r2 = 0x4
  222: r1 = r10
  223: r1 += -0x8
  224: call 0x71
  225: r1 = *(u64 *)(r10 - 0x8)
  226: r2 = 0x3c
  227: r1 <<= r2
  228: r2 = 0x3f
  229: r1 >>= r2
  230: if w1 != 0x0 goto +0x13
  231: r3 = r6
  232: r3 += 0xb60
  233: r3 += 0x0
  234: r3 += 0x8
  235: r1 = r10
  236: r1 += -0x90
  237: r2 = 0x8
  238: call 0x71
  239: r1 = *(u64 *)(r10 - 0x90)
  240: if r1 == 0x0 goto +0x9
  241: *(u32 *)(r10 - 0xc8) = 0x6
  242: r1 = map[counts] ll
  244: r2 = r10
  245: r2 += -0xc8
  246: call 0x1
  247: if r0 == 0x0 goto +0x2
  248: r1 = 0x1
  249: lock *(u64 *)(r0 + 0x0) += r1
  250: r3 = r6
  251: r3 += 0xaa4
  252: r2 = 0x4
  253: r1 = r10
  254: r1 += -0x10
  255: call 0x71
  256: r1 = *(u64 *)(r10 - 0x10)
  257: r2 = 0x3f
  258: r1 <<= r2
  259: r2 = 0x3f
  260: r1 >>= r2
  261: if w1 != 0x1 goto +0x9
  262: *(u32 *)(r10 - 0xc8) = 0x7
  263: r1 = map[counts] ll
  265: r2 = r10
  266: r2 += -0xc8
  267: call 0x1
  268: if r0 == 0x0 goto +0x2
  269: r1 = 0x1
  270: lock *(u64 *)(r0 + 0x0) += r1
  271: r3 = r6
  272: r3 += 0xa78
  273: r1 = r10
  274: r1 += -0x98
  275: r2 = 0x8
  276: call 0x71
  277: r7 = *(u64 *)(r10 - 0x98)
  278: if r7 == 0x0 goto +0x19
  279: r3 = r7
  280: r3 += 0x188
  281: r1 = r10
  282: r1 += -0xa0
  283: r2 = 0x4
  284: call 0x71
  285: w1 = *(u32 *)(r10 - 0xa0)
  286: if w1 s<= 0x0 goto +0x11
  287: r7 += 0x248
  288: r3 = r7
  289: r1 = r10
  290: r1 += -0xa8
  291: r2 = 0x8
  292: call 0x71
  293: r1 = *(u64 *)(r10 - 0xa8)
  294: if r1 <= 0x0 goto +0x9
  295: *(u32 *)(r10 - 0xc8) = 0x8
  296: r1 = map[counts] ll
  298: r2 = r10
  299: r2 += -0xc8
  300: call 0x1
  301: if r0 == 0x0 goto +0x2
  302: r1 = 0x1
  303: lock *(u64 *)(r0 + 0x0) += r1
  304: r3 = r6
  305: r3 += 0x80
  306: r3 += 0x0
  307: r3 += 0x0
  308: r1 = r10
  309: r1 += -0xb0
  310: r2 = 0x8
  311: call 0x71
  312: r7 = *(u64 *)(r10 - 0xb0)
  313: if r7 == 0x0 goto +0x19
  314: r6 += 0xb30
  315: r3 = r6
  316: r1 = r10
  317: r1 += -0xb8
  318: r2 = 0x8
  319: call 0x71
  320: r3 = *(u64 *)(r10 - 0xb8)
  321: r3 += 0x80
  322: r3 += 0x0
  323: r3 += 0x0
  324: r1 = r10
  325: r1 += -0xc0
  326: r2 = 0x8
  327: call 0x71
  328: r1 = *(u64 *)(r10 - 0xc0)
  329: if r7 != r1 goto +0x9
  330: *(u32 *)(r10 - 0xc8) = 0x3
  331: r1 = map[counts] ll
  333: r2 = r10
  334: r2 += -0xc8
  335: call 0x1
  336: if r0 == 0x0 goto +0x2
  337: r1 = 0x1
  338: lock *(u64 *)(r0 + 0x0) += r1
  339: w0 = 0x0
  340: exit
        ; insn 25: GlobalData MarkerPid
        ; insn 34: MapFd counts
        ; insn 43: CoreFieldOffset task_struct.pid
        ; insn 51: CoreFieldOffset task_struct.tgid
        ; insn 60: MapFd counts
        ; insn 69: CoreFieldOffset task_struct.group_leader
        ; insn 75: CoreFieldOffset task_struct.pid
        ; insn 82: CoreFieldOffset task_struct.tgid
        ; insn 90: MapFd counts
        ; insn 98: GlobalData EnumCheck
        ; insn 103: CoreFieldOffset task_struct.vtime
        ; insn 104: CoreFieldOffset vtime.state
        ; insn 112: MapFd counts
        ; insn 121: CoreFieldOffset task_struct.comm
        ; insn 129: CoreFieldOffset task_struct.comm
        ; insn 139: CoreFieldOffset task_struct.comm
        ; insn 149: CoreFieldOffset task_struct.comm
        ; insn 159: CoreFieldOffset task_struct.comm
        ; insn 169: CoreFieldOffset task_struct.comm
        ; insn 179: CoreFieldOffset task_struct.comm
        ; insn 189: CoreFieldOffset task_struct.comm
        ; insn 198: GlobalData ExpectedComm
        ; insn 203: MapFd counts
        ; insn 212: CoreFieldOffset task_struct.stack
        ; insn 220: CoreFieldOffset task_struct.in_execve
        ; insn 221: CoreFieldSize task_struct.in_execve
        ; insn 226: CoreFieldLShift task_struct.in_execve
        ; insn 228: CoreFieldRShift task_struct.in_execve
        ; insn 232: CoreFieldOffset task_struct.pid_links
        ; insn 234: CoreFieldOffset hlist_node.pprev
        ; insn 242: MapFd counts
        ; insn 251: CoreFieldOffset task_struct.sched_reset_on_fork
        ; insn 252: CoreFieldSize task_struct.sched_reset_on_fork
        ; insn 257: CoreFieldLShift task_struct.sched_reset_on_fork
        ; insn 259: CoreFieldRShift task_struct.sched_reset_on_fork
        ; insn 263: MapFd counts
        ; insn 272: CoreFieldOffset task_struct.mm
        ; insn 280: CoreFieldOffset mm_struct.map_count
        ; insn 287: CoreFieldOffset mm_struct.total_vm
        ; insn 296: MapFd counts
        ; insn 305: CoreFieldOffset task_struct.se
        ; insn 306: CoreFieldOffset sched_entity.load
        ; insn 307: CoreFieldOffset load_weight.weight
        ; insn 314: CoreFieldOffset task_struct.group_leader
        ; insn 321: CoreFieldOffset task_struct.se
        ; insn 322: CoreFieldOffset sched_entity.load
        ; insn 323: CoreFieldOffset load_weight.weight
        ; insn 331: MapFd counts
