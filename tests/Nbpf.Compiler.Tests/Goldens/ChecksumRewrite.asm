object Nbpf.Compiler.Fixtures.ChecksumRewrite

ChecksumRewrite.Nat:  ; 416 slots, stack 184 bytes (32 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x98) = 0x0
    2: r1 = map[rule] ll
    4: r2 = r10
    5: r2 += -0x98
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x98) = 0x0
    9: r1 = map[results] ll
   11: r2 = r10
   12: r2 += -0x98
   13: call 0x1
   14: r8 = r0
   15: if r7 == 0x0 goto +0x18e
   16: if r8 == 0x0 goto +0x18d
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x186
   24: w9 = *(u32 *)(r7 + 0x18)
   25: w1 = *(u8 *)(r10 - 0x8)
   26: if w1 == 0x11 goto +0x3
   27: r0 = 0x0
   28: *(u64 *)(r10 - 0xa0) = r0
   29: goto +0x2
   30: r0 = *(u64 *)(r7 + 0x0)
   31: *(u64 *)(r10 - 0xa0) = r0
   32: r5 = *(u64 *)(r10 - 0xa0)
   33: r0 = r5
   34: r0 |= 0x10
   35: *(u64 *)(r10 - 0xa8) = r0
   36: w2 = *(u8 *)(r10 - 0x7)
   37: if w2 != 0x0 goto +0x9
   38: w3 = 0x1
   39: if w1 == 0x1 goto +0x1
   40: w3 = 0x0
   41: w0 = 0x1
   42: *(u64 *)(r10 - 0xb0) = r0
   43: if w3 == 0x0 goto +0x2
   44: w0 = 0x0
   45: *(u64 *)(r10 - 0xb0) = r0
   46: goto +0x2
   47: w0 = 0x1
   48: *(u64 *)(r10 - 0xb0) = r0
   49: if w2 != 0x0 goto +0x92
   50: r1 = r9
   51: w1 &= 0x1
   52: if w1 == 0x0 goto +0x33
   53: *(u32 *)(r10 - 0x38) = 0x0
   54: w1 = *(u32 *)(r7 + 0x1c)
   55: *(u32 *)(r10 - 0x40) = w1
   56: r1 = r6
   57: r2 = 0x1a
   58: r3 = r10
   59: r3 += -0x38
   60: r4 = 0x4
   61: call 0x1a
   62: if r0 != 0x0 goto +0x15f
   63: r0 = *(u64 *)(r10 - 0xb0)
   64: if w0 == 0x0 goto +0x10
   65: r0 = r8
   66: r0 += 0x8
   67: *(u64 *)(r10 - 0xb8) = r0
   68: w2 = *(u32 *)(r10 - 0xc)
   69: w3 = *(u32 *)(r10 - 0x38)
   70: w4 = *(u32 *)(r10 - 0x40)
   71: r0 = *(u64 *)(r10 - 0xa8)
   72: r1 = r0
   73: r1 |= 0x4
   74: r5 = r1
   75: r1 = r6
   76: call 0xb
   77: r1 = r0
   78: r2 = r1
   79: r1 = *(u64 *)(r10 - 0xb8)
   80: call ChecksumRewrite.Keep
   81: w3 = *(u32 *)(r10 - 0x38)
   82: w4 = *(u32 *)(r10 - 0x40)
   83: r1 = r6
   84: r2 = 0x18
   85: r5 = 0x4
   86: call 0xa
   87: r1 = r8
   88: r2 = r0
   89: call ChecksumRewrite.Keep
   90: r0 = r8
   91: r0 += 0x18
   92: *(u64 *)(r10 - 0xb8) = r0
   93: r1 = r6
   94: r2 = 0x1a
   95: r3 = r10
   96: r3 += -0x40
   97: r4 = 0x4
   98: r5 = 0x0
   99: call 0x9
  100: r1 = r0
  101: r2 = r1
  102: r1 = *(u64 *)(r10 - 0xb8)
  103: call ChecksumRewrite.Keep
  104: r1 = r9
  105: w1 &= 0x2
  106: if w1 == 0x0 goto +0x33
  107: *(u32 *)(r10 - 0x48) = 0x0
  108: w1 = *(u32 *)(r7 + 0x20)
  109: *(u32 *)(r10 - 0x50) = w1
  110: r1 = r6
  111: r2 = 0x1e
  112: r3 = r10
  113: r3 += -0x48
  114: r4 = 0x4
  115: call 0x1a
  116: if r0 != 0x0 goto +0x129
  117: r0 = *(u64 *)(r10 - 0xb0)
  118: if w0 == 0x0 goto +0x10
  119: r0 = r8
  120: r0 += 0x8
  121: *(u64 *)(r10 - 0xb0) = r0
  122: w2 = *(u32 *)(r10 - 0xc)
  123: w3 = *(u32 *)(r10 - 0x48)
  124: w4 = *(u32 *)(r10 - 0x50)
  125: r0 = *(u64 *)(r10 - 0xa8)
  126: r0 |= 0x4
  127: *(u64 *)(r10 - 0xa8) = r0
  128: r1 = r6
  129: r5 = *(u64 *)(r10 - 0xa8)
  130: call 0xb
  131: r1 = r0
  132: r2 = r1
  133: r1 = *(u64 *)(r10 - 0xb0)
  134: call ChecksumRewrite.Keep
  135: w3 = *(u32 *)(r10 - 0x48)
  136: w4 = *(u32 *)(r10 - 0x50)
  137: r1 = r6
  138: r2 = 0x18
  139: r5 = 0x4
  140: call 0xa
  141: r1 = r8
  142: r2 = r0
  143: call ChecksumRewrite.Keep
  144: r0 = r8
  145: r0 += 0x18
  146: *(u64 *)(r10 - 0xb0) = r0
  147: r1 = r6
  148: r2 = 0x1e
  149: r3 = r10
  150: r3 += -0x50
  151: r4 = 0x4
  152: r5 = 0x0
  153: call 0x9
  154: r1 = r0
  155: r2 = r1
  156: r1 = *(u64 *)(r10 - 0xb0)
  157: call ChecksumRewrite.Keep
  158: r1 = r9
  159: w1 &= 0x20
  160: if w1 == 0x0 goto +0x79
  161: *(u16 *)(r10 - 0x58) = 0x0
  162: r1 = r6
  163: r2 = 0x16
  164: r3 = r10
  165: r3 += -0x58
  166: r4 = 0x2
  167: call 0x1a
  168: if r0 != 0x0 goto +0xf5
  169: w3 = *(u16 *)(r10 - 0x58)
  170: r4 = r3
  171: w4 -= 0x1
  172: *(u16 *)(r10 - 0x60) = w4
  173: w4 &= 0xffff
  174: r1 = r6
  175: r2 = 0x18
  176: r5 = 0x2
  177: call 0xa
  178: r1 = r8
  179: r2 = r0
  180: call ChecksumRewrite.Keep
  181: r0 = r8
  182: r0 += 0x18
  183: *(u64 *)(r10 - 0xb0) = r0
  184: r1 = r6
  185: r2 = 0x16
  186: r3 = r10
  187: r3 += -0x60
  188: r4 = 0x2
  189: r5 = 0x0
  190: call 0x9
  191: r1 = r0
  192: r2 = r1
  193: r1 = *(u64 *)(r10 - 0xb0)
  194: call ChecksumRewrite.Keep
  195: goto +0x56
  196: r1 = r9
  197: w1 &= 0x1
  198: if w1 == 0x0 goto +0x28
  199: *(u64 *)(r10 - 0x20) = 0x0
  200: *(u64 *)(r10 - 0x18) = 0x0
  201: r0 = r7
  202: r0 += 0x24
  203: *(u64 *)(r10 - 0xb0) = r0
  204: r1 = r6
  205: r2 = 0x16
  206: r3 = r10
  207: r3 += -0x20
  208: r4 = 0x10
  209: call 0x1a
  210: if r0 != 0x0 goto +0xcb
  211: r0 = r8
  212: r0 += 0x8
  213: *(u64 *)(r10 - 0xb8) = r0
  214: w2 = *(u32 *)(r10 - 0xc)
  215: r1 = r6
  216: r3 = r10
  217: r3 += -0x20
  218: r4 = *(u64 *)(r10 - 0xb0)
  219: r5 = *(u64 *)(r10 - 0xa8)
  220: call ChecksumRewrite.Words
  221: r1 = r0
  222: r2 = r1
  223: r1 = *(u64 *)(r10 - 0xb8)
  224: call ChecksumRewrite.Keep
  225: r0 = r8
  226: r0 += 0x18
  227: *(u64 *)(r10 - 0xb8) = r0
  228: r1 = *(u64 *)(r7 + 0x10)
  229: r5 = r1
  230: r1 = r6
  231: r2 = 0x16
  232: r3 = *(u64 *)(r10 - 0xb0)
  233: r4 = 0x10
  234: call 0x9
  235: r1 = r0
  236: r2 = r1
  237: r1 = *(u64 *)(r10 - 0xb8)
  238: call ChecksumRewrite.Keep
  239: r1 = r9
  240: w1 &= 0x2
  241: if w1 == 0x0 goto +0x28
  242: *(u64 *)(r10 - 0x30) = 0x0
  243: *(u64 *)(r10 - 0x28) = 0x0
  244: r0 = r7
  245: r0 += 0x34
  246: *(u64 *)(r10 - 0xb0) = r0
  247: r1 = r6
  248: r2 = 0x26
  249: r3 = r10
  250: r3 += -0x30
  251: r4 = 0x10
  252: call 0x1a
  253: if r0 != 0x0 goto +0xa0
  254: r0 = r8
  255: r0 += 0x8
  256: *(u64 *)(r10 - 0xb8) = r0
  257: w2 = *(u32 *)(r10 - 0xc)
  258: r1 = r6
  259: r3 = r10
  260: r3 += -0x30
  261: r4 = *(u64 *)(r10 - 0xb0)
  262: r5 = *(u64 *)(r10 - 0xa8)
  263: call ChecksumRewrite.Words
  264: r1 = r0
  265: r2 = r1
  266: r1 = *(u64 *)(r10 - 0xb8)
  267: call ChecksumRewrite.Keep
  268: r0 = r8
  269: r0 += 0x18
  270: *(u64 *)(r10 - 0xa8) = r0
  271: r1 = *(u64 *)(r7 + 0x10)
  272: r5 = r1
  273: r1 = r6
  274: r2 = 0x26
  275: r3 = *(u64 *)(r10 - 0xb0)
  276: r4 = 0x10
  277: call 0x9
  278: r1 = r0
  279: r2 = r1
  280: r1 = *(u64 *)(r10 - 0xa8)
  281: call ChecksumRewrite.Keep
  282: w1 = *(u8 *)(r10 - 0x8)
  283: if w1 == 0x6 goto +0x1
  284: if w1 != 0x11 goto +0x2b
  285: r1 = r9
  286: w1 &= 0x4
  287: if w1 == 0x0 goto +0x28
  288: *(u16 *)(r10 - 0x68) = 0x0
  289: w1 = *(u16 *)(r7 + 0x44)
  290: *(u16 *)(r10 - 0x70) = w1
  291: w2 = *(u32 *)(r10 - 0x10)
  292: r1 = r6
  293: r3 = r10
  294: r3 += -0x68
  295: r4 = 0x2
  296: call 0x1a
  297: if r0 != 0x0 goto +0x74
  298: r0 = r8
  299: r0 += 0x10
  300: *(u64 *)(r10 - 0xa8) = r0
  301: w2 = *(u32 *)(r10 - 0xc)
  302: w3 = *(u16 *)(r10 - 0x68)
  303: w4 = *(u16 *)(r10 - 0x70)
  304: r0 = *(u64 *)(r10 - 0xa0)
  305: r1 = r0
  306: r1 |= 0x2
  307: r5 = r1
  308: r1 = r6
  309: call 0xb
  310: r1 = r0
  311: r2 = r1
  312: r1 = *(u64 *)(r10 - 0xa8)
  313: call ChecksumRewrite.Keep
  314: r0 = r8
  315: r0 += 0x18
  316: *(u64 *)(r10 - 0xa8) = r0
  317: w2 = *(u32 *)(r10 - 0x10)
  318: r1 = r6
  319: r3 = r10
  320: r3 += -0x70
  321: r4 = 0x2
  322: r5 = 0x0
  323: call 0x9
  324: r1 = r0
  325: r2 = r1
  326: r1 = *(u64 *)(r10 - 0xa8)
  327: call ChecksumRewrite.Keep
  328: w1 = *(u8 *)(r10 - 0x8)
  329: if w1 == 0x6 goto +0x1
  330: if w1 != 0x11 goto +0x2d
  331: r1 = r9
  332: w1 &= 0x8
  333: if w1 == 0x0 goto +0x2a
  334: *(u16 *)(r10 - 0x78) = 0x0
  335: w1 = *(u16 *)(r7 + 0x46)
  336: *(u16 *)(r10 - 0x80) = w1
  337: w2 = *(u32 *)(r10 - 0x10)
  338: w2 += 0x2
  339: r1 = r6
  340: r3 = r10
  341: r3 += -0x78
  342: r4 = 0x2
  343: call 0x1a
  344: if r0 != 0x0 goto +0x45
  345: r0 = r8
  346: r0 += 0x10
  347: *(u64 *)(r10 - 0xa8) = r0
  348: w2 = *(u32 *)(r10 - 0xc)
  349: w3 = *(u16 *)(r10 - 0x78)
  350: w4 = *(u16 *)(r10 - 0x80)
  351: r0 = *(u64 *)(r10 - 0xa0)
  352: r0 |= 0x2
  353: *(u64 *)(r10 - 0xa0) = r0
  354: r1 = r6
  355: r5 = *(u64 *)(r10 - 0xa0)
  356: call 0xb
  357: r1 = r0
  358: r2 = r1
  359: r1 = *(u64 *)(r10 - 0xa8)
  360: call ChecksumRewrite.Keep
  361: r0 = r8
  362: r0 += 0x18
  363: *(u64 *)(r10 - 0xa0) = r0
  364: w2 = *(u32 *)(r10 - 0x10)
  365: w2 += 0x2
  366: r1 = r6
  367: r3 = r10
  368: r3 += -0x80
  369: r4 = 0x2
  370: r5 = 0x0
  371: call 0x9
  372: r1 = r0
  373: r2 = r1
  374: r1 = *(u64 *)(r10 - 0xa0)
  375: call ChecksumRewrite.Keep
  376: w1 = *(u8 *)(r10 - 0x6)
  377: if w1 == 0x0 goto +0x24
  378: w9 &= 0x10
  379: if w9 == 0x0 goto +0x22
  380: *(u16 *)(r10 - 0x88) = 0x0
  381: w1 = *(u16 *)(r7 + 0x48)
  382: *(u16 *)(r10 - 0x90) = w1
  383: w2 = *(u32 *)(r10 - 0x10)
  384: w2 += 0x4
  385: r1 = r6
  386: r3 = r10
  387: r3 += -0x88
  388: r4 = 0x2
  389: call 0x1a
  390: if r0 != 0x0 goto +0x17
  391: r7 = r8
  392: r7 += 0x10
  393: w2 = *(u32 *)(r10 - 0xc)
  394: w3 = *(u16 *)(r10 - 0x88)
  395: w4 = *(u16 *)(r10 - 0x90)
  396: r1 = r6
  397: r5 = 0x2
  398: call 0xb
  399: r1 = r7
  400: r2 = r0
  401: call ChecksumRewrite.Keep
  402: r8 += 0x18
  403: w2 = *(u32 *)(r10 - 0x10)
  404: w2 += 0x4
  405: r1 = r6
  406: r3 = r10
  407: r3 += -0x90
  408: r4 = 0x2
  409: r5 = 0x0
  410: call 0x9
  411: r1 = r8
  412: r2 = r0
  413: call ChecksumRewrite.Keep
  414: w0 = 0x0
  415: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 80: Call ChecksumRewrite.Keep
        ; insn 89: Call ChecksumRewrite.Keep
        ; insn 103: Call ChecksumRewrite.Keep
        ; insn 134: Call ChecksumRewrite.Keep
        ; insn 143: Call ChecksumRewrite.Keep
        ; insn 157: Call ChecksumRewrite.Keep
        ; insn 180: Call ChecksumRewrite.Keep
        ; insn 194: Call ChecksumRewrite.Keep
        ; insn 220: Call ChecksumRewrite.Words
        ; insn 224: Call ChecksumRewrite.Keep
        ; insn 238: Call ChecksumRewrite.Keep
        ; insn 263: Call ChecksumRewrite.Words
        ; insn 267: Call ChecksumRewrite.Keep
        ; insn 281: Call ChecksumRewrite.Keep
        ; insn 313: Call ChecksumRewrite.Keep
        ; insn 327: Call ChecksumRewrite.Keep
        ; insn 360: Call ChecksumRewrite.Keep
        ; insn 375: Call ChecksumRewrite.Keep
        ; insn 401: Call ChecksumRewrite.Keep
        ; insn 413: Call ChecksumRewrite.Keep

