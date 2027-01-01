object Nbpf.Compiler.Fixtures.ChecksumRewrite

ChecksumRewrite.Nat:  ; 372 slots, stack 176 bytes (24 spilled)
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
   15: if r7 == 0x0 goto +0x162
   16: if r8 == 0x0 goto +0x161
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x15a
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
   49: if w2 != 0x0 goto +0x7f
   50: r1 = r9
   51: w1 &= 0x1
   52: if w1 == 0x0 goto +0x2d
   53: *(u32 *)(r10 - 0x38) = 0x0
   54: w1 = *(u32 *)(r7 + 0x1c)
   55: *(u32 *)(r10 - 0x40) = w1
   56: r1 = r6
   57: r2 = 0x1a
   58: r3 = r10
   59: r3 += -0x38
   60: r4 = 0x4
   61: call 0x1a
   62: if r0 != 0x0 goto +0x133
   63: r0 = *(u64 *)(r10 - 0xb0)
   64: if w0 == 0x0 goto +0xd
   65: w2 = *(u32 *)(r10 - 0xc)
   66: w3 = *(u32 *)(r10 - 0x38)
   67: w4 = *(u32 *)(r10 - 0x40)
   68: r0 = *(u64 *)(r10 - 0xa8)
   69: r1 = r0
   70: r1 |= 0x4
   71: r5 = r1
   72: r1 = r6
   73: call 0xb
   74: r2 = *(u64 *)(r8 + 0x8)
   75: if r2 == 0x1 goto +0x1
   76: if r0 == 0x0 goto +0x1
   77: *(u64 *)(r8 + 0x8) = r0
   78: w3 = *(u32 *)(r10 - 0x38)
   79: w4 = *(u32 *)(r10 - 0x40)
   80: r1 = r6
   81: r2 = 0x18
   82: r5 = 0x4
   83: call 0xa
   84: r1 = r8
   85: r2 = r0
   86: call ChecksumRewrite.Keep
   87: r1 = r6
   88: r2 = 0x1a
   89: r3 = r10
   90: r3 += -0x40
   91: r4 = 0x4
   92: r5 = 0x0
   93: call 0x9
   94: r2 = *(u64 *)(r8 + 0x18)
   95: if r2 == 0x1 goto +0x1
   96: if r0 == 0x0 goto +0x1
   97: *(u64 *)(r8 + 0x18) = r0
   98: r1 = r9
   99: w1 &= 0x2
  100: if w1 == 0x0 goto +0x2d
  101: *(u32 *)(r10 - 0x48) = 0x0
  102: w1 = *(u32 *)(r7 + 0x20)
  103: *(u32 *)(r10 - 0x50) = w1
  104: r1 = r6
  105: r2 = 0x1e
  106: r3 = r10
  107: r3 += -0x48
  108: r4 = 0x4
  109: call 0x1a
  110: if r0 != 0x0 goto +0x103
  111: r0 = *(u64 *)(r10 - 0xb0)
  112: if w0 == 0x0 goto +0xd
  113: w2 = *(u32 *)(r10 - 0xc)
  114: w3 = *(u32 *)(r10 - 0x48)
  115: w4 = *(u32 *)(r10 - 0x50)
  116: r0 = *(u64 *)(r10 - 0xa8)
  117: r0 |= 0x4
  118: *(u64 *)(r10 - 0xa8) = r0
  119: r1 = r6
  120: r5 = *(u64 *)(r10 - 0xa8)
  121: call 0xb
  122: r2 = *(u64 *)(r8 + 0x8)
  123: if r2 == 0x1 goto +0x1
  124: if r0 == 0x0 goto +0x1
  125: *(u64 *)(r8 + 0x8) = r0
  126: w3 = *(u32 *)(r10 - 0x48)
  127: w4 = *(u32 *)(r10 - 0x50)
  128: r1 = r6
  129: r2 = 0x18
  130: r5 = 0x4
  131: call 0xa
  132: r1 = r8
  133: r2 = r0
  134: call ChecksumRewrite.Keep
  135: r1 = r6
  136: r2 = 0x1e
  137: r3 = r10
  138: r3 += -0x50
  139: r4 = 0x4
  140: r5 = 0x0
  141: call 0x9
  142: r2 = *(u64 *)(r8 + 0x18)
  143: if r2 == 0x1 goto +0x1
  144: if r0 == 0x0 goto +0x1
  145: *(u64 *)(r8 + 0x18) = r0
  146: r1 = r9
  147: w1 &= 0x20
  148: if w1 == 0x0 goto +0x66
  149: *(u16 *)(r10 - 0x58) = 0x0
  150: r1 = r6
  151: r2 = 0x16
  152: r3 = r10
  153: r3 += -0x58
  154: r4 = 0x2
  155: call 0x1a
  156: if r0 != 0x0 goto +0xd5
  157: w3 = *(u16 *)(r10 - 0x58)
  158: r4 = r3
  159: w4 -= 0x1
  160: *(u16 *)(r10 - 0x60) = w4
  161: w4 &= 0xffff
  162: r1 = r6
  163: r2 = 0x18
  164: r5 = 0x2
  165: call 0xa
  166: r1 = r8
  167: r2 = r0
  168: call ChecksumRewrite.Keep
  169: r1 = r6
  170: r2 = 0x16
  171: r3 = r10
  172: r3 += -0x60
  173: r4 = 0x2
  174: r5 = 0x0
  175: call 0x9
  176: goto +0x46
  177: r1 = r9
  178: w1 &= 0x1
  179: if w1 == 0x0 goto +0x22
  180: *(u64 *)(r10 - 0x20) = 0x0
  181: *(u64 *)(r10 - 0x18) = 0x0
  182: r0 = r7
  183: r0 += 0x24
  184: *(u64 *)(r10 - 0xb0) = r0
  185: r1 = r6
  186: r2 = 0x16
  187: r3 = r10
  188: r3 += -0x20
  189: r4 = 0x10
  190: call 0x1a
  191: if r0 != 0x0 goto +0xb2
  192: w2 = *(u32 *)(r10 - 0xc)
  193: r1 = r6
  194: r3 = r10
  195: r3 += -0x20
  196: r4 = *(u64 *)(r10 - 0xb0)
  197: r5 = *(u64 *)(r10 - 0xa8)
  198: call ChecksumRewrite.Words
  199: r2 = *(u64 *)(r8 + 0x8)
  200: if r2 == 0x1 goto +0x1
  201: if r0 == 0x0 goto +0x1
  202: *(u64 *)(r8 + 0x8) = r0
  203: r1 = *(u64 *)(r7 + 0x10)
  204: r5 = r1
  205: r1 = r6
  206: r2 = 0x16
  207: r3 = *(u64 *)(r10 - 0xb0)
  208: r4 = 0x10
  209: call 0x9
  210: r2 = *(u64 *)(r8 + 0x18)
  211: if r2 == 0x1 goto +0x1
  212: if r0 == 0x0 goto +0x1
  213: *(u64 *)(r8 + 0x18) = r0
  214: r1 = r9
  215: w1 &= 0x2
  216: if w1 == 0x0 goto +0x22
  217: *(u64 *)(r10 - 0x30) = 0x0
  218: *(u64 *)(r10 - 0x28) = 0x0
  219: r0 = r7
  220: r0 += 0x34
  221: *(u64 *)(r10 - 0xb0) = r0
  222: r1 = r6
  223: r2 = 0x26
  224: r3 = r10
  225: r3 += -0x30
  226: r4 = 0x10
  227: call 0x1a
  228: if r0 != 0x0 goto +0x8d
  229: w2 = *(u32 *)(r10 - 0xc)
  230: r1 = r6
  231: r3 = r10
  232: r3 += -0x30
  233: r4 = *(u64 *)(r10 - 0xb0)
  234: r5 = *(u64 *)(r10 - 0xa8)
  235: call ChecksumRewrite.Words
  236: r2 = *(u64 *)(r8 + 0x8)
  237: if r2 == 0x1 goto +0x1
  238: if r0 == 0x0 goto +0x1
  239: *(u64 *)(r8 + 0x8) = r0
  240: r1 = *(u64 *)(r7 + 0x10)
  241: r5 = r1
  242: r1 = r6
  243: r2 = 0x26
  244: r3 = *(u64 *)(r10 - 0xb0)
  245: r4 = 0x10
  246: call 0x9
  247: r2 = *(u64 *)(r8 + 0x18)
  248: if r2 == 0x1 goto +0x1
  249: if r0 == 0x0 goto +0x1
  250: *(u64 *)(r8 + 0x18) = r0
  251: w1 = *(u8 *)(r10 - 0x8)
  252: if w1 == 0x6 goto +0x1
  253: if w1 != 0x11 goto +0x25
  254: r1 = r9
  255: w1 &= 0x4
  256: if w1 == 0x0 goto +0x22
  257: *(u16 *)(r10 - 0x68) = 0x0
  258: w1 = *(u16 *)(r7 + 0x44)
  259: *(u16 *)(r10 - 0x70) = w1
  260: w2 = *(u32 *)(r10 - 0x10)
  261: r1 = r6
  262: r3 = r10
  263: r3 += -0x68
  264: r4 = 0x2
  265: call 0x1a
  266: if r0 != 0x0 goto +0x67
  267: w2 = *(u32 *)(r10 - 0xc)
  268: w3 = *(u16 *)(r10 - 0x68)
  269: w4 = *(u16 *)(r10 - 0x70)
  270: r0 = *(u64 *)(r10 - 0xa0)
  271: r1 = r0
  272: r1 |= 0x2
  273: r5 = r1
  274: r1 = r6
  275: call 0xb
  276: r2 = *(u64 *)(r8 + 0x10)
  277: if r2 == 0x1 goto +0x1
  278: if r0 == 0x0 goto +0x1
  279: *(u64 *)(r8 + 0x10) = r0
  280: w2 = *(u32 *)(r10 - 0x10)
  281: r1 = r6
  282: r3 = r10
  283: r3 += -0x70
  284: r4 = 0x2
  285: r5 = 0x0
  286: call 0x9
  287: r2 = *(u64 *)(r8 + 0x18)
  288: if r2 == 0x1 goto +0x1
  289: if r0 == 0x0 goto +0x1
  290: *(u64 *)(r8 + 0x18) = r0
  291: w1 = *(u8 *)(r10 - 0x8)
  292: if w1 == 0x6 goto +0x1
  293: if w1 != 0x11 goto +0x27
  294: r1 = r9
  295: w1 &= 0x8
  296: if w1 == 0x0 goto +0x24
  297: *(u16 *)(r10 - 0x78) = 0x0
  298: w1 = *(u16 *)(r7 + 0x46)
  299: *(u16 *)(r10 - 0x80) = w1
  300: w2 = *(u32 *)(r10 - 0x10)
  301: w2 += 0x2
  302: r1 = r6
  303: r3 = r10
  304: r3 += -0x78
  305: r4 = 0x2
  306: call 0x1a
  307: if r0 != 0x0 goto +0x3e
  308: w2 = *(u32 *)(r10 - 0xc)
  309: w3 = *(u16 *)(r10 - 0x78)
  310: w4 = *(u16 *)(r10 - 0x80)
  311: r0 = *(u64 *)(r10 - 0xa0)
  312: r0 |= 0x2
  313: *(u64 *)(r10 - 0xa0) = r0
  314: r1 = r6
  315: r5 = *(u64 *)(r10 - 0xa0)
  316: call 0xb
  317: r2 = *(u64 *)(r8 + 0x10)
  318: if r2 == 0x1 goto +0x1
  319: if r0 == 0x0 goto +0x1
  320: *(u64 *)(r8 + 0x10) = r0
  321: w2 = *(u32 *)(r10 - 0x10)
  322: w2 += 0x2
  323: r1 = r6
  324: r3 = r10
  325: r3 += -0x80
  326: r4 = 0x2
  327: r5 = 0x0
  328: call 0x9
  329: r2 = *(u64 *)(r8 + 0x18)
  330: if r2 == 0x1 goto +0x1
  331: if r0 == 0x0 goto +0x1
  332: *(u64 *)(r8 + 0x18) = r0
  333: w1 = *(u8 *)(r10 - 0x6)
  334: if w1 == 0x0 goto +0x23
  335: w9 &= 0x10
  336: if w9 == 0x0 goto +0x21
  337: *(u16 *)(r10 - 0x88) = 0x0
  338: w1 = *(u16 *)(r7 + 0x48)
  339: *(u16 *)(r10 - 0x90) = w1
  340: w2 = *(u32 *)(r10 - 0x10)
  341: w2 += 0x4
  342: r1 = r6
  343: r3 = r10
  344: r3 += -0x88
  345: r4 = 0x2
  346: call 0x1a
  347: if r0 != 0x0 goto +0x16
  348: w2 = *(u32 *)(r10 - 0xc)
  349: w3 = *(u16 *)(r10 - 0x88)
  350: w4 = *(u16 *)(r10 - 0x90)
  351: r1 = r6
  352: r5 = 0x2
  353: call 0xb
  354: r2 = *(u64 *)(r8 + 0x10)
  355: if r2 == 0x1 goto +0x1
  356: if r0 == 0x0 goto +0x1
  357: *(u64 *)(r8 + 0x10) = r0
  358: w2 = *(u32 *)(r10 - 0x10)
  359: w2 += 0x4
  360: r1 = r6
  361: r3 = r10
  362: r3 += -0x90
  363: r4 = 0x2
  364: r5 = 0x0
  365: call 0x9
  366: r2 = *(u64 *)(r8 + 0x18)
  367: if r2 == 0x1 goto +0x1
  368: if r0 == 0x0 goto +0x1
  369: *(u64 *)(r8 + 0x18) = r0
  370: w0 = 0x0
  371: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 86: Call ChecksumRewrite.Keep
        ; insn 134: Call ChecksumRewrite.Keep
        ; insn 168: Call ChecksumRewrite.Keep
        ; insn 198: Call ChecksumRewrite.Words
        ; insn 235: Call ChecksumRewrite.Words

