object Nbpf.Compiler.Fixtures.ChecksumRewrite

ChecksumRewrite.Nat:  ; 420 slots, stack 184 bytes (32 spilled)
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
   15: if r7 == 0x0 goto +0x192
   16: if r8 == 0x0 goto +0x191
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x18a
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
   36: w1 = *(u8 *)(r10 - 0x7)
   37: if w1 != 0x0 goto +0xa
   38: w1 = *(u8 *)(r10 - 0x8)
   39: w2 = 0x1
   40: if w1 == 0x1 goto +0x1
   41: w2 = 0x0
   42: w0 = 0x1
   43: *(u64 *)(r10 - 0xb0) = r0
   44: if w2 == 0x0 goto +0x2
   45: w0 = 0x0
   46: *(u64 *)(r10 - 0xb0) = r0
   47: goto +0x2
   48: w0 = 0x1
   49: *(u64 *)(r10 - 0xb0) = r0
   50: w1 = *(u8 *)(r10 - 0x7)
   51: if w1 != 0x0 goto +0x92
   52: r1 = r9
   53: w1 &= 0x1
   54: if w1 == 0x0 goto +0x33
   55: *(u32 *)(r10 - 0x38) = 0x0
   56: w1 = *(u32 *)(r7 + 0x1c)
   57: *(u32 *)(r10 - 0x40) = w1
   58: r1 = r6
   59: r2 = 0x1a
   60: r3 = r10
   61: r3 += -0x38
   62: r4 = 0x4
   63: call 0x1a
   64: if r0 != 0x0 goto +0x161
   65: r0 = *(u64 *)(r10 - 0xb0)
   66: if w0 == 0x0 goto +0x10
   67: r0 = r8
   68: r0 += 0x8
   69: *(u64 *)(r10 - 0xb8) = r0
   70: w2 = *(u32 *)(r10 - 0xc)
   71: w3 = *(u32 *)(r10 - 0x38)
   72: w4 = *(u32 *)(r10 - 0x40)
   73: r0 = *(u64 *)(r10 - 0xa8)
   74: r1 = r0
   75: r1 |= 0x4
   76: r5 = r1
   77: r1 = r6
   78: call 0xb
   79: r1 = r0
   80: r2 = r1
   81: r1 = *(u64 *)(r10 - 0xb8)
   82: call ChecksumRewrite.Keep
   83: w3 = *(u32 *)(r10 - 0x38)
   84: w4 = *(u32 *)(r10 - 0x40)
   85: r1 = r6
   86: r2 = 0x18
   87: r5 = 0x4
   88: call 0xa
   89: r1 = r8
   90: r2 = r0
   91: call ChecksumRewrite.Keep
   92: r0 = r8
   93: r0 += 0x18
   94: *(u64 *)(r10 - 0xb8) = r0
   95: r1 = r6
   96: r2 = 0x1a
   97: r3 = r10
   98: r3 += -0x40
   99: r4 = 0x4
  100: r5 = 0x0
  101: call 0x9
  102: r1 = r0
  103: r2 = r1
  104: r1 = *(u64 *)(r10 - 0xb8)
  105: call ChecksumRewrite.Keep
  106: r1 = r9
  107: w1 &= 0x2
  108: if w1 == 0x0 goto +0x33
  109: *(u32 *)(r10 - 0x48) = 0x0
  110: w1 = *(u32 *)(r7 + 0x20)
  111: *(u32 *)(r10 - 0x50) = w1
  112: r1 = r6
  113: r2 = 0x1e
  114: r3 = r10
  115: r3 += -0x48
  116: r4 = 0x4
  117: call 0x1a
  118: if r0 != 0x0 goto +0x12b
  119: r0 = *(u64 *)(r10 - 0xb0)
  120: if w0 == 0x0 goto +0x10
  121: r0 = r8
  122: r0 += 0x8
  123: *(u64 *)(r10 - 0xb0) = r0
  124: w2 = *(u32 *)(r10 - 0xc)
  125: w3 = *(u32 *)(r10 - 0x48)
  126: w4 = *(u32 *)(r10 - 0x50)
  127: r0 = *(u64 *)(r10 - 0xa8)
  128: r0 |= 0x4
  129: *(u64 *)(r10 - 0xa8) = r0
  130: r1 = r6
  131: r5 = *(u64 *)(r10 - 0xa8)
  132: call 0xb
  133: r1 = r0
  134: r2 = r1
  135: r1 = *(u64 *)(r10 - 0xb0)
  136: call ChecksumRewrite.Keep
  137: w3 = *(u32 *)(r10 - 0x48)
  138: w4 = *(u32 *)(r10 - 0x50)
  139: r1 = r6
  140: r2 = 0x18
  141: r5 = 0x4
  142: call 0xa
  143: r1 = r8
  144: r2 = r0
  145: call ChecksumRewrite.Keep
  146: r0 = r8
  147: r0 += 0x18
  148: *(u64 *)(r10 - 0xb0) = r0
  149: r1 = r6
  150: r2 = 0x1e
  151: r3 = r10
  152: r3 += -0x50
  153: r4 = 0x4
  154: r5 = 0x0
  155: call 0x9
  156: r1 = r0
  157: r2 = r1
  158: r1 = *(u64 *)(r10 - 0xb0)
  159: call ChecksumRewrite.Keep
  160: r1 = r9
  161: w1 &= 0x20
  162: if w1 == 0x0 goto +0x79
  163: *(u16 *)(r10 - 0x58) = 0x0
  164: r1 = r6
  165: r2 = 0x16
  166: r3 = r10
  167: r3 += -0x58
  168: r4 = 0x2
  169: call 0x1a
  170: if r0 != 0x0 goto +0xf7
  171: w1 = *(u16 *)(r10 - 0x58)
  172: w1 -= 0x1
  173: *(u16 *)(r10 - 0x60) = w1
  174: w3 = *(u16 *)(r10 - 0x58)
  175: w4 = *(u16 *)(r10 - 0x60)
  176: r1 = r6
  177: r2 = 0x18
  178: r5 = 0x2
  179: call 0xa
  180: r1 = r8
  181: r2 = r0
  182: call ChecksumRewrite.Keep
  183: r0 = r8
  184: r0 += 0x18
  185: *(u64 *)(r10 - 0xb0) = r0
  186: r1 = r6
  187: r2 = 0x16
  188: r3 = r10
  189: r3 += -0x60
  190: r4 = 0x2
  191: r5 = 0x0
  192: call 0x9
  193: r1 = r0
  194: r2 = r1
  195: r1 = *(u64 *)(r10 - 0xb0)
  196: call ChecksumRewrite.Keep
  197: goto +0x56
  198: r1 = r9
  199: w1 &= 0x1
  200: if w1 == 0x0 goto +0x28
  201: *(u64 *)(r10 - 0x20) = 0x0
  202: *(u64 *)(r10 - 0x18) = 0x0
  203: r0 = r7
  204: r0 += 0x24
  205: *(u64 *)(r10 - 0xb0) = r0
  206: r1 = r6
  207: r2 = 0x16
  208: r3 = r10
  209: r3 += -0x20
  210: r4 = 0x10
  211: call 0x1a
  212: if r0 != 0x0 goto +0xcd
  213: r0 = r8
  214: r0 += 0x8
  215: *(u64 *)(r10 - 0xb8) = r0
  216: w2 = *(u32 *)(r10 - 0xc)
  217: r1 = r6
  218: r3 = r10
  219: r3 += -0x20
  220: r4 = *(u64 *)(r10 - 0xb0)
  221: r5 = *(u64 *)(r10 - 0xa8)
  222: call ChecksumRewrite.Words
  223: r1 = r0
  224: r2 = r1
  225: r1 = *(u64 *)(r10 - 0xb8)
  226: call ChecksumRewrite.Keep
  227: r0 = r8
  228: r0 += 0x18
  229: *(u64 *)(r10 - 0xb8) = r0
  230: r1 = *(u64 *)(r7 + 0x10)
  231: r5 = r1
  232: r1 = r6
  233: r2 = 0x16
  234: r3 = *(u64 *)(r10 - 0xb0)
  235: r4 = 0x10
  236: call 0x9
  237: r1 = r0
  238: r2 = r1
  239: r1 = *(u64 *)(r10 - 0xb8)
  240: call ChecksumRewrite.Keep
  241: r1 = r9
  242: w1 &= 0x2
  243: if w1 == 0x0 goto +0x28
  244: *(u64 *)(r10 - 0x30) = 0x0
  245: *(u64 *)(r10 - 0x28) = 0x0
  246: r0 = r7
  247: r0 += 0x34
  248: *(u64 *)(r10 - 0xb0) = r0
  249: r1 = r6
  250: r2 = 0x26
  251: r3 = r10
  252: r3 += -0x30
  253: r4 = 0x10
  254: call 0x1a
  255: if r0 != 0x0 goto +0xa2
  256: r0 = r8
  257: r0 += 0x8
  258: *(u64 *)(r10 - 0xb8) = r0
  259: w2 = *(u32 *)(r10 - 0xc)
  260: r1 = r6
  261: r3 = r10
  262: r3 += -0x30
  263: r4 = *(u64 *)(r10 - 0xb0)
  264: r5 = *(u64 *)(r10 - 0xa8)
  265: call ChecksumRewrite.Words
  266: r1 = r0
  267: r2 = r1
  268: r1 = *(u64 *)(r10 - 0xb8)
  269: call ChecksumRewrite.Keep
  270: r0 = r8
  271: r0 += 0x18
  272: *(u64 *)(r10 - 0xa8) = r0
  273: r1 = *(u64 *)(r7 + 0x10)
  274: r5 = r1
  275: r1 = r6
  276: r2 = 0x26
  277: r3 = *(u64 *)(r10 - 0xb0)
  278: r4 = 0x10
  279: call 0x9
  280: r1 = r0
  281: r2 = r1
  282: r1 = *(u64 *)(r10 - 0xa8)
  283: call ChecksumRewrite.Keep
  284: w1 = *(u8 *)(r10 - 0x8)
  285: if w1 == 0x6 goto +0x2
  286: w1 = *(u8 *)(r10 - 0x8)
  287: if w1 != 0x11 goto +0x2b
  288: r1 = r9
  289: w1 &= 0x4
  290: if w1 == 0x0 goto +0x28
  291: *(u16 *)(r10 - 0x68) = 0x0
  292: w1 = *(u16 *)(r7 + 0x44)
  293: *(u16 *)(r10 - 0x70) = w1
  294: w2 = *(u32 *)(r10 - 0x10)
  295: r1 = r6
  296: r3 = r10
  297: r3 += -0x68
  298: r4 = 0x2
  299: call 0x1a
  300: if r0 != 0x0 goto +0x75
  301: r0 = r8
  302: r0 += 0x10
  303: *(u64 *)(r10 - 0xa8) = r0
  304: w2 = *(u32 *)(r10 - 0xc)
  305: w3 = *(u16 *)(r10 - 0x68)
  306: w4 = *(u16 *)(r10 - 0x70)
  307: r0 = *(u64 *)(r10 - 0xa0)
  308: r1 = r0
  309: r1 |= 0x2
  310: r5 = r1
  311: r1 = r6
  312: call 0xb
  313: r1 = r0
  314: r2 = r1
  315: r1 = *(u64 *)(r10 - 0xa8)
  316: call ChecksumRewrite.Keep
  317: r0 = r8
  318: r0 += 0x18
  319: *(u64 *)(r10 - 0xa8) = r0
  320: w2 = *(u32 *)(r10 - 0x10)
  321: r1 = r6
  322: r3 = r10
  323: r3 += -0x70
  324: r4 = 0x2
  325: r5 = 0x0
  326: call 0x9
  327: r1 = r0
  328: r2 = r1
  329: r1 = *(u64 *)(r10 - 0xa8)
  330: call ChecksumRewrite.Keep
  331: w1 = *(u8 *)(r10 - 0x8)
  332: if w1 == 0x6 goto +0x2
  333: w1 = *(u8 *)(r10 - 0x8)
  334: if w1 != 0x11 goto +0x2d
  335: r1 = r9
  336: w1 &= 0x8
  337: if w1 == 0x0 goto +0x2a
  338: *(u16 *)(r10 - 0x78) = 0x0
  339: w1 = *(u16 *)(r7 + 0x46)
  340: *(u16 *)(r10 - 0x80) = w1
  341: w2 = *(u32 *)(r10 - 0x10)
  342: w2 += 0x2
  343: r1 = r6
  344: r3 = r10
  345: r3 += -0x78
  346: r4 = 0x2
  347: call 0x1a
  348: if r0 != 0x0 goto +0x45
  349: r0 = r8
  350: r0 += 0x10
  351: *(u64 *)(r10 - 0xa8) = r0
  352: w2 = *(u32 *)(r10 - 0xc)
  353: w3 = *(u16 *)(r10 - 0x78)
  354: w4 = *(u16 *)(r10 - 0x80)
  355: r0 = *(u64 *)(r10 - 0xa0)
  356: r0 |= 0x2
  357: *(u64 *)(r10 - 0xa0) = r0
  358: r1 = r6
  359: r5 = *(u64 *)(r10 - 0xa0)
  360: call 0xb
  361: r1 = r0
  362: r2 = r1
  363: r1 = *(u64 *)(r10 - 0xa8)
  364: call ChecksumRewrite.Keep
  365: r0 = r8
  366: r0 += 0x18
  367: *(u64 *)(r10 - 0xa0) = r0
  368: w2 = *(u32 *)(r10 - 0x10)
  369: w2 += 0x2
  370: r1 = r6
  371: r3 = r10
  372: r3 += -0x80
  373: r4 = 0x2
  374: r5 = 0x0
  375: call 0x9
  376: r1 = r0
  377: r2 = r1
  378: r1 = *(u64 *)(r10 - 0xa0)
  379: call ChecksumRewrite.Keep
  380: w1 = *(u8 *)(r10 - 0x6)
  381: if w1 == 0x0 goto +0x24
  382: w9 &= 0x10
  383: if w9 == 0x0 goto +0x22
  384: *(u16 *)(r10 - 0x88) = 0x0
  385: w1 = *(u16 *)(r7 + 0x48)
  386: *(u16 *)(r10 - 0x90) = w1
  387: w2 = *(u32 *)(r10 - 0x10)
  388: w2 += 0x4
  389: r1 = r6
  390: r3 = r10
  391: r3 += -0x88
  392: r4 = 0x2
  393: call 0x1a
  394: if r0 != 0x0 goto +0x17
  395: r7 = r8
  396: r7 += 0x10
  397: w2 = *(u32 *)(r10 - 0xc)
  398: w3 = *(u16 *)(r10 - 0x88)
  399: w4 = *(u16 *)(r10 - 0x90)
  400: r1 = r6
  401: r5 = 0x2
  402: call 0xb
  403: r1 = r7
  404: r2 = r0
  405: call ChecksumRewrite.Keep
  406: r8 += 0x18
  407: w2 = *(u32 *)(r10 - 0x10)
  408: w2 += 0x4
  409: r1 = r6
  410: r3 = r10
  411: r3 += -0x90
  412: r4 = 0x2
  413: r5 = 0x0
  414: call 0x9
  415: r1 = r8
  416: r2 = r0
  417: call ChecksumRewrite.Keep
  418: w0 = 0x0
  419: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 82: Call ChecksumRewrite.Keep
        ; insn 91: Call ChecksumRewrite.Keep
        ; insn 105: Call ChecksumRewrite.Keep
        ; insn 136: Call ChecksumRewrite.Keep
        ; insn 145: Call ChecksumRewrite.Keep
        ; insn 159: Call ChecksumRewrite.Keep
        ; insn 182: Call ChecksumRewrite.Keep
        ; insn 196: Call ChecksumRewrite.Keep
        ; insn 222: Call ChecksumRewrite.Words
        ; insn 226: Call ChecksumRewrite.Keep
        ; insn 240: Call ChecksumRewrite.Keep
        ; insn 265: Call ChecksumRewrite.Words
        ; insn 269: Call ChecksumRewrite.Keep
        ; insn 283: Call ChecksumRewrite.Keep
        ; insn 316: Call ChecksumRewrite.Keep
        ; insn 330: Call ChecksumRewrite.Keep
        ; insn 364: Call ChecksumRewrite.Keep
        ; insn 379: Call ChecksumRewrite.Keep
        ; insn 405: Call ChecksumRewrite.Keep
        ; insn 417: Call ChecksumRewrite.Keep