ChecksumRewrite.NatByDiff:  ; 412 slots, stack 168 bytes (48 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x78) = 0x0
    2: r1 = map[rule] ll
    4: r2 = r10
    5: r2 += -0x78
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0x78) = 0x0
    9: r1 = map[results] ll
   11: r2 = r10
   12: r2 += -0x78
   13: call 0x1
   14: r8 = r0
   15: if r7 == 0x0 goto +0x18a
   16: if r8 == 0x0 goto +0x189
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x182
   24: w0 = *(u32 *)(r7 + 0x18)
   25: *(u64 *)(r10 - 0x80) = r0
   26: w1 = *(u8 *)(r10 - 0x8)
   27: if w1 == 0x11 goto +0x3
   28: r0 = 0x0
   29: *(u64 *)(r10 - 0x88) = r0
   30: goto +0x2
   31: r0 = *(u64 *)(r7 + 0x0)
   32: *(u64 *)(r10 - 0x88) = r0
   33: r5 = *(u64 *)(r10 - 0x88)
   34: r0 = r5
   35: r0 |= 0x10
   36: *(u64 *)(r10 - 0x90) = r0
   37: w1 = *(u8 *)(r10 - 0x7)
   38: if w1 != 0x0 goto +0x2
   39: r2 = 0x0
   40: goto +0x1
   41: r2 = *(u64 *)(r7 + 0x8)
   42: r0 = *(u64 *)(r10 - 0x90)
   43: r0 |= r2
   44: *(u64 *)(r10 - 0x90) = r0
   45: r9 = 0x0
   46: w0 = 0x0
   47: *(u64 *)(r10 - 0x98) = r0
   48: if w1 != 0x0 goto +0x9e
   49: r0 = *(u64 *)(r10 - 0x80)
   50: r1 = r0
   51: w1 &= 0x1
   52: if w1 == 0x0 goto +0x25
   53: *(u32 *)(r10 - 0x38) = 0x0
   54: w1 = *(u32 *)(r7 + 0x1c)
   55: *(u32 *)(r10 - 0x40) = w1
   56: r1 = r6
   57: r2 = 0x1a
   58: r3 = r10
   59: r3 += -0x38
   60: r4 = 0x4
   61: call 0x1a
   62: if r0 != 0x0 goto +0x15b
   63: r1 = r10
   64: r1 += -0x38
   65: r2 = 0x4
   66: r3 = r10
   67: r3 += -0x40
   68: r4 = 0x4
   69: r5 = 0x0
   70: call 0x1c
   71: r9 = r0
   72: if r9 s>= 0x0 goto +0x1
   73: *(u64 *)(r8 + 0x20) = r9
   74: w0 = 0x1
   75: *(u64 *)(r10 - 0x98) = r0
   76: r0 = r8
   77: r0 += 0x18
   78: *(u64 *)(r10 - 0xa0) = r0
   79: r1 = r6
   80: r2 = 0x1a
   81: r3 = r10
   82: r3 += -0x40
   83: r4 = 0x4
   84: r5 = 0x0
   85: call 0x9
   86: r1 = r0
   87: r2 = r1
   88: r1 = *(u64 *)(r10 - 0xa0)
   89: call ChecksumRewrite.Keep
   90: r0 = *(u64 *)(r10 - 0x80)
   91: r1 = r0
   92: w1 &= 0x2
   93: if w1 == 0x0 goto +0x26
   94: *(u32 *)(r10 - 0x48) = 0x0
   95: w1 = *(u32 *)(r7 + 0x20)
   96: *(u32 *)(r10 - 0x50) = w1
   97: r1 = r6
   98: r2 = 0x1e
   99: r3 = r10
  100: r3 += -0x48
  101: r4 = 0x4
  102: call 0x1a
  103: if r0 != 0x0 goto +0x132
  104: w1 = w9
  105: r5 = r1
  106: r1 = r10
  107: r1 += -0x48
  108: r2 = 0x4
  109: r3 = r10
  110: r3 += -0x50
  111: r4 = 0x4
  112: call 0x1c
  113: r9 = r0
  114: if r9 s>= 0x0 goto +0x1
  115: *(u64 *)(r8 + 0x20) = r9
  116: w0 = 0x1
  117: *(u64 *)(r10 - 0x98) = r0
  118: r0 = r8
  119: r0 += 0x18
  120: *(u64 *)(r10 - 0xa0) = r0
  121: r1 = r6
  122: r2 = 0x1e
  123: r3 = r10
  124: r3 += -0x50
  125: r4 = 0x4
  126: r5 = 0x0
  127: call 0x9
  128: r1 = r0
  129: r2 = r1
  130: r1 = *(u64 *)(r10 - 0xa0)
  131: call ChecksumRewrite.Keep
  132: r0 = *(u64 *)(r10 - 0x98)
  133: if w0 == 0x0 goto +0x18
  134: w1 = *(u8 *)(r10 - 0x8)
  135: if w1 == 0x1 goto +0xd
  136: r0 = r8
  137: r0 += 0x8
  138: *(u64 *)(r10 - 0xa0) = r0
  139: w2 = *(u32 *)(r10 - 0xc)
  140: r1 = r6
  141: r4 = r9
  142: r3 = 0x0
  143: r5 = *(u64 *)(r10 - 0x90)
  144: call 0xb
  145: r1 = r0
  146: r2 = r1
  147: r1 = *(u64 *)(r10 - 0xa0)
  148: call ChecksumRewrite.Keep
  149: r1 = r6
  150: r4 = r9
  151: r2 = 0x18
  152: r3 = 0x0
  153: r5 = 0x0
  154: call 0xa
  155: r1 = r8
  156: r2 = r0
  157: call ChecksumRewrite.Keep
  158: r0 = *(u64 *)(r10 - 0x80)
  159: r1 = r0
  160: w1 &= 0x20
  161: if w1 == 0x0 goto +0x91
  162: *(u32 *)(r10 - 0x58) = 0x0
  163: r1 = r6
  164: r2 = 0x14
  165: r3 = r10
  166: r3 += -0x58
  167: r4 = 0x4
  168: call 0x1a
  169: if r0 != 0x0 goto +0xf0
  170: w1 = *(u32 *)(r10 - 0x58)
  171: w1 -= 0x10000
  172: *(u32 *)(r10 - 0x60) = w1
  173: r1 = r10
  174: r1 += -0x58
  175: r2 = 0x4
  176: r3 = r10
  177: r3 += -0x60
  178: r4 = 0x4
  179: r5 = 0x0
  180: call 0x1c
  181: if r0 s>= 0x0 goto +0x1
  182: *(u64 *)(r8 + 0x20) = r0
  183: r1 = r6
  184: r4 = r0
  185: r2 = 0x18
  186: r3 = 0x0
  187: r5 = 0x0
  188: call 0xa
  189: r1 = r8
  190: r2 = r0
  191: call ChecksumRewrite.Keep
  192: r0 = r8
  193: r0 += 0x18
  194: *(u64 *)(r10 - 0xa0) = r0
  195: r1 = r6
  196: r2 = 0x14
  197: r3 = r10
  198: r3 += -0x60
  199: r4 = 0x4
  200: r5 = 0x0
  201: call 0x9
  202: r1 = r0
  203: r2 = r1
  204: r1 = *(u64 *)(r10 - 0xa0)
  205: call ChecksumRewrite.Keep
  206: goto +0x64
  207: r0 = *(u64 *)(r10 - 0x80)
  208: r1 = r0
  209: w1 &= 0x1
  210: if w1 == 0x0 goto +0x26
  211: *(u64 *)(r10 - 0x20) = 0x0
  212: *(u64 *)(r10 - 0x18) = 0x0
  213: r0 = r7
  214: r0 += 0x24
  215: *(u64 *)(r10 - 0xa0) = r0
  216: r1 = r6
  217: r2 = 0x16
  218: r3 = r10
  219: r3 += -0x20
  220: r4 = 0x10
  221: call 0x1a
  222: if r0 != 0x0 goto +0xbb
  223: r1 = r10
  224: r1 += -0x20
  225: r2 = 0x10
  226: r3 = *(u64 *)(r10 - 0xa0)
  227: r4 = 0x10
  228: r5 = 0x0
  229: call 0x1c
  230: r9 = r0
  231: if r9 s>= 0x0 goto +0x1
  232: *(u64 *)(r8 + 0x20) = r9
  233: w0 = 0x1
  234: *(u64 *)(r10 - 0x98) = r0
  235: r0 = r8
  236: r0 += 0x18
  237: *(u64 *)(r10 - 0xa8) = r0
  238: r1 = *(u64 *)(r7 + 0x10)
  239: r5 = r1
  240: r1 = r6
  241: r2 = 0x16
  242: r3 = *(u64 *)(r10 - 0xa0)
  243: r4 = 0x10
  244: call 0x9
  245: r1 = r0
  246: r2 = r1
  247: r1 = *(u64 *)(r10 - 0xa8)
  248: call ChecksumRewrite.Keep
  249: r0 = *(u64 *)(r10 - 0x80)
  250: r1 = r0
  251: w1 &= 0x2
  252: if w1 == 0x0 goto +0x27
  253: *(u64 *)(r10 - 0x30) = 0x0
  254: *(u64 *)(r10 - 0x28) = 0x0
  255: r0 = r7
  256: r0 += 0x34
  257: *(u64 *)(r10 - 0xa0) = r0
  258: r1 = r6
  259: r2 = 0x26
  260: r3 = r10
  261: r3 += -0x30
  262: r4 = 0x10
  263: call 0x1a
  264: if r0 != 0x0 goto +0x91
  265: w1 = w9
  266: r5 = r1
  267: r1 = r10
  268: r1 += -0x30
  269: r2 = 0x10
  270: r3 = *(u64 *)(r10 - 0xa0)
  271: r4 = 0x10
  272: call 0x1c
  273: r9 = r0
  274: if r9 s>= 0x0 goto +0x1
  275: *(u64 *)(r8 + 0x20) = r9
  276: w0 = 0x1
  277: *(u64 *)(r10 - 0x98) = r0
  278: r0 = r8
  279: r0 += 0x18
  280: *(u64 *)(r10 - 0xa8) = r0
  281: r1 = *(u64 *)(r7 + 0x10)
  282: r5 = r1
  283: r1 = r6
  284: r2 = 0x26
  285: r3 = *(u64 *)(r10 - 0xa0)
  286: r4 = 0x10
  287: call 0x9
  288: r1 = r0
  289: r2 = r1
  290: r1 = *(u64 *)(r10 - 0xa8)
  291: call ChecksumRewrite.Keep
  292: r0 = *(u64 *)(r10 - 0x98)
  293: if w0 == 0x0 goto +0xd
  294: r0 = r8
  295: r0 += 0x8
  296: *(u64 *)(r10 - 0x98) = r0
  297: w2 = *(u32 *)(r10 - 0xc)
  298: r1 = r6
  299: r4 = r9
  300: r3 = 0x0
  301: r5 = *(u64 *)(r10 - 0x90)
  302: call 0xb
  303: r1 = r0
  304: r2 = r1
  305: r1 = *(u64 *)(r10 - 0x98)
  306: call ChecksumRewrite.Keep
  307: w1 = *(u8 *)(r10 - 0x8)
  308: if w1 == 0x6 goto +0x4
  309: if w1 == 0x11 goto +0x3
  310: w0 = 0x0
  311: *(u64 *)(r10 - 0x90) = r0
  312: goto +0x8
  313: r0 = *(u64 *)(r10 - 0x80)
  314: r1 = r0
  315: w1 &= 0xc
  316: w0 = 0x1
  317: *(u64 *)(r10 - 0x90) = r0
  318: if w1 > 0x0 goto +0x2
  319: w0 = 0x0
  320: *(u64 *)(r10 - 0x90) = r0
  321: w1 = *(u8 *)(r10 - 0x6)
  322: if w1 != 0x0 goto +0x2
  323: w9 = 0x0
  324: goto +0x6
  325: r0 = *(u64 *)(r10 - 0x80)
  326: r1 = r0
  327: w1 &= 0x10
  328: w9 = 0x1
  329: if w1 > 0x0 goto +0x1
  330: w9 = 0x0
  331: r0 = *(u64 *)(r10 - 0x90)
  332: r1 = r0
  333: w1 |= w9
  334: if w1 == 0x0 goto +0x4b
  335: if w9 != 0x0 goto +0x3
  336: w0 = *(u32 *)(r10 - 0x10)
  337: *(u64 *)(r10 - 0x98) = r0
  338: goto +0x3
  339: w0 = *(u32 *)(r10 - 0x10)
  340: w0 += 0x4
  341: *(u64 *)(r10 - 0x98) = r0
  342: *(u32 *)(r10 - 0x68) = 0x0
  343: r1 = r6
  344: r2 = *(u64 *)(r10 - 0x98)
  345: r3 = r10
  346: r3 += -0x68
  347: r4 = 0x4
  348: call 0x1a
  349: if r0 != 0x0 goto +0x3c
  350: w1 = *(u32 *)(r10 - 0x68)
  351: *(u32 *)(r10 - 0x70) = w1
  352: if w9 == 0x0 goto +0x4
  353: w1 &= -0x10000
  354: w2 = *(u16 *)(r7 + 0x48)
  355: w1 |= w2
  356: *(u32 *)(r10 - 0x70) = w1
  357: r0 = *(u64 *)(r10 - 0x90)
  358: if w0 == 0x0 goto +0x8
  359: r0 = *(u64 *)(r10 - 0x80)
  360: r2 = r0
  361: w2 &= 0x4
  362: if w2 == 0x0 goto +0x4
  363: w1 &= -0x10000
  364: w2 = *(u16 *)(r7 + 0x44)
  365: w1 |= w2
  366: *(u32 *)(r10 - 0x70) = w1
  367: r0 = *(u64 *)(r10 - 0x90)
  368: if w0 == 0x0 goto +0x8
  369: r0 = *(u64 *)(r10 - 0x80)
  370: w0 &= 0x8
  371: if w0 == 0x0 goto +0x5
  372: w1 &= 0xffff
  373: w2 = *(u16 *)(r7 + 0x46)
  374: w2 <<= 0x10
  375: w1 |= w2
  376: *(u32 *)(r10 - 0x70) = w1
  377: r1 = r10
  378: r1 += -0x68
  379: r2 = 0x4
  380: r3 = r10
  381: r3 += -0x70
  382: r4 = 0x4
  383: r5 = 0x0
  384: call 0x1c
  385: r3 = r0
  386: if r3 s>= 0x0 goto +0x1
  387: *(u64 *)(r8 + 0x20) = r3
  388: r7 = r8
  389: r7 += 0x10
  390: w2 = *(u32 *)(r10 - 0xc)
  391: r1 = r6
  392: r4 = r3
  393: r3 = 0x0
  394: r5 = *(u64 *)(r10 - 0x88)
  395: call 0xb
  396: r1 = r7
  397: r2 = r0
  398: call ChecksumRewrite.Keep
  399: r8 += 0x18
  400: r1 = r6
  401: r2 = *(u64 *)(r10 - 0x98)
  402: r3 = r10
  403: r3 += -0x70
  404: r4 = 0x4
  405: r5 = 0x0
  406: call 0x9
  407: r1 = r8
  408: r2 = r0
  409: call ChecksumRewrite.Keep
  410: w0 = 0x0
  411: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 89: Call ChecksumRewrite.Keep
        ; insn 131: Call ChecksumRewrite.Keep
        ; insn 148: Call ChecksumRewrite.Keep
        ; insn 157: Call ChecksumRewrite.Keep
        ; insn 191: Call ChecksumRewrite.Keep
        ; insn 205: Call ChecksumRewrite.Keep
        ; insn 248: Call ChecksumRewrite.Keep
        ; insn 291: Call ChecksumRewrite.Keep
        ; insn 306: Call ChecksumRewrite.Keep
        ; insn 398: Call ChecksumRewrite.Keep
        ; insn 409: Call ChecksumRewrite.Keep

