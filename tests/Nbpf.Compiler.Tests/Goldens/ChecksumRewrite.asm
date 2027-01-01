object Nbpf.Compiler.Fixtures.ChecksumRewrite

ChecksumRewrite.Nat:  ; 368 slots, stack 176 bytes (24 spilled)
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
   15: if r7 == 0x0 goto +0x15e
   16: if r8 == 0x0 goto +0x15d
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: *(u32 *)(r10 - 0x8) = 0x0
   19: r1 = r6
   20: r2 = r10
   21: r2 += -0x10
   22: call ChecksumRewrite.Parse
   23: if w0 == 0x0 goto +0x156
   24: w9 = *(u32 *)(r7 + 0x18)
   25: w1 = *(u8 *)(r10 - 0x8)
   26: if w1 == 0x11 goto +0x3
   27: r2 = 0x0
   28: *(u64 *)(r10 - 0xa0) = r2
   29: goto +0x2
   30: r2 = *(u64 *)(r7 + 0x0)
   31: *(u64 *)(r10 - 0xa0) = r2
   32: r3 = *(u64 *)(r10 - 0xa0)
   33: r2 = r3
   34: r2 |= 0x10
   35: *(u64 *)(r10 - 0xa8) = r2
   36: w2 = *(u8 *)(r10 - 0x7)
   37: if w2 != 0x0 goto +0x9
   38: w3 = 0x1
   39: if w1 == 0x1 goto +0x1
   40: w3 = 0x0
   41: w1 = 0x1
   42: *(u64 *)(r10 - 0xb0) = r1
   43: if w3 == 0x0 goto +0x2
   44: w1 = 0x0
   45: *(u64 *)(r10 - 0xb0) = r1
   46: goto +0x2
   47: w1 = 0x1
   48: *(u64 *)(r10 - 0xb0) = r1
   49: if w2 != 0x0 goto +0x7e
   50: r1 = r9
   51: w1 &= 0x1
   52: if w1 == 0x0 goto +0x2c
   53: *(u32 *)(r10 - 0x38) = 0x0
   54: w1 = *(u32 *)(r7 + 0x1c)
   55: *(u32 *)(r10 - 0x40) = w1
   56: r1 = r6
   57: r2 = 0x1a
   58: r3 = r10
   59: r3 += -0x38
   60: r4 = 0x4
   61: call 0x1a
   62: if r0 != 0x0 goto +0x12f
   63: r1 = *(u64 *)(r10 - 0xb0)
   64: if w1 == 0x0 goto +0xc
   65: w2 = *(u32 *)(r10 - 0xc)
   66: w3 = *(u32 *)(r10 - 0x38)
   67: w4 = *(u32 *)(r10 - 0x40)
   68: r1 = *(u64 *)(r10 - 0xa8)
   69: r5 = r1
   70: r5 |= 0x4
   71: r1 = r6
   72: call 0xb
   73: r1 = *(u64 *)(r8 + 0x8)
   74: if r1 == 0x1 goto +0x1
   75: if r0 == 0x0 goto +0x1
   76: *(u64 *)(r8 + 0x8) = r0
   77: w3 = *(u32 *)(r10 - 0x38)
   78: w4 = *(u32 *)(r10 - 0x40)
   79: r1 = r6
   80: r2 = 0x18
   81: r5 = 0x4
   82: call 0xa
   83: r1 = r8
   84: r2 = r0
   85: call ChecksumRewrite.Keep
   86: r1 = r6
   87: r2 = 0x1a
   88: r3 = r10
   89: r3 += -0x40
   90: r4 = 0x4
   91: r5 = 0x0
   92: call 0x9
   93: r1 = *(u64 *)(r8 + 0x18)
   94: if r1 == 0x1 goto +0x1
   95: if r0 == 0x0 goto +0x1
   96: *(u64 *)(r8 + 0x18) = r0
   97: r1 = r9
   98: w1 &= 0x2
   99: if w1 == 0x0 goto +0x2d
  100: *(u32 *)(r10 - 0x48) = 0x0
  101: w1 = *(u32 *)(r7 + 0x20)
  102: *(u32 *)(r10 - 0x50) = w1
  103: r1 = r6
  104: r2 = 0x1e
  105: r3 = r10
  106: r3 += -0x48
  107: r4 = 0x4
  108: call 0x1a
  109: if r0 != 0x0 goto +0x100
  110: r1 = *(u64 *)(r10 - 0xb0)
  111: if w1 == 0x0 goto +0xd
  112: w2 = *(u32 *)(r10 - 0xc)
  113: w3 = *(u32 *)(r10 - 0x48)
  114: w4 = *(u32 *)(r10 - 0x50)
  115: r1 = *(u64 *)(r10 - 0xa8)
  116: r1 |= 0x4
  117: *(u64 *)(r10 - 0xa8) = r1
  118: r1 = r6
  119: r5 = *(u64 *)(r10 - 0xa8)
  120: call 0xb
  121: r1 = *(u64 *)(r8 + 0x8)
  122: if r1 == 0x1 goto +0x1
  123: if r0 == 0x0 goto +0x1
  124: *(u64 *)(r8 + 0x8) = r0
  125: w3 = *(u32 *)(r10 - 0x48)
  126: w4 = *(u32 *)(r10 - 0x50)
  127: r1 = r6
  128: r2 = 0x18
  129: r5 = 0x4
  130: call 0xa
  131: r1 = r8
  132: r2 = r0
  133: call ChecksumRewrite.Keep
  134: r1 = r6
  135: r2 = 0x1e
  136: r3 = r10
  137: r3 += -0x50
  138: r4 = 0x4
  139: r5 = 0x0
  140: call 0x9
  141: r1 = *(u64 *)(r8 + 0x18)
  142: if r1 == 0x1 goto +0x1
  143: if r0 == 0x0 goto +0x1
  144: *(u64 *)(r8 + 0x18) = r0
  145: r1 = r9
  146: w1 &= 0x20
  147: if w1 == 0x0 goto +0x64
  148: *(u16 *)(r10 - 0x58) = 0x0
  149: r1 = r6
  150: r2 = 0x16
  151: r3 = r10
  152: r3 += -0x58
  153: r4 = 0x2
  154: call 0x1a
  155: if r0 != 0x0 goto +0xd2
  156: w3 = *(u16 *)(r10 - 0x58)
  157: r4 = r3
  158: w4 -= 0x1
  159: *(u16 *)(r10 - 0x60) = w4
  160: w4 &= 0xffff
  161: r1 = r6
  162: r2 = 0x18
  163: r5 = 0x2
  164: call 0xa
  165: r1 = r8
  166: r2 = r0
  167: call ChecksumRewrite.Keep
  168: r1 = r6
  169: r2 = 0x16
  170: r3 = r10
  171: r3 += -0x60
  172: r4 = 0x2
  173: r5 = 0x0
  174: call 0x9
  175: goto +0x44
  176: r1 = r9
  177: w1 &= 0x1
  178: if w1 == 0x0 goto +0x21
  179: *(u64 *)(r10 - 0x20) = 0x0
  180: *(u64 *)(r10 - 0x18) = 0x0
  181: r1 = r7
  182: r1 += 0x24
  183: *(u64 *)(r10 - 0xb0) = r1
  184: r1 = r6
  185: r2 = 0x16
  186: r3 = r10
  187: r3 += -0x20
  188: r4 = 0x10
  189: call 0x1a
  190: if r0 != 0x0 goto +0xaf
  191: w2 = *(u32 *)(r10 - 0xc)
  192: r1 = r6
  193: r3 = r10
  194: r3 += -0x20
  195: r4 = *(u64 *)(r10 - 0xb0)
  196: r5 = *(u64 *)(r10 - 0xa8)
  197: call ChecksumRewrite.Words
  198: r1 = *(u64 *)(r8 + 0x8)
  199: if r1 == 0x1 goto +0x1
  200: if r0 == 0x0 goto +0x1
  201: *(u64 *)(r8 + 0x8) = r0
  202: r5 = *(u64 *)(r7 + 0x10)
  203: r1 = r6
  204: r2 = 0x16
  205: r3 = *(u64 *)(r10 - 0xb0)
  206: r4 = 0x10
  207: call 0x9
  208: r1 = *(u64 *)(r8 + 0x18)
  209: if r1 == 0x1 goto +0x1
  210: if r0 == 0x0 goto +0x1
  211: *(u64 *)(r8 + 0x18) = r0
  212: r1 = r9
  213: w1 &= 0x2
  214: if w1 == 0x0 goto +0x21
  215: *(u64 *)(r10 - 0x30) = 0x0
  216: *(u64 *)(r10 - 0x28) = 0x0
  217: r1 = r7
  218: r1 += 0x34
  219: *(u64 *)(r10 - 0xb0) = r1
  220: r1 = r6
  221: r2 = 0x26
  222: r3 = r10
  223: r3 += -0x30
  224: r4 = 0x10
  225: call 0x1a
  226: if r0 != 0x0 goto +0x8b
  227: w2 = *(u32 *)(r10 - 0xc)
  228: r1 = r6
  229: r3 = r10
  230: r3 += -0x30
  231: r4 = *(u64 *)(r10 - 0xb0)
  232: r5 = *(u64 *)(r10 - 0xa8)
  233: call ChecksumRewrite.Words
  234: r1 = *(u64 *)(r8 + 0x8)
  235: if r1 == 0x1 goto +0x1
  236: if r0 == 0x0 goto +0x1
  237: *(u64 *)(r8 + 0x8) = r0
  238: r5 = *(u64 *)(r7 + 0x10)
  239: r1 = r6
  240: r2 = 0x26
  241: r3 = *(u64 *)(r10 - 0xb0)
  242: r4 = 0x10
  243: call 0x9
  244: r1 = *(u64 *)(r8 + 0x18)
  245: if r1 == 0x1 goto +0x1
  246: if r0 == 0x0 goto +0x1
  247: *(u64 *)(r8 + 0x18) = r0
  248: w1 = *(u8 *)(r10 - 0x8)
  249: if w1 == 0x6 goto +0x1
  250: if w1 != 0x11 goto +0x24
  251: r1 = r9
  252: w1 &= 0x4
  253: if w1 == 0x0 goto +0x21
  254: *(u16 *)(r10 - 0x68) = 0x0
  255: w1 = *(u16 *)(r7 + 0x44)
  256: *(u16 *)(r10 - 0x70) = w1
  257: w2 = *(u32 *)(r10 - 0x10)
  258: r1 = r6
  259: r3 = r10
  260: r3 += -0x68
  261: r4 = 0x2
  262: call 0x1a
  263: if r0 != 0x0 goto +0x66
  264: w2 = *(u32 *)(r10 - 0xc)
  265: w3 = *(u16 *)(r10 - 0x68)
  266: w4 = *(u16 *)(r10 - 0x70)
  267: r1 = *(u64 *)(r10 - 0xa0)
  268: r5 = r1
  269: r5 |= 0x2
  270: r1 = r6
  271: call 0xb
  272: r1 = *(u64 *)(r8 + 0x10)
  273: if r1 == 0x1 goto +0x1
  274: if r0 == 0x0 goto +0x1
  275: *(u64 *)(r8 + 0x10) = r0
  276: w2 = *(u32 *)(r10 - 0x10)
  277: r1 = r6
  278: r3 = r10
  279: r3 += -0x70
  280: r4 = 0x2
  281: r5 = 0x0
  282: call 0x9
  283: r1 = *(u64 *)(r8 + 0x18)
  284: if r1 == 0x1 goto +0x1
  285: if r0 == 0x0 goto +0x1
  286: *(u64 *)(r8 + 0x18) = r0
  287: w1 = *(u8 *)(r10 - 0x8)
  288: if w1 == 0x6 goto +0x1
  289: if w1 != 0x11 goto +0x27
  290: r1 = r9
  291: w1 &= 0x8
  292: if w1 == 0x0 goto +0x24
  293: *(u16 *)(r10 - 0x78) = 0x0
  294: w1 = *(u16 *)(r7 + 0x46)
  295: *(u16 *)(r10 - 0x80) = w1
  296: w2 = *(u32 *)(r10 - 0x10)
  297: w2 += 0x2
  298: r1 = r6
  299: r3 = r10
  300: r3 += -0x78
  301: r4 = 0x2
  302: call 0x1a
  303: if r0 != 0x0 goto +0x3e
  304: w2 = *(u32 *)(r10 - 0xc)
  305: w3 = *(u16 *)(r10 - 0x78)
  306: w4 = *(u16 *)(r10 - 0x80)
  307: r1 = *(u64 *)(r10 - 0xa0)
  308: r1 |= 0x2
  309: *(u64 *)(r10 - 0xa0) = r1
  310: r1 = r6
  311: r5 = *(u64 *)(r10 - 0xa0)
  312: call 0xb
  313: r1 = *(u64 *)(r8 + 0x10)
  314: if r1 == 0x1 goto +0x1
  315: if r0 == 0x0 goto +0x1
  316: *(u64 *)(r8 + 0x10) = r0
  317: w2 = *(u32 *)(r10 - 0x10)
  318: w2 += 0x2
  319: r1 = r6
  320: r3 = r10
  321: r3 += -0x80
  322: r4 = 0x2
  323: r5 = 0x0
  324: call 0x9
  325: r1 = *(u64 *)(r8 + 0x18)
  326: if r1 == 0x1 goto +0x1
  327: if r0 == 0x0 goto +0x1
  328: *(u64 *)(r8 + 0x18) = r0
  329: w1 = *(u8 *)(r10 - 0x6)
  330: if w1 == 0x0 goto +0x23
  331: w9 &= 0x10
  332: if w9 == 0x0 goto +0x21
  333: *(u16 *)(r10 - 0x88) = 0x0
  334: w1 = *(u16 *)(r7 + 0x48)
  335: *(u16 *)(r10 - 0x90) = w1
  336: w2 = *(u32 *)(r10 - 0x10)
  337: w2 += 0x4
  338: r1 = r6
  339: r3 = r10
  340: r3 += -0x88
  341: r4 = 0x2
  342: call 0x1a
  343: if r0 != 0x0 goto +0x16
  344: w2 = *(u32 *)(r10 - 0xc)
  345: w3 = *(u16 *)(r10 - 0x88)
  346: w4 = *(u16 *)(r10 - 0x90)
  347: r1 = r6
  348: r5 = 0x2
  349: call 0xb
  350: r1 = *(u64 *)(r8 + 0x10)
  351: if r1 == 0x1 goto +0x1
  352: if r0 == 0x0 goto +0x1
  353: *(u64 *)(r8 + 0x10) = r0
  354: w2 = *(u32 *)(r10 - 0x10)
  355: w2 += 0x4
  356: r1 = r6
  357: r3 = r10
  358: r3 += -0x90
  359: r4 = 0x2
  360: r5 = 0x0
  361: call 0x9
  362: r1 = *(u64 *)(r8 + 0x18)
  363: if r1 == 0x1 goto +0x1
  364: if r0 == 0x0 goto +0x1
  365: *(u64 *)(r8 + 0x18) = r0
  366: w0 = 0x0
  367: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 22: Call ChecksumRewrite.Parse
        ; insn 85: Call ChecksumRewrite.Keep
        ; insn 133: Call ChecksumRewrite.Keep
        ; insn 167: Call ChecksumRewrite.Keep
        ; insn 197: Call ChecksumRewrite.Words
        ; insn 233: Call ChecksumRewrite.Words