ChecksumRewrite.NatByDiff:  ; 488 slots, stack 200 bytes (40 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0xa0) = 0x0
    2: r1 = map[rule] ll
    4: r2 = r10
    5: r2 += -0xa0
    6: call 0x1
    7: r7 = r0
    8: *(u32 *)(r10 - 0xa0) = 0x0
    9: r1 = map[results] ll
   11: r2 = r10
   12: r2 += -0xa0
   13: call 0x1
   14: r8 = r0
   15: if r7 == 0x0 goto +0x1d6
   16: if r8 == 0x0 goto +0x1d5
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: *(u16 *)(r10 - 0x78) = 0x0
   20: r1 = r6
   21: r2 = 0xc
   22: r3 = r10
   23: r3 += -0x78
   24: r4 = 0x2
   25: call 0x1a
   26: if r0 != 0x0 goto +0x5d
   27: w1 = *(u16 *)(r10 - 0x78)
   28: if w1 != 0x8 goto +0x1a
   29: *(u8 *)(r10 - 0x88) = 0x0
   30: *(u8 *)(r10 - 0x90) = 0x0
   31: r1 = r6
   32: r2 = 0xe
   33: r3 = r10
   34: r3 += -0x88
   35: r4 = 0x1
   36: call 0x1a
   37: if r0 != 0x0 goto +0x52
   38: r1 = r6
   39: r2 = 0x17
   40: r3 = r10
   41: r3 += -0x90
   42: r4 = 0x1
   43: call 0x1a
   44: if r0 != 0x0 goto +0x4b
   45: w0 = *(u8 *)(r10 - 0x88)
   46: w0 &= 0xf
   47: w0 *= 0x4
   48: w0 += 0xe
   49: *(u64 *)(r10 - 0xa8) = r0
   50: *(u32 *)(r10 - 0x10) = w0
   51: w0 = *(u8 *)(r10 - 0x90)
   52: *(u64 *)(r10 - 0xb0) = r0
   53: *(u8 *)(r10 - 0x8) = w0
   54: goto +0x11
   55: w1 = *(u16 *)(r10 - 0x78)
   56: if w1 != 0xdd86 goto +0x3f
   57: *(u8 *)(r10 - 0x98) = 0x0
   58: r1 = r6
   59: r2 = 0x14
   60: r3 = r10
   61: r3 += -0x98
   62: r4 = 0x1
   63: call 0x1a
   64: if r0 != 0x0 goto +0x37
   65: w0 = 0x36
   66: *(u64 *)(r10 - 0xa8) = r0
   67: *(u32 *)(r10 - 0x10) = 0x36
   68: w0 = *(u8 *)(r10 - 0x98)
   69: *(u64 *)(r10 - 0xb0) = r0
   70: *(u8 *)(r10 - 0x8) = w0
   71: *(u8 *)(r10 - 0x7) = 0x1
   72: r0 = *(u64 *)(r10 - 0xb0)
   73: if w0 != 0x6 goto +0x5
   74: r0 = *(u64 *)(r10 - 0xa8)
   75: w0 += 0x10
   76: *(u32 *)(r10 - 0xc) = w0
   77: w9 = 0x1
   78: goto +0x2a
   79: r0 = *(u64 *)(r10 - 0xb0)
   80: if w0 != 0x11 goto +0x5
   81: r0 = *(u64 *)(r10 - 0xa8)
   82: w0 += 0x6
   83: *(u32 *)(r10 - 0xc) = w0
   84: w9 = 0x1
   85: goto +0x23
   86: *(u8 *)(r10 - 0x80) = 0x0
   87: r1 = r6
   88: r2 = *(u64 *)(r10 - 0xa8)
   89: r3 = r10
   90: r3 += -0x80
   91: r4 = 0x1
   92: call 0x1a
   93: if r0 != 0x0 goto +0x1a
   94: w1 = *(u32 *)(r10 - 0x10)
   95: w1 += 0x2
   96: *(u32 *)(r10 - 0xc) = w1
   97: w1 = *(u8 *)(r10 - 0x7)
   98: if w1 != 0x0 goto +0x8
   99: w1 = *(u8 *)(r10 - 0x8)
  100: if w1 != 0x1 goto +0x10
  101: w1 = *(u8 *)(r10 - 0x80)
  102: if w1 == 0x8 goto +0xc
  103: w9 = 0x1
  104: if w1 == 0x0 goto +0x1
  105: w9 = 0x0
  106: goto +0xb
  107: w1 = *(u8 *)(r10 - 0x8)
  108: if w1 != 0x3a goto +0x8
  109: w1 = *(u8 *)(r10 - 0x80)
  110: if w1 == 0x80 goto +0x4
  111: w9 = 0x1
  112: if w1 == 0x81 goto +0x1
  113: w9 = 0x0
  114: goto +0x3
  115: w9 = 0x1
  116: goto +0x1
  117: w9 = 0x0
  118: *(u8 *)(r10 - 0x6) = w9
  119: goto +0x1
  120: w9 = 0x0
  121: if w9 == 0x0 goto +0x16c
  122: w0 = *(u32 *)(r7 + 0x18)
  123: *(u64 *)(r10 - 0xa8) = r0
  124: w1 = *(u8 *)(r10 - 0x8)
  125: if w1 == 0x11 goto +0x3
  126: r0 = 0x0
  127: *(u64 *)(r10 - 0xb0) = r0
  128: goto +0x2
  129: r0 = *(u64 *)(r7 + 0x0)
  130: *(u64 *)(r10 - 0xb0) = r0
  131: r5 = *(u64 *)(r10 - 0xb0)
  132: r0 = r5
  133: r0 |= 0x10
  134: *(u64 *)(r10 - 0xb8) = r0
  135: w1 = *(u8 *)(r10 - 0x7)
  136: if w1 != 0x0 goto +0x2
  137: r2 = 0x0
  138: goto +0x1
  139: r2 = *(u64 *)(r7 + 0x8)
  140: r0 = *(u64 *)(r10 - 0xb8)
  141: r0 |= r2
  142: *(u64 *)(r10 - 0xb8) = r0
  143: r9 = 0x0
  144: w0 = 0x0
  145: *(u64 *)(r10 - 0xc0) = r0
  146: if w1 != 0x0 goto +0x92
  147: r0 = *(u64 *)(r10 - 0xa8)
  148: r1 = r0
  149: w1 &= 0x1
  150: if w1 == 0x0 goto +0x22
  151: *(u32 *)(r10 - 0x38) = 0x0
  152: w1 = *(u32 *)(r7 + 0x1c)
  153: *(u32 *)(r10 - 0x40) = w1
  154: r1 = r6
  155: r2 = 0x1a
  156: r3 = r10
  157: r3 += -0x38
  158: r4 = 0x4
  159: call 0x1a
  160: if r0 != 0x0 goto +0x145
  161: r1 = r10
  162: r1 += -0x38
  163: r2 = 0x4
  164: r3 = r10
  165: r3 += -0x40
  166: r4 = 0x4
  167: r5 = 0x0
  168: call 0x1c
  169: r9 = r0
  170: if r9 s>= 0x0 goto +0x1
  171: *(u64 *)(r8 + 0x20) = r9
  172: w0 = 0x1
  173: *(u64 *)(r10 - 0xc0) = r0
  174: r1 = r6
  175: r2 = 0x1a
  176: r3 = r10
  177: r3 += -0x40
  178: r4 = 0x4
  179: r5 = 0x0
  180: call 0x9
  181: r2 = *(u64 *)(r8 + 0x18)
  182: if r2 == 0x1 goto +0x1
  183: if r0 == 0x0 goto +0x1
  184: *(u64 *)(r8 + 0x18) = r0
  185: r0 = *(u64 *)(r10 - 0xa8)
  186: r1 = r0
  187: w1 &= 0x2
  188: if w1 == 0x0 goto +0x23
  189: *(u32 *)(r10 - 0x48) = 0x0
  190: w1 = *(u32 *)(r7 + 0x20)
  191: *(u32 *)(r10 - 0x50) = w1
  192: r1 = r6
  193: r2 = 0x1e
  194: r3 = r10
  195: r3 += -0x48
  196: r4 = 0x4
  197: call 0x1a
  198: if r0 != 0x0 goto +0x11f
  199: w1 = w9
  200: r5 = r1
  201: r1 = r10
  202: r1 += -0x48
  203: r2 = 0x4
  204: r3 = r10
  205: r3 += -0x50
  206: r4 = 0x4
  207: call 0x1c
  208: r9 = r0
  209: if r9 s>= 0x0 goto +0x1
  210: *(u64 *)(r8 + 0x20) = r9
  211: w0 = 0x1
  212: *(u64 *)(r10 - 0xc0) = r0
  213: r1 = r6
  214: r2 = 0x1e
  215: r3 = r10
  216: r3 += -0x50
  217: r4 = 0x4
  218: r5 = 0x0
  219: call 0x9
  220: r2 = *(u64 *)(r8 + 0x18)
  221: if r2 == 0x1 goto +0x1
  222: if r0 == 0x0 goto +0x1
  223: *(u64 *)(r8 + 0x18) = r0
  224: r0 = *(u64 *)(r10 - 0xc0)
  225: if w0 == 0x0 goto +0x15
  226: w1 = *(u8 *)(r10 - 0x8)
  227: if w1 == 0x1 goto +0xa
  228: w2 = *(u32 *)(r10 - 0xc)
  229: r1 = r6
  230: r4 = r9
  231: r3 = 0x0
  232: r5 = *(u64 *)(r10 - 0xb8)
  233: call 0xb
  234: r2 = *(u64 *)(r8 + 0x8)
  235: if r2 == 0x1 goto +0x1
  236: if r0 == 0x0 goto +0x1
  237: *(u64 *)(r8 + 0x8) = r0
  238: r1 = r6
  239: r4 = r9
  240: r2 = 0x18
  241: r3 = 0x0
  242: r5 = 0x0
  243: call 0xa
  244: r1 = r8
  245: r2 = r0
  246: call ChecksumRewrite.Keep
  247: r0 = *(u64 *)(r10 - 0xa8)
  248: r1 = r0
  249: w1 &= 0x20
  250: if w1 == 0x0 goto +0x85
  251: *(u32 *)(r10 - 0x58) = 0x0
  252: r1 = r6
  253: r2 = 0x14
  254: r3 = r10
  255: r3 += -0x58
  256: r4 = 0x4
  257: call 0x1a
  258: if r0 != 0x0 goto +0xe3
  259: w1 = *(u32 *)(r10 - 0x58)
  260: w1 -= 0x10000
  261: *(u32 *)(r10 - 0x60) = w1
  262: r1 = r10
  263: r1 += -0x58
  264: r2 = 0x4
  265: r3 = r10
  266: r3 += -0x60
  267: r4 = 0x4
  268: r5 = 0x0
  269: call 0x1c
  270: if r0 s>= 0x0 goto +0x1
  271: *(u64 *)(r8 + 0x20) = r0
  272: r1 = r6
  273: r4 = r0
  274: r2 = 0x18
  275: r3 = 0x0
  276: r5 = 0x0
  277: call 0xa
  278: r1 = r8
  279: r2 = r0
  280: call ChecksumRewrite.Keep
  281: r1 = r6
  282: r2 = 0x14
  283: r3 = r10
  284: r3 += -0x60
  285: r4 = 0x4
  286: r5 = 0x0
  287: call 0x9
  288: r2 = *(u64 *)(r8 + 0x18)
  289: if r2 == 0x1 goto +0x1
  290: if r0 == 0x0 goto +0x5d
  291: *(u64 *)(r8 + 0x18) = r0
  292: goto +0x5b
  293: r0 = *(u64 *)(r10 - 0xa8)
  294: r1 = r0
  295: w1 &= 0x1
  296: if w1 == 0x0 goto +0x23
  297: *(u64 *)(r10 - 0x20) = 0x0
  298: *(u64 *)(r10 - 0x18) = 0x0
  299: r0 = r7
  300: r0 += 0x24
  301: *(u64 *)(r10 - 0xc8) = r0
  302: r1 = r6
  303: r2 = 0x16
  304: r3 = r10
  305: r3 += -0x20
  306: r4 = 0x10
  307: call 0x1a
  308: if r0 != 0x0 goto +0xb1
  309: r1 = r10
  310: r1 += -0x20
  311: r2 = 0x10
  312: r3 = *(u64 *)(r10 - 0xc8)
  313: r4 = 0x10
  314: r5 = 0x0
  315: call 0x1c
  316: r9 = r0
  317: if r9 s>= 0x0 goto +0x1
  318: *(u64 *)(r8 + 0x20) = r9
  319: w0 = 0x1
  320: *(u64 *)(r10 - 0xc0) = r0
  321: r1 = *(u64 *)(r7 + 0x10)
  322: r5 = r1
  323: r1 = r6
  324: r2 = 0x16
  325: r3 = *(u64 *)(r10 - 0xc8)
  326: r4 = 0x10
  327: call 0x9
  328: r2 = *(u64 *)(r8 + 0x18)
  329: if r2 == 0x1 goto +0x1
  330: if r0 == 0x0 goto +0x1
  331: *(u64 *)(r8 + 0x18) = r0
  332: r0 = *(u64 *)(r10 - 0xa8)
  333: r1 = r0
  334: w1 &= 0x2
  335: if w1 == 0x0 goto +0x24
  336: *(u64 *)(r10 - 0x30) = 0x0
  337: *(u64 *)(r10 - 0x28) = 0x0
  338: r0 = r7
  339: r0 += 0x34
  340: *(u64 *)(r10 - 0xc8) = r0
  341: r1 = r6
  342: r2 = 0x26
  343: r3 = r10
  344: r3 += -0x30
  345: r4 = 0x10
  346: call 0x1a
  347: if r0 != 0x0 goto +0x8a
  348: w1 = w9
  349: r5 = r1
  350: r1 = r10
  351: r1 += -0x30
  352: r2 = 0x10
  353: r3 = *(u64 *)(r10 - 0xc8)
  354: r4 = 0x10
  355: call 0x1c
  356: r9 = r0
  357: if r9 s>= 0x0 goto +0x1
  358: *(u64 *)(r8 + 0x20) = r9
  359: w0 = 0x1
  360: *(u64 *)(r10 - 0xc0) = r0
  361: r1 = *(u64 *)(r7 + 0x10)
  362: r5 = r1
  363: r1 = r6
  364: r2 = 0x26
  365: r3 = *(u64 *)(r10 - 0xc8)
  366: r4 = 0x10
  367: call 0x9
  368: r2 = *(u64 *)(r8 + 0x18)
  369: if r2 == 0x1 goto +0x1
  370: if r0 == 0x0 goto +0x1
  371: *(u64 *)(r8 + 0x18) = r0
  372: r0 = *(u64 *)(r10 - 0xc0)
  373: if w0 == 0x0 goto +0xa
  374: w2 = *(u32 *)(r10 - 0xc)
  375: r1 = r6
  376: r4 = r9
  377: r3 = 0x0
  378: r5 = *(u64 *)(r10 - 0xb8)
  379: call 0xb
  380: r2 = *(u64 *)(r8 + 0x8)
  381: if r2 == 0x1 goto +0x1
  382: if r0 == 0x0 goto +0x1
  383: *(u64 *)(r8 + 0x8) = r0
  384: w1 = *(u8 *)(r10 - 0x8)
  385: if w1 == 0x6 goto +0x4
  386: if w1 == 0x11 goto +0x3
  387: w0 = 0x0
  388: *(u64 *)(r10 - 0xb8) = r0
  389: goto +0x8
  390: r0 = *(u64 *)(r10 - 0xa8)
  391: r1 = r0
  392: w1 &= 0xc
  393: w0 = 0x1
  394: *(u64 *)(r10 - 0xb8) = r0
  395: if w1 > 0x0 goto +0x2
  396: w0 = 0x0
  397: *(u64 *)(r10 - 0xb8) = r0
  398: w1 = *(u8 *)(r10 - 0x6)
  399: if w1 != 0x0 goto +0x2
  400: w9 = 0x0
  401: goto +0x6
  402: r0 = *(u64 *)(r10 - 0xa8)
  403: r1 = r0
  404: w1 &= 0x10
  405: w9 = 0x1
  406: if w1 > 0x0 goto +0x1
  407: w9 = 0x0
  408: r0 = *(u64 *)(r10 - 0xb8)
  409: r1 = r0
  410: w1 |= w9
  411: if w1 == 0x0 goto +0x4a
  412: if w9 != 0x0 goto +0x3
  413: w0 = *(u32 *)(r10 - 0x10)
  414: *(u64 *)(r10 - 0xc0) = r0
  415: goto +0x3
  416: w0 = *(u32 *)(r10 - 0x10)
  417: w0 += 0x4
  418: *(u64 *)(r10 - 0xc0) = r0
  419: *(u32 *)(r10 - 0x68) = 0x0
  420: r1 = r6
  421: r2 = *(u64 *)(r10 - 0xc0)
  422: r3 = r10
  423: r3 += -0x68
  424: r4 = 0x4
  425: call 0x1a
  426: if r0 != 0x0 goto +0x3b
  427: w1 = *(u32 *)(r10 - 0x68)
  428: *(u32 *)(r10 - 0x70) = w1
  429: if w9 == 0x0 goto +0x4
  430: w1 &= -0x10000
  431: w2 = *(u16 *)(r7 + 0x48)
  432: w1 |= w2
  433: *(u32 *)(r10 - 0x70) = w1
  434: r0 = *(u64 *)(r10 - 0xb8)
  435: if w0 == 0x0 goto +0x8
  436: r0 = *(u64 *)(r10 - 0xa8)
  437: r2 = r0
  438: w2 &= 0x4
  439: if w2 == 0x0 goto +0x4
  440: w1 &= -0x10000
  441: w2 = *(u16 *)(r7 + 0x44)
  442: w1 |= w2
  443: *(u32 *)(r10 - 0x70) = w1
  444: r0 = *(u64 *)(r10 - 0xb8)
  445: if w0 == 0x0 goto +0x8
  446: r0 = *(u64 *)(r10 - 0xa8)
  447: w0 &= 0x8
  448: if w0 == 0x0 goto +0x5
  449: w1 &= 0xffff
  450: w2 = *(u16 *)(r7 + 0x46)
  451: w2 <<= 0x10
  452: w1 |= w2
  453: *(u32 *)(r10 - 0x70) = w1
  454: r1 = r10
  455: r1 += -0x68
  456: r2 = 0x4
  457: r3 = r10
  458: r3 += -0x70
  459: r4 = 0x4
  460: r5 = 0x0
  461: call 0x1c
  462: r1 = r0
  463: if r1 s>= 0x0 goto +0x1
  464: *(u64 *)(r8 + 0x20) = r1
  465: w2 = *(u32 *)(r10 - 0xc)
  466: r4 = r1
  467: r1 = r6
  468: r3 = 0x0
  469: r5 = *(u64 *)(r10 - 0xb0)
  470: call 0xb
  471: r2 = *(u64 *)(r8 + 0x10)
  472: if r2 == 0x1 goto +0x1
  473: if r0 == 0x0 goto +0x1
  474: *(u64 *)(r8 + 0x10) = r0
  475: r1 = r6
  476: r2 = *(u64 *)(r10 - 0xc0)
  477: r3 = r10
  478: r3 += -0x70
  479: r4 = 0x4
  480: r5 = 0x0
  481: call 0x9
  482: r2 = *(u64 *)(r8 + 0x18)
  483: if r2 == 0x1 goto +0x1
  484: if r0 == 0x0 goto +0x1
  485: *(u64 *)(r8 + 0x18) = r0
  486: w0 = 0x0
  487: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 246: Call ChecksumRewrite.Keep
        ; insn 280: Call ChecksumRewrite.Keep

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