ChecksumRewrite.Errors:  ; 111 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = r6
    2: r2 = 0x18
    3: r3 = 0x1
    4: r4 = 0x2
    5: r5 = 0x3
    6: call 0xa
    7: r2 = r0
    8: r1 = 0x0
    9: call ChecksumRewrite.Note
   10: r1 = r6
   11: r2 = 0x18
   12: r3 = 0x1
   13: r4 = 0x2
   14: r5 = 0x0
   15: call 0xa
   16: r2 = r0
   17: r1 = 0x1
   18: call ChecksumRewrite.Note
   19: r1 = r6
   20: r2 = 0x19
   21: r3 = 0x1
   22: r4 = 0x2
   23: r5 = 0x2
   24: call 0xa
   25: r2 = r0
   26: r1 = 0x2
   27: call ChecksumRewrite.Note
   28: r1 = r6
   29: r2 = 0x7d0
   30: r3 = 0x1
   31: r4 = 0x2
   32: r5 = 0x2
   33: call 0xa
   34: r2 = r0
   35: r1 = 0x3
   36: call ChecksumRewrite.Note
   37: r1 = r6
   38: r2 = 0x10000
   39: r3 = 0x1
   40: r4 = 0x2
   41: r5 = 0x2
   42: call 0xa
   43: r2 = r0
   44: r1 = 0x4
   45: call ChecksumRewrite.Note
   46: r1 = r6
   47: r2 = 0x18
   48: r3 = 0x1
   49: r4 = 0x2
   50: r5 = 0x12
   51: call 0xa
   52: r2 = r0
   53: r1 = 0x5
   54: call ChecksumRewrite.Note
   55: r1 = r6
   56: r2 = 0x32
   57: r3 = 0x1
   58: r4 = 0x2
   59: r5 = 0x3
   60: call 0xb
   61: r2 = r0
   62: r1 = 0x6
   63: call ChecksumRewrite.Note
   64: r1 = r6
   65: r2 = 0x32
   66: r3 = 0x1
   67: r4 = 0x2
   68: r5 = 0x0
   69: call 0xb
   70: r2 = r0
   71: r1 = 0x7
   72: call ChecksumRewrite.Note
   73: r1 = r6
   74: r2 = 0x33
   75: r3 = 0x1
   76: r4 = 0x2
   77: r5 = 0x2
   78: call 0xb
   79: r2 = r0
   80: r1 = 0x8
   81: call ChecksumRewrite.Note
   82: r1 = r6
   83: r2 = 0x7d0
   84: r3 = 0x1
   85: r4 = 0x2
   86: r5 = 0x2
   87: call 0xb
   88: r2 = r0
   89: r1 = 0x9
   90: call ChecksumRewrite.Note
   91: r1 = r6
   92: r2 = 0x10000
   93: r3 = 0x1
   94: r4 = 0x2
   95: r5 = 0x2
   96: call 0xb
   97: r2 = r0
   98: r1 = 0xa
   99: call ChecksumRewrite.Note
  100: r1 = r6
  101: r2 = 0x32
  102: r3 = 0x1
  103: r4 = 0x2
  104: r5 = 0x102
  105: call 0xb
  106: r2 = r0
  107: r1 = 0xb
  108: call ChecksumRewrite.Note
  109: w0 = 0x0
  110: exit
        ; insn 9: Call ChecksumRewrite.Note
        ; insn 18: Call ChecksumRewrite.Note
        ; insn 27: Call ChecksumRewrite.Note
        ; insn 36: Call ChecksumRewrite.Note
        ; insn 45: Call ChecksumRewrite.Note
        ; insn 54: Call ChecksumRewrite.Note
        ; insn 63: Call ChecksumRewrite.Note
        ; insn 72: Call ChecksumRewrite.Note
        ; insn 81: Call ChecksumRewrite.Note
        ; insn 90: Call ChecksumRewrite.Note
        ; insn 99: Call ChecksumRewrite.Note
        ; insn 108: Call ChecksumRewrite.Note