ChecksumRewrite.NatByDiff:  ; 483 slots, stack 200 bytes (40 spilled)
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
   15: if r7 == 0x0 goto +0x1d1
   16: if r8 == 0x0 goto +0x1d0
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
   45: w9 = *(u8 *)(r10 - 0x88)
   46: w9 &= 0xf
   47: w9 *= 0x4
   48: w9 += 0xe
   49: *(u64 *)(r10 - 0xa8) = r9
   50: *(u32 *)(r10 - 0x10) = w9
   51: w1 = *(u8 *)(r10 - 0x90)
   52: *(u64 *)(r10 - 0xb0) = r1
   53: *(u8 *)(r10 - 0x8) = w1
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
   65: w1 = 0x36
   66: *(u64 *)(r10 - 0xa8) = r1
   67: *(u32 *)(r10 - 0x10) = 0x36
   68: w2 = *(u8 *)(r10 - 0x98)
   69: *(u64 *)(r10 - 0xb0) = r2
   70: *(u8 *)(r10 - 0x8) = w2
   71: *(u8 *)(r10 - 0x7) = 0x1
   72: r1 = *(u64 *)(r10 - 0xb0)
   73: if w1 != 0x6 goto +0x5
   74: r1 = *(u64 *)(r10 - 0xa8)
   75: w1 += 0x10
   76: *(u32 *)(r10 - 0xc) = w1
   77: w9 = 0x1
   78: goto +0x2a
   79: r1 = *(u64 *)(r10 - 0xb0)
   80: if w1 != 0x11 goto +0x5
   81: r1 = *(u64 *)(r10 - 0xa8)
   82: w1 += 0x6
   83: *(u32 *)(r10 - 0xc) = w1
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
  121: if w9 == 0x0 goto +0x167
  122: w9 = *(u32 *)(r7 + 0x18)
  123: *(u64 *)(r10 - 0xa8) = r9
  124: w1 = *(u8 *)(r10 - 0x8)
  125: if w1 == 0x11 goto +0x3
  126: r9 = 0x0
  127: *(u64 *)(r10 - 0xb0) = r9
  128: goto +0x2
  129: r9 = *(u64 *)(r7 + 0x0)
  130: *(u64 *)(r10 - 0xb0) = r9
  131: r1 = *(u64 *)(r10 - 0xb0)
  132: r9 = r1
  133: r9 |= 0x10
  134: *(u64 *)(r10 - 0xb8) = r9
  135: w1 = *(u8 *)(r10 - 0x7)
  136: if w1 != 0x0 goto +0x2
  137: r2 = 0x0
  138: goto +0x1
  139: r2 = *(u64 *)(r7 + 0x8)
  140: r9 = *(u64 *)(r10 - 0xb8)
  141: r9 |= r2
  142: *(u64 *)(r10 - 0xb8) = r9
  143: r9 = 0x0
  144: w2 = 0x0
  145: *(u64 *)(r10 - 0xc0) = r2
  146: if w1 != 0x0 goto +0x91
  147: r2 = *(u64 *)(r10 - 0xa8)
  148: r1 = r2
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
  160: if r0 != 0x0 goto +0x140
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
  172: w1 = 0x1
  173: *(u64 *)(r10 - 0xc0) = r1
  174: r1 = r6
  175: r2 = 0x1a
  176: r3 = r10
  177: r3 += -0x40
  178: r4 = 0x4
  179: r5 = 0x0
  180: call 0x9
  181: r1 = *(u64 *)(r8 + 0x18)
  182: if r1 == 0x1 goto +0x1
  183: if r0 == 0x0 goto +0x1
  184: *(u64 *)(r8 + 0x18) = r0
  185: r2 = *(u64 *)(r10 - 0xa8)
  186: r1 = r2
  187: w1 &= 0x2
  188: if w1 == 0x0 goto +0x22
  189: *(u32 *)(r10 - 0x48) = 0x0
  190: w1 = *(u32 *)(r7 + 0x20)
  191: *(u32 *)(r10 - 0x50) = w1
  192: r1 = r6
  193: r2 = 0x1e
  194: r3 = r10
  195: r3 += -0x48
  196: r4 = 0x4
  197: call 0x1a
  198: if r0 != 0x0 goto +0x11a
  199: w5 = w9
  200: r1 = r10
  201: r1 += -0x48
  202: r2 = 0x4
  203: r3 = r10
  204: r3 += -0x50
  205: r4 = 0x4
  206: call 0x1c
  207: r9 = r0
  208: if r9 s>= 0x0 goto +0x1
  209: *(u64 *)(r8 + 0x20) = r9
  210: w1 = 0x1
  211: *(u64 *)(r10 - 0xc0) = r1
  212: r1 = r6
  213: r2 = 0x1e
  214: r3 = r10
  215: r3 += -0x50
  216: r4 = 0x4
  217: r5 = 0x0
  218: call 0x9
  219: r1 = *(u64 *)(r8 + 0x18)
  220: if r1 == 0x1 goto +0x1
  221: if r0 == 0x0 goto +0x1
  222: *(u64 *)(r8 + 0x18) = r0
  223: r1 = *(u64 *)(r10 - 0xc0)
  224: if w1 == 0x0 goto +0x15
  225: w1 = *(u8 *)(r10 - 0x8)
  226: if w1 == 0x1 goto +0xa
  227: w2 = *(u32 *)(r10 - 0xc)
  228: r1 = r6
  229: r4 = r9
  230: r3 = 0x0
  231: r5 = *(u64 *)(r10 - 0xb8)
  232: call 0xb
  233: r1 = *(u64 *)(r8 + 0x8)
  234: if r1 == 0x1 goto +0x1
  235: if r0 == 0x0 goto +0x1
  236: *(u64 *)(r8 + 0x8) = r0
  237: r1 = r6
  238: r4 = r9
  239: r2 = 0x18
  240: r3 = 0x0
  241: r5 = 0x0
  242: call 0xa
  243: r1 = r8
  244: r2 = r0
  245: call ChecksumRewrite.Keep
  246: r2 = *(u64 *)(r10 - 0xa8)
  247: r1 = r2
  248: w1 &= 0x20
  249: if w1 == 0x0 goto +0x82
  250: *(u32 *)(r10 - 0x58) = 0x0
  251: r1 = r6
  252: r2 = 0x14
  253: r3 = r10
  254: r3 += -0x58
  255: r4 = 0x4
  256: call 0x1a
  257: if r0 != 0x0 goto +0xdf
  258: w1 = *(u32 *)(r10 - 0x58)
  259: w1 -= 0x10000
  260: *(u32 *)(r10 - 0x60) = w1
  261: r1 = r10
  262: r1 += -0x58
  263: r2 = 0x4
  264: r3 = r10
  265: r3 += -0x60
  266: r4 = 0x4
  267: r5 = 0x0
  268: call 0x1c
  269: if r0 s>= 0x0 goto +0x1
  270: *(u64 *)(r8 + 0x20) = r0
  271: r1 = r6
  272: r4 = r0
  273: r2 = 0x18
  274: r3 = 0x0
  275: r5 = 0x0
  276: call 0xa
  277: r1 = r8
  278: r2 = r0
  279: call ChecksumRewrite.Keep
  280: r1 = r6
  281: r2 = 0x14
  282: r3 = r10
  283: r3 += -0x60
  284: r4 = 0x4
  285: r5 = 0x0
  286: call 0x9
  287: r1 = *(u64 *)(r8 + 0x18)
  288: if r1 == 0x1 goto +0x1
  289: if r0 == 0x0 goto +0x5a
  290: *(u64 *)(r8 + 0x18) = r0
  291: goto +0x58
  292: r2 = *(u64 *)(r10 - 0xa8)
  293: r1 = r2
  294: w1 &= 0x1
  295: if w1 == 0x0 goto +0x22
  296: *(u64 *)(r10 - 0x20) = 0x0
  297: *(u64 *)(r10 - 0x18) = 0x0
  298: r1 = r7
  299: r1 += 0x24
  300: *(u64 *)(r10 - 0xc8) = r1
  301: r1 = r6
  302: r2 = 0x16
  303: r3 = r10
  304: r3 += -0x20
  305: r4 = 0x10
  306: call 0x1a
  307: if r0 != 0x0 goto +0xad
  308: r1 = r10
  309: r1 += -0x20
  310: r2 = 0x10
  311: r3 = *(u64 *)(r10 - 0xc8)
  312: r4 = 0x10
  313: r5 = 0x0
  314: call 0x1c
  315: r9 = r0
  316: if r9 s>= 0x0 goto +0x1
  317: *(u64 *)(r8 + 0x20) = r9
  318: w1 = 0x1
  319: *(u64 *)(r10 - 0xc0) = r1
  320: r5 = *(u64 *)(r7 + 0x10)
  321: r1 = r6
  322: r2 = 0x16
  323: r3 = *(u64 *)(r10 - 0xc8)
  324: r4 = 0x10
  325: call 0x9
  326: r1 = *(u64 *)(r8 + 0x18)
  327: if r1 == 0x1 goto +0x1
  328: if r0 == 0x0 goto +0x1
  329: *(u64 *)(r8 + 0x18) = r0
  330: r2 = *(u64 *)(r10 - 0xa8)
  331: r1 = r2
  332: w1 &= 0x2
  333: if w1 == 0x0 goto +0x22
  334: *(u64 *)(r10 - 0x30) = 0x0
  335: *(u64 *)(r10 - 0x28) = 0x0
  336: r1 = r7
  337: r1 += 0x34
  338: *(u64 *)(r10 - 0xc8) = r1
  339: r1 = r6
  340: r2 = 0x26
  341: r3 = r10
  342: r3 += -0x30
  343: r4 = 0x10
  344: call 0x1a
  345: if r0 != 0x0 goto +0x87
  346: w5 = w9
  347: r1 = r10
  348: r1 += -0x30
  349: r2 = 0x10
  350: r3 = *(u64 *)(r10 - 0xc8)
  351: r4 = 0x10
  352: call 0x1c
  353: r9 = r0
  354: if r9 s>= 0x0 goto +0x1
  355: *(u64 *)(r8 + 0x20) = r9
  356: w1 = 0x1
  357: *(u64 *)(r10 - 0xc0) = r1
  358: r5 = *(u64 *)(r7 + 0x10)
  359: r1 = r6
  360: r2 = 0x26
  361: r3 = *(u64 *)(r10 - 0xc8)
  362: r4 = 0x10
  363: call 0x9
  364: r1 = *(u64 *)(r8 + 0x18)
  365: if r1 == 0x1 goto +0x1
  366: if r0 == 0x0 goto +0x1
  367: *(u64 *)(r8 + 0x18) = r0
  368: r1 = *(u64 *)(r10 - 0xc0)
  369: if w1 == 0x0 goto +0xa
  370: w2 = *(u32 *)(r10 - 0xc)
  371: r1 = r6
  372: r4 = r9
  373: r3 = 0x0
  374: r5 = *(u64 *)(r10 - 0xb8)
  375: call 0xb
  376: r1 = *(u64 *)(r8 + 0x8)
  377: if r1 == 0x1 goto +0x1
  378: if r0 == 0x0 goto +0x1
  379: *(u64 *)(r8 + 0x8) = r0
  380: w1 = *(u8 *)(r10 - 0x8)
  381: if w1 == 0x6 goto +0x4
  382: if w1 == 0x11 goto +0x3
  383: w9 = 0x0
  384: *(u64 *)(r10 - 0xb8) = r9
  385: goto +0x8
  386: r9 = *(u64 *)(r10 - 0xa8)
  387: r1 = r9
  388: w1 &= 0xc
  389: w2 = 0x1
  390: *(u64 *)(r10 - 0xb8) = r2
  391: if w1 > 0x0 goto +0x2
  392: w2 = 0x0
  393: *(u64 *)(r10 - 0xb8) = r2
  394: w1 = *(u8 *)(r10 - 0x6)
  395: if w1 != 0x0 goto +0x2
  396: w9 = 0x0
  397: goto +0x6
  398: r2 = *(u64 *)(r10 - 0xa8)
  399: r1 = r2
  400: w1 &= 0x10
  401: w9 = 0x1
  402: if w1 > 0x0 goto +0x1
  403: w9 = 0x0
  404: r2 = *(u64 *)(r10 - 0xb8)
  405: r1 = r2
  406: w1 |= w9
  407: if w1 == 0x0 goto +0x49
  408: if w9 != 0x0 goto +0x3
  409: w1 = *(u32 *)(r10 - 0x10)
  410: *(u64 *)(r10 - 0xc0) = r1
  411: goto +0x3
  412: w1 = *(u32 *)(r10 - 0x10)
  413: w1 += 0x4
  414: *(u64 *)(r10 - 0xc0) = r1
  415: *(u32 *)(r10 - 0x68) = 0x0
  416: r1 = r6
  417: r2 = *(u64 *)(r10 - 0xc0)
  418: r3 = r10
  419: r3 += -0x68
  420: r4 = 0x4
  421: call 0x1a
  422: if r0 != 0x0 goto +0x3a
  423: w1 = *(u32 *)(r10 - 0x68)
  424: *(u32 *)(r10 - 0x70) = w1
  425: if w9 == 0x0 goto +0x4
  426: w1 &= -0x10000
  427: w2 = *(u16 *)(r7 + 0x48)
  428: w1 |= w2
  429: *(u32 *)(r10 - 0x70) = w1
  430: r9 = *(u64 *)(r10 - 0xb8)
  431: if w9 == 0x0 goto +0x8
  432: r9 = *(u64 *)(r10 - 0xa8)
  433: r2 = r9
  434: w2 &= 0x4
  435: if w2 == 0x0 goto +0x4
  436: w1 &= -0x10000
  437: w2 = *(u16 *)(r7 + 0x44)
  438: w1 |= w2
  439: *(u32 *)(r10 - 0x70) = w1
  440: r9 = *(u64 *)(r10 - 0xb8)
  441: if w9 == 0x0 goto +0x8
  442: r9 = *(u64 *)(r10 - 0xa8)
  443: w9 &= 0x8
  444: if w9 == 0x0 goto +0x5
  445: w1 &= 0xffff
  446: w2 = *(u16 *)(r7 + 0x46)
  447: w2 <<= 0x10
  448: w1 |= w2
  449: *(u32 *)(r10 - 0x70) = w1
  450: r1 = r10
  451: r1 += -0x68
  452: r2 = 0x4
  453: r3 = r10
  454: r3 += -0x70
  455: r4 = 0x4
  456: r5 = 0x0
  457: call 0x1c
  458: if r0 s>= 0x0 goto +0x1
  459: *(u64 *)(r8 + 0x20) = r0
  460: w2 = *(u32 *)(r10 - 0xc)
  461: r1 = r6
  462: r4 = r0
  463: r3 = 0x0
  464: r5 = *(u64 *)(r10 - 0xb0)
  465: call 0xb
  466: r1 = *(u64 *)(r8 + 0x10)
  467: if r1 == 0x1 goto +0x1
  468: if r0 == 0x0 goto +0x1
  469: *(u64 *)(r8 + 0x10) = r0
  470: r1 = r6
  471: r2 = *(u64 *)(r10 - 0xc0)
  472: r3 = r10
  473: r3 += -0x70
  474: r4 = 0x4
  475: r5 = 0x0
  476: call 0x9
  477: r1 = *(u64 *)(r8 + 0x18)
  478: if r1 == 0x1 goto +0x1
  479: if r0 == 0x0 goto +0x1
  480: *(u64 *)(r8 + 0x18) = r0
  481: w0 = 0x0
  482: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 245: Call ChecksumRewrite.Keep
        ; insn 279: Call ChecksumRewrite.Keep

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