ChecksumRewrite.NatByDiff:  ; 417 slots, stack 168 bytes (48 spilled)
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
   15: if r7 == 0x0 goto +0x18f
   16: if r8 == 0x0 goto +0x18e
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x187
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
   39: r1 = 0x0
   40: goto +0x1
   41: r1 = *(u64 *)(r7 + 0x8)
   42: r0 = *(u64 *)(r10 - 0x90)
   43: r0 |= r1
   44: *(u64 *)(r10 - 0x90) = r0
   45: r9 = 0x0
   46: w0 = 0x0
   47: *(u64 *)(r10 - 0x98) = r0
   48: w1 = *(u8 *)(r10 - 0x7)
   49: if w1 != 0x0 goto +0x9e
   50: r0 = *(u64 *)(r10 - 0x80)
   51: r1 = r0
   52: w1 &= 0x1
   53: if w1 == 0x0 goto +0x25
   54: *(u32 *)(r10 - 0x38) = 0x0
   55: w1 = *(u32 *)(r7 + 0x1c)
   56: *(u32 *)(r10 - 0x40) = w1
   57: r1 = r6
   58: r2 = 0x1a
   59: r3 = r10
   60: r3 += -0x38
   61: r4 = 0x4
   62: call 0x1a
   63: if r0 != 0x0 goto +0x15f
   64: r1 = r10
   65: r1 += -0x38
   66: r2 = 0x4
   67: r3 = r10
   68: r3 += -0x40
   69: r4 = 0x4
   70: r5 = 0x0
   71: call 0x1c
   72: r9 = r0
   73: if r9 s>= 0x0 goto +0x1
   74: *(u64 *)(r8 + 0x20) = r9
   75: w0 = 0x1
   76: *(u64 *)(r10 - 0x98) = r0
   77: r0 = r8
   78: r0 += 0x18
   79: *(u64 *)(r10 - 0xa0) = r0
   80: r1 = r6
   81: r2 = 0x1a
   82: r3 = r10
   83: r3 += -0x40
   84: r4 = 0x4
   85: r5 = 0x0
   86: call 0x9
   87: r1 = r0
   88: r2 = r1
   89: r1 = *(u64 *)(r10 - 0xa0)
   90: call ChecksumRewrite.Keep
   91: r0 = *(u64 *)(r10 - 0x80)
   92: r1 = r0
   93: w1 &= 0x2
   94: if w1 == 0x0 goto +0x26
   95: *(u32 *)(r10 - 0x48) = 0x0
   96: w1 = *(u32 *)(r7 + 0x20)
   97: *(u32 *)(r10 - 0x50) = w1
   98: r1 = r6
   99: r2 = 0x1e
  100: r3 = r10
  101: r3 += -0x48
  102: r4 = 0x4
  103: call 0x1a
  104: if r0 != 0x0 goto +0x136
  105: w1 = w9
  106: r5 = r1
  107: r1 = r10
  108: r1 += -0x48
  109: r2 = 0x4
  110: r3 = r10
  111: r3 += -0x50
  112: r4 = 0x4
  113: call 0x1c
  114: r9 = r0
  115: if r9 s>= 0x0 goto +0x1
  116: *(u64 *)(r8 + 0x20) = r9
  117: w0 = 0x1
  118: *(u64 *)(r10 - 0x98) = r0
  119: r0 = r8
  120: r0 += 0x18
  121: *(u64 *)(r10 - 0xa0) = r0
  122: r1 = r6
  123: r2 = 0x1e
  124: r3 = r10
  125: r3 += -0x50
  126: r4 = 0x4
  127: r5 = 0x0
  128: call 0x9
  129: r1 = r0
  130: r2 = r1
  131: r1 = *(u64 *)(r10 - 0xa0)
  132: call ChecksumRewrite.Keep
  133: r0 = *(u64 *)(r10 - 0x98)
  134: if w0 == 0x0 goto +0x18
  135: w1 = *(u8 *)(r10 - 0x8)
  136: if w1 == 0x1 goto +0xd
  137: r0 = r8
  138: r0 += 0x8
  139: *(u64 *)(r10 - 0xa0) = r0
  140: w2 = *(u32 *)(r10 - 0xc)
  141: r1 = r6
  142: r4 = r9
  143: r3 = 0x0
  144: r5 = *(u64 *)(r10 - 0x90)
  145: call 0xb
  146: r1 = r0
  147: r2 = r1
  148: r1 = *(u64 *)(r10 - 0xa0)
  149: call ChecksumRewrite.Keep
  150: r1 = r6
  151: r4 = r9
  152: r2 = 0x18
  153: r3 = 0x0
  154: r5 = 0x0
  155: call 0xa
  156: r1 = r8
  157: r2 = r0
  158: call ChecksumRewrite.Keep
  159: r0 = *(u64 *)(r10 - 0x80)
  160: r1 = r0
  161: w1 &= 0x20
  162: if w1 == 0x0 goto +0x91
  163: *(u32 *)(r10 - 0x58) = 0x0
  164: r1 = r6
  165: r2 = 0x14
  166: r3 = r10
  167: r3 += -0x58
  168: r4 = 0x4
  169: call 0x1a
  170: if r0 != 0x0 goto +0xf4
  171: w1 = *(u32 *)(r10 - 0x58)
  172: w1 -= 0x10000
  173: *(u32 *)(r10 - 0x60) = w1
  174: r1 = r10
  175: r1 += -0x58
  176: r2 = 0x4
  177: r3 = r10
  178: r3 += -0x60
  179: r4 = 0x4
  180: r5 = 0x0
  181: call 0x1c
  182: if r0 s>= 0x0 goto +0x1
  183: *(u64 *)(r8 + 0x20) = r0
  184: r1 = r6
  185: r4 = r0
  186: r2 = 0x18
  187: r3 = 0x0
  188: r5 = 0x0
  189: call 0xa
  190: r1 = r8
  191: r2 = r0
  192: call ChecksumRewrite.Keep
  193: r0 = r8
  194: r0 += 0x18
  195: *(u64 *)(r10 - 0xa0) = r0
  196: r1 = r6
  197: r2 = 0x14
  198: r3 = r10
  199: r3 += -0x60
  200: r4 = 0x4
  201: r5 = 0x0
  202: call 0x9
  203: r1 = r0
  204: r2 = r1
  205: r1 = *(u64 *)(r10 - 0xa0)
  206: call ChecksumRewrite.Keep
  207: goto +0x64
  208: r0 = *(u64 *)(r10 - 0x80)
  209: r1 = r0
  210: w1 &= 0x1
  211: if w1 == 0x0 goto +0x26
  212: *(u64 *)(r10 - 0x20) = 0x0
  213: *(u64 *)(r10 - 0x18) = 0x0
  214: r0 = r7
  215: r0 += 0x24
  216: *(u64 *)(r10 - 0xa0) = r0
  217: r1 = r6
  218: r2 = 0x16
  219: r3 = r10
  220: r3 += -0x20
  221: r4 = 0x10
  222: call 0x1a
  223: if r0 != 0x0 goto +0xbf
  224: r1 = r10
  225: r1 += -0x20
  226: r2 = 0x10
  227: r3 = *(u64 *)(r10 - 0xa0)
  228: r4 = 0x10
  229: r5 = 0x0
  230: call 0x1c
  231: r9 = r0
  232: if r9 s>= 0x0 goto +0x1
  233: *(u64 *)(r8 + 0x20) = r9
  234: w0 = 0x1
  235: *(u64 *)(r10 - 0x98) = r0
  236: r0 = r8
  237: r0 += 0x18
  238: *(u64 *)(r10 - 0xa8) = r0
  239: r1 = *(u64 *)(r7 + 0x10)
  240: r5 = r1
  241: r1 = r6
  242: r2 = 0x16
  243: r3 = *(u64 *)(r10 - 0xa0)
  244: r4 = 0x10
  245: call 0x9
  246: r1 = r0
  247: r2 = r1
  248: r1 = *(u64 *)(r10 - 0xa8)
  249: call ChecksumRewrite.Keep
  250: r0 = *(u64 *)(r10 - 0x80)
  251: r1 = r0
  252: w1 &= 0x2
  253: if w1 == 0x0 goto +0x27
  254: *(u64 *)(r10 - 0x30) = 0x0
  255: *(u64 *)(r10 - 0x28) = 0x0
  256: r0 = r7
  257: r0 += 0x34
  258: *(u64 *)(r10 - 0xa0) = r0
  259: r1 = r6
  260: r2 = 0x26
  261: r3 = r10
  262: r3 += -0x30
  263: r4 = 0x10
  264: call 0x1a
  265: if r0 != 0x0 goto +0x95
  266: w1 = w9
  267: r5 = r1
  268: r1 = r10
  269: r1 += -0x30
  270: r2 = 0x10
  271: r3 = *(u64 *)(r10 - 0xa0)
  272: r4 = 0x10
  273: call 0x1c
  274: r9 = r0
  275: if r9 s>= 0x0 goto +0x1
  276: *(u64 *)(r8 + 0x20) = r9
  277: w0 = 0x1
  278: *(u64 *)(r10 - 0x98) = r0
  279: r0 = r8
  280: r0 += 0x18
  281: *(u64 *)(r10 - 0xa8) = r0
  282: r1 = *(u64 *)(r7 + 0x10)
  283: r5 = r1
  284: r1 = r6
  285: r2 = 0x26
  286: r3 = *(u64 *)(r10 - 0xa0)
  287: r4 = 0x10
  288: call 0x9
  289: r1 = r0
  290: r2 = r1
  291: r1 = *(u64 *)(r10 - 0xa8)
  292: call ChecksumRewrite.Keep
  293: r0 = *(u64 *)(r10 - 0x98)
  294: if w0 == 0x0 goto +0xd
  295: r0 = r8
  296: r0 += 0x8
  297: *(u64 *)(r10 - 0x98) = r0
  298: w2 = *(u32 *)(r10 - 0xc)
  299: r1 = r6
  300: r4 = r9
  301: r3 = 0x0
  302: r5 = *(u64 *)(r10 - 0x90)
  303: call 0xb
  304: r1 = r0
  305: r2 = r1
  306: r1 = *(u64 *)(r10 - 0x98)
  307: call ChecksumRewrite.Keep
  308: w1 = *(u8 *)(r10 - 0x8)
  309: if w1 == 0x6 goto +0x5
  310: w1 = *(u8 *)(r10 - 0x8)
  311: if w1 == 0x11 goto +0x3
  312: w0 = 0x0
  313: *(u64 *)(r10 - 0x90) = r0
  314: goto +0x8
  315: r0 = *(u64 *)(r10 - 0x80)
  316: r1 = r0
  317: w1 &= 0xc
  318: w0 = 0x1
  319: *(u64 *)(r10 - 0x90) = r0
  320: if w1 > 0x0 goto +0x2
  321: w0 = 0x0
  322: *(u64 *)(r10 - 0x90) = r0
  323: w1 = *(u8 *)(r10 - 0x6)
  324: if w1 != 0x0 goto +0x2
  325: w9 = 0x0
  326: goto +0x6
  327: r0 = *(u64 *)(r10 - 0x80)
  328: r1 = r0
  329: w1 &= 0x10
  330: w9 = 0x1
  331: if w1 > 0x0 goto +0x1
  332: w9 = 0x0
  333: r0 = *(u64 *)(r10 - 0x90)
  334: r1 = r0
  335: w1 |= w9
  336: if w1 == 0x0 goto +0x4e
  337: if w9 != 0x0 goto +0x3
  338: w0 = *(u32 *)(r10 - 0x10)
  339: *(u64 *)(r10 - 0x98) = r0
  340: goto +0x3
  341: w0 = *(u32 *)(r10 - 0x10)
  342: w0 += 0x4
  343: *(u64 *)(r10 - 0x98) = r0
  344: *(u32 *)(r10 - 0x68) = 0x0
  345: r1 = r6
  346: r2 = *(u64 *)(r10 - 0x98)
  347: r3 = r10
  348: r3 += -0x68
  349: r4 = 0x4
  350: call 0x1a
  351: if r0 != 0x0 goto +0x3f
  352: w1 = *(u32 *)(r10 - 0x68)
  353: *(u32 *)(r10 - 0x70) = w1
  354: if w9 == 0x0 goto +0x5
  355: w1 = *(u32 *)(r10 - 0x70)
  356: w1 &= -0x10000
  357: w2 = *(u16 *)(r7 + 0x48)
  358: w1 |= w2
  359: *(u32 *)(r10 - 0x70) = w1
  360: r0 = *(u64 *)(r10 - 0x90)
  361: if w0 == 0x0 goto +0x9
  362: r0 = *(u64 *)(r10 - 0x80)
  363: r1 = r0
  364: w1 &= 0x4
  365: if w1 == 0x0 goto +0x5
  366: w1 = *(u32 *)(r10 - 0x70)
  367: w1 &= -0x10000
  368: w2 = *(u16 *)(r7 + 0x44)
  369: w1 |= w2
  370: *(u32 *)(r10 - 0x70) = w1
  371: r0 = *(u64 *)(r10 - 0x90)
  372: if w0 == 0x0 goto +0x9
  373: r0 = *(u64 *)(r10 - 0x80)
  374: w0 &= 0x8
  375: if w0 == 0x0 goto +0x6
  376: w1 = *(u32 *)(r10 - 0x70)
  377: w1 &= 0xffff
  378: w2 = *(u16 *)(r7 + 0x46)
  379: w2 <<= 0x10
  380: w1 |= w2
  381: *(u32 *)(r10 - 0x70) = w1
  382: r1 = r10
  383: r1 += -0x68
  384: r2 = 0x4
  385: r3 = r10
  386: r3 += -0x70
  387: r4 = 0x4
  388: r5 = 0x0
  389: call 0x1c
  390: r3 = r0
  391: if r3 s>= 0x0 goto +0x1
  392: *(u64 *)(r8 + 0x20) = r3
  393: r7 = r8
  394: r7 += 0x10
  395: w2 = *(u32 *)(r10 - 0xc)
  396: r1 = r6
  397: r4 = r3
  398: r3 = 0x0
  399: r5 = *(u64 *)(r10 - 0x88)
  400: call 0xb
  401: r1 = r7
  402: r2 = r0
  403: call ChecksumRewrite.Keep
  404: r8 += 0x18
  405: r1 = r6
  406: r2 = *(u64 *)(r10 - 0x98)
  407: r3 = r10
  408: r3 += -0x70
  409: r4 = 0x4
  410: r5 = 0x0
  411: call 0x9
  412: r1 = r8
  413: r2 = r0
  414: call ChecksumRewrite.Keep
  415: w0 = 0x0
  416: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 90: Call ChecksumRewrite.Keep
        ; insn 132: Call ChecksumRewrite.Keep
        ; insn 149: Call ChecksumRewrite.Keep
        ; insn 158: Call ChecksumRewrite.Keep
        ; insn 192: Call ChecksumRewrite.Keep
        ; insn 206: Call ChecksumRewrite.Keep
        ; insn 249: Call ChecksumRewrite.Keep
        ; insn 292: Call ChecksumRewrite.Keep
        ; insn 307: Call ChecksumRewrite.Keep
        ; insn 403: Call ChecksumRewrite.Keep
        ; insn 414: Call ChecksumRewrite.Keep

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