ChecksumRewrite.Parse:  ; 97 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: *(u16 *)(r10 - 0x8) = 0x0
    3: r1 = r6
    4: r2 = 0xc
    5: r3 = r10
    6: r3 += -0x8
    7: r4 = 0x2
    8: call 0x1a
    9: if r0 != 0x0 goto +0x55
   10: w1 = *(u16 *)(r10 - 0x8)
   11: if w1 != 0x8 goto +0x18
   12: *(u8 *)(r10 - 0x18) = 0x0
   13: *(u8 *)(r10 - 0x20) = 0x0
   14: r1 = r6
   15: r2 = 0xe
   16: r3 = r10
   17: r3 += -0x18
   18: r4 = 0x1
   19: call 0x1a
   20: if r0 != 0x0 goto +0x4a
   21: r1 = r6
   22: r2 = 0x17
   23: r3 = r10
   24: r3 += -0x20
   25: r4 = 0x1
   26: call 0x1a
   27: if r0 != 0x0 goto +0x43
   28: w8 = *(u8 *)(r10 - 0x18)
   29: w8 &= 0xf
   30: w8 *= 0x4
   31: w8 += 0xe
   32: *(u32 *)(r7 + 0x0) = w8
   33: w9 = *(u8 *)(r10 - 0x20)
   34: *(u8 *)(r7 + 0x8) = w9
   35: goto +0xf
   36: w1 = *(u16 *)(r10 - 0x8)
   37: if w1 != 0xdd86 goto +0x39
   38: *(u8 *)(r10 - 0x28) = 0x0
   39: r1 = r6
   40: r2 = 0x14
   41: r3 = r10
   42: r3 += -0x28
   43: r4 = 0x1
   44: call 0x1a
   45: if r0 != 0x0 goto +0x31
   46: w8 = 0x36
   47: *(u32 *)(r7 + 0x0) = 0x36
   48: w9 = *(u8 *)(r10 - 0x28)
   49: *(u8 *)(r7 + 0x8) = w9
   50: *(u8 *)(r7 + 0x9) = 0x1
   51: if w9 != 0x6 goto +0x4
   52: w8 += 0x10
   53: *(u32 *)(r7 + 0x4) = w8
   54: w0 = 0x1
   55: exit
   56: if w9 != 0x11 goto +0x4
   57: w8 += 0x6
   58: *(u32 *)(r7 + 0x4) = w8
   59: w0 = 0x1
   60: exit
   61: *(u8 *)(r10 - 0x10) = 0x0
   62: w2 = *(u32 *)(r7 + 0x0)
   63: r1 = r6
   64: r3 = r10
   65: r3 += -0x10
   66: r4 = 0x1
   67: call 0x1a
   68: if r0 != 0x0 goto +0x1a
   69: w1 = *(u32 *)(r7 + 0x0)
   70: w1 += 0x2
   71: *(u32 *)(r7 + 0x4) = w1
   72: w1 = *(u8 *)(r7 + 0x9)
   73: if w1 != 0x0 goto +0x8
   74: w1 = *(u8 *)(r7 + 0x8)
   75: if w1 != 0x1 goto +0x10
   76: w1 = *(u8 *)(r10 - 0x10)
   77: if w1 == 0x8 goto +0xc
   78: w0 = 0x1
   79: if w1 == 0x0 goto +0x1
   80: w0 = 0x0
   81: goto +0xb
   82: w1 = *(u8 *)(r7 + 0x8)
   83: if w1 != 0x3a goto +0x8
   84: w1 = *(u8 *)(r10 - 0x10)
   85: if w1 == 0x80 goto +0x4
   86: w0 = 0x1
   87: if w1 == 0x81 goto +0x1
   88: w0 = 0x0
   89: goto +0x3
   90: w0 = 0x1
   91: goto +0x1
   92: w0 = 0x0
   93: *(u8 *)(r7 + 0xa) = w0
   94: exit
   95: w0 = 0x0
   96: exit

