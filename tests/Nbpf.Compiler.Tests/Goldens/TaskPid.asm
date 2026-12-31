object Nbpf.Compiler.Fixtures.TaskPid

TaskPid.Run:  ; 392 slots, stack 200 bytes (0 spilled)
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
   25: w1 = w1
   26: r2 = global[MarkerPid] ll
   28: w2 = *(u32 *)(r2 + 0x0)
   29: if w1 == w2 goto +0x2
   30: w0 = 0x0
   31: exit
   32: call 0x23
   33: r6 = r0
   34: call 0xe
   35: r7 = r0
   36: *(u32 *)(r10 - 0xc8) = 0x0
   37: r1 = map[counts] ll
   39: r2 = r10
   40: r2 += -0xc8
   41: call 0x1
   42: r1 = r0
   43: if r1 == 0x0 goto +0x2
   44: r2 = 0x1
   45: lock *(u64 *)(r1 + 0x0) += r2
   46: r1 = r6
   47: r1 += 0xaf0
   48: r3 = r1
   49: r1 = r10
   50: r1 += -0x18
   51: r2 = 0x4
   52: call 0x71
   53: w1 = *(u32 *)(r10 - 0x18)
   54: w2 = w7
   55: if w1 != w2 goto +0x16
   56: r1 = r6
   57: r1 += 0xaf4
   58: r3 = r1
   59: r1 = r10
   60: r1 += -0x20
   61: r2 = 0x4
   62: call 0x71
   63: w1 = *(u32 *)(r10 - 0x20)
   64: r2 = r7
   65: r2 >>= 0x20
   66: w2 = w2
   67: if w1 != w2 goto +0xa
   68: *(u32 *)(r10 - 0xc8) = 0x1
   69: r1 = map[counts] ll
   71: r2 = r10
   72: r2 += -0xc8
   73: call 0x1
   74: r1 = r0
   75: if r1 == 0x0 goto +0x2
   76: r2 = 0x1
   77: lock *(u64 *)(r1 + 0x0) += r2
   78: r1 = r6
   79: r1 += 0xb30
   80: r3 = r1
   81: r1 = r10
   82: r1 += -0x28
   83: r2 = 0x8
   84: call 0x71
   85: r1 = *(u64 *)(r10 - 0x28)
   86: r1 += 0xaf0
   87: r3 = r1
   88: r1 = r10
   89: r1 += -0x30
   90: r2 = 0x4
   91: call 0x71
   92: w7 = *(u32 *)(r10 - 0x30)
   93: r1 = r6
   94: r1 += 0xaf4
   95: r3 = r1
   96: r1 = r10
   97: r1 += -0x38
   98: r2 = 0x4
   99: call 0x71
  100: w1 = *(u32 *)(r10 - 0x38)
  101: if w7 != w1 goto +0xa
  102: *(u32 *)(r10 - 0xc8) = 0x2
  103: r1 = map[counts] ll
  105: r2 = r10
  106: r2 += -0xc8
  107: call 0x1
  108: r1 = r0
  109: if r1 == 0x0 goto +0x2
  110: r2 = 0x1
  111: lock *(u64 *)(r1 + 0x0) += r2
  112: r1 = global[EnumCheck] ll
  114: w1 = *(u32 *)(r1 + 0x0)
  115: if w1 == 0x0 goto +0x14
  116: r1 = r6
  117: r1 += 0xc00
  118: r1 += 0x10
  119: r3 = r1
  120: r1 = r10
  121: r1 += -0x40
  122: r2 = 0x4
  123: call 0x71
  124: w1 = *(u32 *)(r10 - 0x40)
  125: if w1 > 0x4 goto +0xa
  126: *(u32 *)(r10 - 0xc8) = 0x4
  127: r1 = map[counts] ll
  129: r2 = r10
  130: r2 += -0xc8
  131: call 0x1
  132: r1 = r0
  133: if r1 == 0x0 goto +0x2
  134: r2 = 0x1
  135: lock *(u64 *)(r1 + 0x0) += r2
  136: r1 = r6
  137: r1 += 0xd10
  138: r1 += 0x0
  139: r3 = r1
  140: r1 = r10
  141: r1 += -0x48
  142: r2 = 0x1
  143: call 0x71
  144: w1 = *(u8 *)(r10 - 0x48)
  145: w7 = w1
  146: r1 = r6
  147: r1 += 0xd10
  148: r1 += 0x1
  149: r3 = r1
  150: r1 = r10
  151: r1 += -0x50
  152: r2 = 0x1
  153: call 0x71
  154: w1 = *(u8 *)(r10 - 0x50)
  155: w1 = w1
  156: r1 <<= 0x8
  157: r7 |= r1
  158: r1 = r6
  159: r1 += 0xd10
  160: r1 += 0x2
  161: r3 = r1
  162: r1 = r10
  163: r1 += -0x58
  164: r2 = 0x1
  165: call 0x71
  166: w1 = *(u8 *)(r10 - 0x58)
  167: w1 = w1
  168: r1 <<= 0x10
  169: r7 |= r1
  170: r1 = r6
  171: r1 += 0xd10
  172: r1 += 0x3
  173: r3 = r1
  174: r1 = r10
  175: r1 += -0x60
  176: r2 = 0x1
  177: call 0x71
  178: w1 = *(u8 *)(r10 - 0x60)
  179: w1 = w1
  180: r1 <<= 0x18
  181: r7 |= r1
  182: r1 = r6
  183: r1 += 0xd10
  184: r1 += 0x4
  185: r3 = r1
  186: r1 = r10
  187: r1 += -0x68
  188: r2 = 0x1
  189: call 0x71
  190: w1 = *(u8 *)(r10 - 0x68)
  191: w1 = w1
  192: r1 <<= 0x20
  193: r7 |= r1
  194: r1 = r6
  195: r1 += 0xd10
  196: r1 += 0x5
  197: r3 = r1
  198: r1 = r10
  199: r1 += -0x70
  200: r2 = 0x1
  201: call 0x71
  202: w1 = *(u8 *)(r10 - 0x70)
  203: w1 = w1
  204: r1 <<= 0x28
  205: r7 |= r1
  206: r1 = r6
  207: r1 += 0xd10
  208: r1 += 0x6
  209: r3 = r1
  210: r1 = r10
  211: r1 += -0x78
  212: r2 = 0x1
  213: call 0x71
  214: w1 = *(u8 *)(r10 - 0x78)
  215: w1 = w1
  216: r1 <<= 0x30
  217: r7 |= r1
  218: r1 = r6
  219: r1 += 0xd10
  220: r1 += 0x7
  221: r3 = r1
  222: r1 = r10
  223: r1 += -0x80
  224: r2 = 0x1
  225: call 0x71
  226: w1 = *(u8 *)(r10 - 0x80)
  227: w1 = w1
  228: r1 <<= 0x38
  229: r2 = r7
  230: r2 |= r1
  231: r1 = global[ExpectedComm] ll
  233: r1 = *(u64 *)(r1 + 0x0)
  234: if r2 != r1 goto +0xa
  235: *(u32 *)(r10 - 0xc8) = 0x5
  236: r1 = map[counts] ll
  238: r2 = r10
  239: r2 += -0xc8
  240: call 0x1
  241: r1 = r0
  242: if r1 == 0x0 goto +0x2
  243: r2 = 0x1
  244: lock *(u64 *)(r1 + 0x0) += r2
  245: r1 = r6
  246: r1 += 0x20
  247: r3 = r1
  248: r1 = r10
  249: r1 += -0x88
  250: r2 = 0x8
  251: call 0x71
  252: r1 = *(u64 *)(r10 - 0x88)
  253: if r1 == 0x0 goto +0x23
  254: r1 = r6
  255: r1 += 0xaa8
  256: r2 = 0x4
  257: r3 = r1
  258: r1 = r10
  259: r1 += -0x8
  260: call 0x71
  261: r1 = *(u64 *)(r10 - 0x8)
  262: r2 = 0x3c
  263: r1 <<= r2
  264: r2 = 0x3f
  265: r1 >>= r2
  266: w1 = w1
  267: if w1 != 0x0 goto +0x15
  268: r1 = r6
  269: r1 += 0xb60
  270: r1 += 0x0
  271: r1 += 0x8
  272: r3 = r1
  273: r1 = r10
  274: r1 += -0x90
  275: r2 = 0x8
  276: call 0x71
  277: r1 = *(u64 *)(r10 - 0x90)
  278: if r1 == 0x0 goto +0xa
  279: *(u32 *)(r10 - 0xc8) = 0x6
  280: r1 = map[counts] ll
  282: r2 = r10
  283: r2 += -0xc8
  284: call 0x1
  285: r1 = r0
  286: if r1 == 0x0 goto +0x2
  287: r2 = 0x1
  288: lock *(u64 *)(r1 + 0x0) += r2
  289: r1 = r6
  290: r1 += 0xaa4
  291: r2 = 0x4
  292: r3 = r1
  293: r1 = r10
  294: r1 += -0x10
  295: call 0x71
  296: r1 = *(u64 *)(r10 - 0x10)
  297: r2 = 0x3f
  298: r1 <<= r2
  299: r2 = 0x3f
  300: r1 >>= r2
  301: w1 = w1
  302: if w1 != 0x1 goto +0xa
  303: *(u32 *)(r10 - 0xc8) = 0x7
  304: r1 = map[counts] ll
  306: r2 = r10
  307: r2 += -0xc8
  308: call 0x1
  309: r1 = r0
  310: if r1 == 0x0 goto +0x2
  311: r2 = 0x1
  312: lock *(u64 *)(r1 + 0x0) += r2
  313: r1 = r6
  314: r1 += 0xa78
  315: r3 = r1
  316: r1 = r10
  317: r1 += -0x98
  318: r2 = 0x8
  319: call 0x71
  320: r7 = *(u64 *)(r10 - 0x98)
  321: if r7 == 0x0 goto +0x1d
  322: r1 = r7
  323: r1 += 0x188
  324: r3 = r1
  325: r1 = r10
  326: r1 += -0xa0
  327: r2 = 0x4
  328: call 0x71
  329: w1 = *(u32 *)(r10 - 0xa0)
  330: if w1 s<= 0x0 goto +0x14
  331: r1 = r7
  332: r1 += 0x248
  333: r3 = r1
  334: r1 = r10
  335: r1 += -0xa8
  336: r2 = 0x8
  337: call 0x71
  338: r1 = *(u64 *)(r10 - 0xa8)
  339: r2 = 0x0
  340: if r1 <= r2 goto +0xa
  341: *(u32 *)(r10 - 0xc8) = 0x8
  342: r1 = map[counts] ll
  344: r2 = r10
  345: r2 += -0xc8
  346: call 0x1
  347: r1 = r0
  348: if r1 == 0x0 goto +0x2
  349: r2 = 0x1
  350: lock *(u64 *)(r1 + 0x0) += r2
  351: r1 = r6
  352: r1 += 0x80
  353: r1 += 0x0
  354: r1 += 0x0
  355: r3 = r1
  356: r1 = r10
  357: r1 += -0xb0
  358: r2 = 0x8
  359: call 0x71
  360: r7 = *(u64 *)(r10 - 0xb0)
  361: if r7 == 0x0 goto +0x1c
  362: r1 = r6
  363: r1 += 0xb30
  364: r3 = r1
  365: r1 = r10
  366: r1 += -0xb8
  367: r2 = 0x8
  368: call 0x71
  369: r1 = *(u64 *)(r10 - 0xb8)
  370: r1 += 0x80
  371: r1 += 0x0
  372: r1 += 0x0
  373: r3 = r1
  374: r1 = r10
  375: r1 += -0xc0
  376: r2 = 0x8
  377: call 0x71
  378: r1 = *(u64 *)(r10 - 0xc0)
  379: if r7 != r1 goto +0xa
  380: *(u32 *)(r10 - 0xc8) = 0x3
  381: r1 = map[counts] ll
  383: r2 = r10
  384: r2 += -0xc8
  385: call 0x1
  386: r1 = r0
  387: if r1 == 0x0 goto +0x2
  388: r2 = 0x1
  389: lock *(u64 *)(r1 + 0x0) += r2
  390: w0 = 0x0
  391: exit
        ; insn 26: GlobalData MarkerPid
        ; insn 37: MapFd counts
        ; insn 47: CoreFieldOffset task_struct.pid
        ; insn 57: CoreFieldOffset task_struct.tgid
        ; insn 69: MapFd counts
        ; insn 79: CoreFieldOffset task_struct.group_leader
        ; insn 86: CoreFieldOffset task_struct.pid
        ; insn 94: CoreFieldOffset task_struct.tgid
        ; insn 103: MapFd counts
        ; insn 112: GlobalData EnumCheck
        ; insn 117: CoreFieldOffset task_struct.vtime
        ; insn 118: CoreFieldOffset vtime.state
        ; insn 127: MapFd counts
        ; insn 137: CoreFieldOffset task_struct.comm
        ; insn 147: CoreFieldOffset task_struct.comm
        ; insn 159: CoreFieldOffset task_struct.comm
        ; insn 171: CoreFieldOffset task_struct.comm
        ; insn 183: CoreFieldOffset task_struct.comm
        ; insn 195: CoreFieldOffset task_struct.comm
        ; insn 207: CoreFieldOffset task_struct.comm
        ; insn 219: CoreFieldOffset task_struct.comm
        ; insn 231: GlobalData ExpectedComm
        ; insn 236: MapFd counts
        ; insn 246: CoreFieldOffset task_struct.stack
        ; insn 255: CoreFieldOffset task_struct.in_execve
        ; insn 256: CoreFieldSize task_struct.in_execve
        ; insn 262: CoreFieldLShift task_struct.in_execve
        ; insn 264: CoreFieldRShift task_struct.in_execve
        ; insn 269: CoreFieldOffset task_struct.pid_links
        ; insn 271: CoreFieldOffset hlist_node.pprev
        ; insn 280: MapFd counts
        ; insn 290: CoreFieldOffset task_struct.sched_reset_on_fork
        ; insn 291: CoreFieldSize task_struct.sched_reset_on_fork
        ; insn 297: CoreFieldLShift task_struct.sched_reset_on_fork
        ; insn 299: CoreFieldRShift task_struct.sched_reset_on_fork
        ; insn 304: MapFd counts
        ; insn 314: CoreFieldOffset task_struct.mm
        ; insn 323: CoreFieldOffset mm_struct.map_count
        ; insn 332: CoreFieldOffset mm_struct.total_vm
        ; insn 342: MapFd counts
        ; insn 352: CoreFieldOffset task_struct.se
        ; insn 353: CoreFieldOffset sched_entity.load
        ; insn 354: CoreFieldOffset load_weight.weight
        ; insn 363: CoreFieldOffset task_struct.group_leader
        ; insn 370: CoreFieldOffset task_struct.se
        ; insn 371: CoreFieldOffset sched_entity.load
        ; insn 372: CoreFieldOffset load_weight.weight
        ; insn 381: MapFd counts