ChecksumRewrite.Parse:  ; 103 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: *(u16 *)(r10 - 0x8) = 0x0
    3: r1 = r6
    4: r2 = 0xc
    5: r3 = r10
    6: r3 += -0x8
    7: r4 = 0x2
    8: call 0x1a
    9: if r0 != 0x0 goto +0x5b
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
   20: if r0 != 0x0 goto +0x50
   21: r1 = r6
   22: r2 = 0x17
   23: r3 = r10
   24: r3 += -0x20
   25: r4 = 0x1
   26: call 0x1a
   27: if r0 != 0x0 goto +0x49
   28: w1 = *(u8 *)(r10 - 0x18)
   29: w1 &= 0xf
   30: w1 *= 0x4
   31: w1 += 0xe
   32: *(u32 *)(r7 + 0x0) = w1
   33: w1 = *(u8 *)(r10 - 0x20)
   34: *(u8 *)(r7 + 0x8) = w1
   35: goto +0xe
   36: w1 = *(u16 *)(r10 - 0x8)
   37: if w1 != 0xdd86 goto +0x3f
   38: *(u8 *)(r10 - 0x28) = 0x0
   39: r1 = r6
   40: r2 = 0x14
   41: r3 = r10
   42: r3 += -0x28
   43: r4 = 0x1
   44: call 0x1a
   45: if r0 != 0x0 goto +0x37
   46: *(u32 *)(r7 + 0x0) = 0x36
   47: w1 = *(u8 *)(r10 - 0x28)
   48: *(u8 *)(r7 + 0x8) = w1
   49: *(u8 *)(r7 + 0x9) = 0x1
   50: w1 = *(u8 *)(r7 + 0x8)
   51: if w1 != 0x6 goto +0x5
   52: w1 = *(u32 *)(r7 + 0x0)
   53: w1 += 0x10
   54: *(u32 *)(r7 + 0x4) = w1
   55: w0 = 0x1
   56: exit
   57: w1 = *(u8 *)(r7 + 0x8)
   58: if w1 != 0x11 goto +0x5
   59: w1 = *(u32 *)(r7 + 0x0)
   60: w1 += 0x6
   61: *(u32 *)(r7 + 0x4) = w1
   62: w0 = 0x1
   63: exit
   64: *(u8 *)(r10 - 0x10) = 0x0
   65: w2 = *(u32 *)(r7 + 0x0)
   66: r1 = r6
   67: r3 = r10
   68: r3 += -0x10
   69: r4 = 0x1
   70: call 0x1a
   71: if r0 != 0x0 goto +0x1d
   72: w1 = *(u32 *)(r7 + 0x0)
   73: w1 += 0x2
   74: *(u32 *)(r7 + 0x4) = w1
   75: w1 = *(u8 *)(r7 + 0x9)
   76: if w1 != 0x0 goto +0x9
   77: w1 = *(u8 *)(r7 + 0x8)
   78: if w1 != 0x1 goto +0x12
   79: w1 = *(u8 *)(r10 - 0x10)
   80: if w1 == 0x8 goto +0xe
   81: w1 = *(u8 *)(r10 - 0x10)
   82: w2 = 0x1
   83: if w1 == 0x0 goto +0x1
   84: w2 = 0x0
   85: goto +0xc
   86: w1 = *(u8 *)(r7 + 0x8)
   87: if w1 != 0x3a goto +0x9
   88: w1 = *(u8 *)(r10 - 0x10)
   89: if w1 == 0x80 goto +0x5
   90: w1 = *(u8 *)(r10 - 0x10)
   91: w2 = 0x1
   92: if w1 == 0x81 goto +0x1
   93: w2 = 0x0
   94: goto +0x3
   95: w2 = 0x1
   96: goto +0x1
   97: w2 = 0x0
   98: *(u8 *)(r7 + 0xa) = w2
   99: w0 = *(u8 *)(r7 + 0xa)
  100: exit
  101: w0 = 0x0
  102: exit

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