ChecksumRewrite.Words:  ; 42 slots, stack 16 bytes (16 spilled)
    0: *(u64 *)(r10 - 0x8) = r1
    1: r9 = r2
    2: r6 = r3
    3: r7 = r4
    4: r8 = r5
    5: r8 |= 0x4
    6: w3 = *(u32 *)(r6 + 0x0)
    7: w4 = *(u32 *)(r7 + 0x0)
    8: r2 = r9
    9: r5 = r8
   10: call 0xb
   11: *(u64 *)(r10 - 0x10) = r0
   12: w3 = *(u32 *)(r6 + 0x4)
   13: w4 = *(u32 *)(r7 + 0x4)
   14: r2 = r9
   15: r5 = r8
   16: r1 = *(u64 *)(r10 - 0x8)
   17: call 0xb
   18: r1 = r0
   19: r0 = *(u64 *)(r10 - 0x10)
   20: r0 |= r1
   21: *(u64 *)(r10 - 0x10) = r0
   22: w3 = *(u32 *)(r6 + 0x8)
   23: w4 = *(u32 *)(r7 + 0x8)
   24: r2 = r9
   25: r5 = r8
   26: r1 = *(u64 *)(r10 - 0x8)
   27: call 0xb
   28: r1 = r0
   29: r0 = *(u64 *)(r10 - 0x10)
   30: r0 |= r1
   31: *(u64 *)(r10 - 0x10) = r0
   32: w3 = *(u32 *)(r6 + 0xc)
   33: w4 = *(u32 *)(r7 + 0xc)
   34: r2 = r9
   35: r5 = r8
   36: r1 = *(u64 *)(r10 - 0x8)
   37: call 0xb
   38: r1 = r0
   39: r0 = *(u64 *)(r10 - 0x10)
   40: r0 |= r1
   41: exit

ChecksumRewrite.Keep:  ; 6 slots, stack 0 bytes (0 spilled)
    0: r3 = *(u64 *)(r1 + 0x0)
    1: if r3 == 0x1 goto +0x1
    2: if r2 == 0x0 goto +0x1
    3: *(u64 *)(r1 + 0x0) = r2
    4: r0 = 0x0
    5: exit

ChecksumRewrite.Note:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[errors] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd errors
