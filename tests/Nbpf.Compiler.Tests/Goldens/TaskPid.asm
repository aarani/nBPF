object Nbpf.Compiler.Fixtures.TaskPid

TaskPid.Run:  ; 384 slots, stack 200 bytes (0 spilled)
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
   24: call 0x23
   25: r6 = r0
   26: call 0xe
   27: r7 = r0
   28: *(u32 *)(r10 - 0xc8) = 0x0
   29: r1 = map[counts] ll
   31: r2 = r10
   32: r2 += -0xc8
   33: call 0x1
   34: r1 = r0
   35: if r1 == 0x0 goto +0x2
   36: r2 = 0x1
   37: lock *(u64 *)(r1 + 0x0) += r2
   38: r1 = r6
   39: r1 += 0xaf0
   40: r3 = r1
   41: r1 = r10
   42: r1 += -0x18
   43: r2 = 0x4
   44: call 0x71
   45: w1 = *(u32 *)(r10 - 0x18)
   46: w2 = w7
   47: if w1 != w2 goto +0x16
   48: r1 = r6
   49: r1 += 0xaf4
   50: r3 = r1
   51: r1 = r10
   52: r1 += -0x20
   53: r2 = 0x4
   54: call 0x71
   55: w1 = *(u32 *)(r10 - 0x20)
   56: r2 = r7
   57: r2 >>= 0x20
   58: w2 = w2
   59: if w1 != w2 goto +0xa
   60: *(u32 *)(r10 - 0xc8) = 0x1
   61: r1 = map[counts] ll
   63: r2 = r10
   64: r2 += -0xc8
   65: call 0x1
   66: r1 = r0
   67: if r1 == 0x0 goto +0x2
   68: r2 = 0x1
   69: lock *(u64 *)(r1 + 0x0) += r2
   70: r1 = r6
   71: r1 += 0xb30
   72: r3 = r1
   73: r1 = r10
   74: r1 += -0x28
   75: r2 = 0x8
   76: call 0x71
   77: r1 = *(u64 *)(r10 - 0x28)
   78: r1 += 0xaf0
   79: r3 = r1
   80: r1 = r10
   81: r1 += -0x30
   82: r2 = 0x4
   83: call 0x71
   84: w7 = *(u32 *)(r10 - 0x30)
   85: r1 = r6
   86: r1 += 0xaf4
   87: r3 = r1
   88: r1 = r10
   89: r1 += -0x38
   90: r2 = 0x4
   91: call 0x71
   92: w1 = *(u32 *)(r10 - 0x38)
   93: if w7 != w1 goto +0xa
   94: *(u32 *)(r10 - 0xc8) = 0x2
   95: r1 = map[counts] ll
   97: r2 = r10
   98: r2 += -0xc8
   99: call 0x1
  100: r1 = r0
  101: if r1 == 0x0 goto +0x2
  102: r2 = 0x1
  103: lock *(u64 *)(r1 + 0x0) += r2
  104: r1 = global[EnumCheck] ll
  106: w1 = *(u32 *)(r1 + 0x0)
  107: if w1 == 0x0 goto +0x14
  108: r1 = r6
  109: r1 += 0xc00
  110: r1 += 0x10
  111: r3 = r1
  112: r1 = r10
  113: r1 += -0x40
  114: r2 = 0x4
  115: call 0x71
  116: w1 = *(u32 *)(r10 - 0x40)
  117: if w1 > 0x4 goto +0xa
  118: *(u32 *)(r10 - 0xc8) = 0x4
  119: r1 = map[counts] ll
  121: r2 = r10
  122: r2 += -0xc8
  123: call 0x1
  124: r1 = r0
  125: if r1 == 0x0 goto +0x2
  126: r2 = 0x1
  127: lock *(u64 *)(r1 + 0x0) += r2
  128: r1 = r6
  129: r1 += 0xd10
  130: r1 += 0x0
  131: r3 = r1
  132: r1 = r10
  133: r1 += -0x48
  134: r2 = 0x1
  135: call 0x71
  136: w1 = *(u8 *)(r10 - 0x48)
  137: w7 = w1
  138: r1 = r6
  139: r1 += 0xd10
  140: r1 += 0x1
  141: r3 = r1
  142: r1 = r10
  143: r1 += -0x50
  144: r2 = 0x1
  145: call 0x71
  146: w1 = *(u8 *)(r10 - 0x50)
  147: w1 = w1
  148: r1 <<= 0x8
  149: r7 |= r1
  150: r1 = r6
  151: r1 += 0xd10
  152: r1 += 0x2
  153: r3 = r1
  154: r1 = r10
  155: r1 += -0x58
  156: r2 = 0x1
  157: call 0x71
  158: w1 = *(u8 *)(r10 - 0x58)
  159: w1 = w1
  160: r1 <<= 0x10
  161: r7 |= r1
  162: r1 = r6
  163: r1 += 0xd10
  164: r1 += 0x3
  165: r3 = r1
  166: r1 = r10
  167: r1 += -0x60
  168: r2 = 0x1
  169: call 0x71
  170: w1 = *(u8 *)(r10 - 0x60)
  171: w1 = w1
  172: r1 <<= 0x18
  173: r7 |= r1
  174: r1 = r6
  175: r1 += 0xd10
  176: r1 += 0x4
  177: r3 = r1
  178: r1 = r10
  179: r1 += -0x68
  180: r2 = 0x1
  181: call 0x71
  182: w1 = *(u8 *)(r10 - 0x68)
  183: w1 = w1
  184: r1 <<= 0x20
  185: r7 |= r1
  186: r1 = r6
  187: r1 += 0xd10
  188: r1 += 0x5
  189: r3 = r1
  190: r1 = r10
  191: r1 += -0x70
  192: r2 = 0x1
  193: call 0x71
  194: w1 = *(u8 *)(r10 - 0x70)
  195: w1 = w1
  196: r1 <<= 0x28
  197: r7 |= r1
  198: r1 = r6
  199: r1 += 0xd10
  200: r1 += 0x6
  201: r3 = r1
  202: r1 = r10
  203: r1 += -0x78
  204: r2 = 0x1
  205: call 0x71
  206: w1 = *(u8 *)(r10 - 0x78)
  207: w1 = w1
  208: r1 <<= 0x30
  209: r7 |= r1
  210: r1 = r6
  211: r1 += 0xd10
  212: r1 += 0x7
  213: r3 = r1
  214: r1 = r10
  215: r1 += -0x80
  216: r2 = 0x1
  217: call 0x71
  218: w1 = *(u8 *)(r10 - 0x80)
  219: w1 = w1
  220: r1 <<= 0x38
  221: r2 = r7
  222: r2 |= r1
  223: r1 = global[ExpectedComm] ll
  225: r1 = *(u64 *)(r1 + 0x0)
  226: if r2 != r1 goto +0xa
  227: *(u32 *)(r10 - 0xc8) = 0x5
  228: r1 = map[counts] ll
  230: r2 = r10
  231: r2 += -0xc8
  232: call 0x1
  233: r1 = r0
  234: if r1 == 0x0 goto +0x2
  235: r2 = 0x1
  236: lock *(u64 *)(r1 + 0x0) += r2
  237: r1 = r6
  238: r1 += 0x20
  239: r3 = r1
  240: r1 = r10
  241: r1 += -0x88
  242: r2 = 0x8
  243: call 0x71
  244: r1 = *(u64 *)(r10 - 0x88)
  245: if r1 == 0x0 goto +0x23
  246: r1 = r6
  247: r1 += 0xaa8
  248: r2 = 0x4
  249: r3 = r1
  250: r1 = r10
  251: r1 += -0x8
  252: call 0x71
  253: r1 = *(u64 *)(r10 - 0x8)
  254: r2 = 0x3c
  255: r1 <<= r2
  256: r2 = 0x3f
  257: r1 >>= r2
  258: w1 = w1
  259: if w1 != 0x0 goto +0x15
  260: r1 = r6
  261: r1 += 0xb60
  262: r1 += 0x0
  263: r1 += 0x8
  264: r3 = r1
  265: r1 = r10
  266: r1 += -0x90
  267: r2 = 0x8
  268: call 0x71
  269: r1 = *(u64 *)(r10 - 0x90)
  270: if r1 == 0x0 goto +0xa
  271: *(u32 *)(r10 - 0xc8) = 0x6
  272: r1 = map[counts] ll
  274: r2 = r10
  275: r2 += -0xc8
  276: call 0x1
  277: r1 = r0
  278: if r1 == 0x0 goto +0x2
  279: r2 = 0x1
  280: lock *(u64 *)(r1 + 0x0) += r2
  281: r1 = r6
  282: r1 += 0xaa4
  283: r2 = 0x4
  284: r3 = r1
  285: r1 = r10
  286: r1 += -0x10
  287: call 0x71
  288: r1 = *(u64 *)(r10 - 0x10)
  289: r2 = 0x3f
  290: r1 <<= r2
  291: r2 = 0x3f
  292: r1 >>= r2
  293: w1 = w1
  294: if w1 != 0x1 goto +0xa
  295: *(u32 *)(r10 - 0xc8) = 0x7
  296: r1 = map[counts] ll
  298: r2 = r10
  299: r2 += -0xc8
  300: call 0x1
  301: r1 = r0
  302: if r1 == 0x0 goto +0x2
  303: r2 = 0x1
  304: lock *(u64 *)(r1 + 0x0) += r2
  305: r1 = r6
  306: r1 += 0xa78
  307: r3 = r1
  308: r1 = r10
  309: r1 += -0x98
  310: r2 = 0x8
  311: call 0x71
  312: r7 = *(u64 *)(r10 - 0x98)
  313: if r7 == 0x0 goto +0x1d
  314: r1 = r7
  315: r1 += 0x188
  316: r3 = r1
  317: r1 = r10
  318: r1 += -0xa0
  319: r2 = 0x4
  320: call 0x71
  321: w1 = *(u32 *)(r10 - 0xa0)
  322: if w1 s<= 0x0 goto +0x14
  323: r1 = r7
  324: r1 += 0x248
  325: r3 = r1
  326: r1 = r10
  327: r1 += -0xa8
  328: r2 = 0x8
  329: call 0x71
  330: r1 = *(u64 *)(r10 - 0xa8)
  331: r2 = 0x0
  332: if r1 <= r2 goto +0xa
  333: *(u32 *)(r10 - 0xc8) = 0x8
  334: r1 = map[counts] ll
  336: r2 = r10
  337: r2 += -0xc8
  338: call 0x1
  339: r1 = r0
  340: if r1 == 0x0 goto +0x2
  341: r2 = 0x1
  342: lock *(u64 *)(r1 + 0x0) += r2
  343: r1 = r6
  344: r1 += 0x80
  345: r1 += 0x0
  346: r1 += 0x0
  347: r3 = r1
  348: r1 = r10
  349: r1 += -0xb0
  350: r2 = 0x8
  351: call 0x71
  352: r7 = *(u64 *)(r10 - 0xb0)
  353: if r7 == 0x0 goto +0x1c
  354: r1 = r6
  355: r1 += 0xb30
  356: r3 = r1
  357: r1 = r10
  358: r1 += -0xb8
  359: r2 = 0x8
  360: call 0x71
  361: r1 = *(u64 *)(r10 - 0xb8)
  362: r1 += 0x80
  363: r1 += 0x0
  364: r1 += 0x0
  365: r3 = r1
  366: r1 = r10
  367: r1 += -0xc0
  368: r2 = 0x8
  369: call 0x71
  370: r1 = *(u64 *)(r10 - 0xc0)
  371: if r7 != r1 goto +0xa
  372: *(u32 *)(r10 - 0xc8) = 0x3
  373: r1 = map[counts] ll
  375: r2 = r10
  376: r2 += -0xc8
  377: call 0x1
  378: r1 = r0
  379: if r1 == 0x0 goto +0x2
  380: r2 = 0x1
  381: lock *(u64 *)(r1 + 0x0) += r2
  382: w0 = 0x0
  383: exit
        ; insn 29: MapFd counts
        ; insn 39: CoreFieldOffset task_struct.pid
        ; insn 49: CoreFieldOffset task_struct.tgid
        ; insn 61: MapFd counts
        ; insn 71: CoreFieldOffset task_struct.group_leader
        ; insn 78: CoreFieldOffset task_struct.pid
        ; insn 86: CoreFieldOffset task_struct.tgid
        ; insn 95: MapFd counts
        ; insn 104: GlobalData EnumCheck
        ; insn 109: CoreFieldOffset task_struct.vtime
        ; insn 110: CoreFieldOffset vtime.state
        ; insn 119: MapFd counts
        ; insn 129: CoreFieldOffset task_struct.comm
        ; insn 139: CoreFieldOffset task_struct.comm
        ; insn 151: CoreFieldOffset task_struct.comm
        ; insn 163: CoreFieldOffset task_struct.comm
        ; insn 175: CoreFieldOffset task_struct.comm
        ; insn 187: CoreFieldOffset task_struct.comm
        ; insn 199: CoreFieldOffset task_struct.comm
        ; insn 211: CoreFieldOffset task_struct.comm
        ; insn 223: GlobalData ExpectedComm
        ; insn 228: MapFd counts
        ; insn 238: CoreFieldOffset task_struct.stack
        ; insn 247: CoreFieldOffset task_struct.in_execve
        ; insn 248: CoreFieldSize task_struct.in_execve
        ; insn 254: CoreFieldLShift task_struct.in_execve
        ; insn 256: CoreFieldRShift task_struct.in_execve
        ; insn 261: CoreFieldOffset task_struct.pid_links
        ; insn 263: CoreFieldOffset hlist_node.pprev
        ; insn 272: MapFd counts
        ; insn 282: CoreFieldOffset task_struct.sched_reset_on_fork
        ; insn 283: CoreFieldSize task_struct.sched_reset_on_fork
        ; insn 289: CoreFieldLShift task_struct.sched_reset_on_fork
        ; insn 291: CoreFieldRShift task_struct.sched_reset_on_fork
        ; insn 296: MapFd counts
        ; insn 306: CoreFieldOffset task_struct.mm
        ; insn 315: CoreFieldOffset mm_struct.map_count
        ; insn 324: CoreFieldOffset mm_struct.total_vm
        ; insn 334: MapFd counts
        ; insn 344: CoreFieldOffset task_struct.se
        ; insn 345: CoreFieldOffset sched_entity.load
        ; insn 346: CoreFieldOffset load_weight.weight
        ; insn 355: CoreFieldOffset task_struct.group_leader
        ; insn 362: CoreFieldOffset task_struct.se
        ; insn 363: CoreFieldOffset sched_entity.load
        ; insn 364: CoreFieldOffset load_weight.weight
        ; insn 373: MapFd counts
