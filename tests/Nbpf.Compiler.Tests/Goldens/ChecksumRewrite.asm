object Nbpf.Compiler.Fixtures.ChecksumRewrite

ChecksumRewrite.Nat:  ; 536 slots, stack 192 bytes (40 spilled)
    0: *(u64 *)(r10 - 0xa0) = r1
    1: *(u32 *)(r10 - 0x98) = 0x0
    2: r1 = map[rule] ll
    4: r2 = r10
    5: r2 += -0x98
    6: call 0x1
    7: *(u64 *)(r10 - 0xa8) = r0
    8: *(u32 *)(r10 - 0x98) = 0x0
    9: r1 = map[results] ll
   11: r2 = r10
   12: r2 += -0x98
   13: call 0x1
   14: *(u64 *)(r10 - 0xb0) = r0
   15: r0 = *(u64 *)(r10 - 0xa8)
   16: if r0 == 0x0 goto +0x205
   17: r0 = *(u64 *)(r10 - 0xb0)
   18: if r0 == 0x0 goto +0x203
   19: *(u64 *)(r10 - 0x10) = 0x0
   20: *(u32 *)(r10 - 0x8) = 0x0
   21: r1 = *(u64 *)(r10 - 0xa0)
   22: r2 = r10
   23: r2 += -0x10
   24: call ChecksumRewrite.Parse
   25: r1 = r0
   26: if w1 != 0x0 goto +0x2
   27: w0 = 0x0
   28: exit
   29: r5 = *(u64 *)(r10 - 0xa8)
   30: w0 = *(u32 *)(r5 + 0x18)
   31: *(u64 *)(r10 - 0xb8) = r0
   32: w1 = *(u8 *)(r10 - 0x8)
   33: if w1 == 0x11 goto +0x4
   34: r1 = 0x0
   35: r0 = r1
   36: *(u64 *)(r10 - 0xc0) = r0
   37: goto +0x4
   38: r0 = *(u64 *)(r10 - 0xa8)
   39: r1 = *(u64 *)(r0 + 0x0)
   40: r0 = r1
   41: *(u64 *)(r10 - 0xc0) = r0
   42: r1 = 0x10
   43: r8 = r1
   44: r0 = *(u64 *)(r10 - 0xc0)
   45: r8 |= r0
   46: w1 = *(u8 *)(r10 - 0x7)
   47: if w1 != 0x0 goto +0x9
   48: w1 = *(u8 *)(r10 - 0x8)
   49: w2 = 0x1
   50: if w1 == 0x1 goto +0x1
   51: w2 = 0x0
   52: w1 = 0x1
   53: if w2 == 0x0 goto +0x1
   54: w1 = 0x0
   55: r7 = r1
   56: goto +0x2
   57: w1 = 0x1
   58: r7 = r1
   59: w1 = *(u8 *)(r10 - 0x7)
   60: if w1 != 0x0 goto +0xbf
   61: r0 = *(u64 *)(r10 - 0xb8)
   62: r1 = r0
   63: w1 &= 0x1
   64: if w1 == 0x0 goto +0x40
   65: *(u32 *)(r10 - 0x38) = 0x0
   66: r0 = *(u64 *)(r10 - 0xa8)
   67: w1 = *(u32 *)(r0 + 0x1c)
   68: *(u32 *)(r10 - 0x40) = w1
   69: r1 = *(u64 *)(r10 - 0xa0)
   70: r2 = 0x1a
   71: r3 = r10
   72: r3 += -0x38
   73: r4 = 0x4
   74: call 0x1a
   75: r1 = r0
   76: if r1 != 0x0 goto +0xad
   77: if w7 == 0x0 goto +0x15
   78: r0 = *(u64 *)(r10 - 0xb0)
   79: r9 = r0
   80: r9 += 0x8
   81: w1 = *(u32 *)(r10 - 0xc)
   82: w2 = *(u32 *)(r10 - 0x38)
   83: w2 = w2
   84: w3 = *(u32 *)(r10 - 0x40)
   85: w3 = w3
   86: r4 = 0x4
   87: r6 = r8
   88: r6 |= r4
   89: r4 = r3
   90: r3 = r2
   91: r2 = r1
   92: r5 = r6
   93: r1 = *(u64 *)(r10 - 0xa0)
   94: call 0xb
   95: r1 = r0
   96: r2 = r1
   97: r1 = r9
   98: call ChecksumRewrite.Keep
   99: w1 = *(u32 *)(r10 - 0x38)
  100: w1 = w1
  101: w2 = *(u32 *)(r10 - 0x40)
  102: w2 = w2
  103: r3 = 0x4
  104: r4 = r2
  105: r5 = r3
  106: r3 = r1
  107: r1 = *(u64 *)(r10 - 0xa0)
  108: r2 = 0x18
  109: call 0xa
  110: r1 = r0
  111: r2 = r1
  112: r1 = *(u64 *)(r10 - 0xb0)
  113: call ChecksumRewrite.Keep
  114: r0 = *(u64 *)(r10 - 0xb0)
  115: r6 = r0
  116: r6 += 0x18
  117: r1 = 0x0
  118: r5 = r1
  119: r1 = *(u64 *)(r10 - 0xa0)
  120: r2 = 0x1a
  121: r3 = r10
  122: r3 += -0x40
  123: r4 = 0x4
  124: call 0x9
  125: r1 = r0
  126: r2 = r1
  127: r1 = r6
  128: call ChecksumRewrite.Keep
  129: r0 = *(u64 *)(r10 - 0xb8)
  130: r1 = r0
  131: w1 &= 0x2
  132: if w1 == 0x0 goto +0x40
  133: *(u32 *)(r10 - 0x48) = 0x0
  134: r0 = *(u64 *)(r10 - 0xa8)
  135: w1 = *(u32 *)(r0 + 0x20)
  136: *(u32 *)(r10 - 0x50) = w1
  137: r1 = *(u64 *)(r10 - 0xa0)
  138: r2 = 0x1e
  139: r3 = r10
  140: r3 += -0x48
  141: r4 = 0x4
  142: call 0x1a
  143: r1 = r0
  144: if r1 != 0x0 goto +0x67
  145: if w7 == 0x0 goto +0x15
  146: r0 = *(u64 *)(r10 - 0xb0)
  147: r6 = r0
  148: r6 += 0x8
  149: w1 = *(u32 *)(r10 - 0xc)
  150: w2 = *(u32 *)(r10 - 0x48)
  151: w2 = w2
  152: w3 = *(u32 *)(r10 - 0x50)
  153: w3 = w3
  154: r4 = 0x4
  155: r7 = r8
  156: r7 |= r4
  157: r4 = r3
  158: r3 = r2
  159: r2 = r1
  160: r5 = r7
  161: r1 = *(u64 *)(r10 - 0xa0)
  162: call 0xb
  163: r1 = r0
  164: r2 = r1
  165: r1 = r6
  166: call ChecksumRewrite.Keep
  167: w1 = *(u32 *)(r10 - 0x48)
  168: w1 = w1
  169: w2 = *(u32 *)(r10 - 0x50)
  170: w2 = w2
  171: r3 = 0x4
  172: r4 = r2
  173: r5 = r3
  174: r3 = r1
  175: r1 = *(u64 *)(r10 - 0xa0)
  176: r2 = 0x18
  177: call 0xa
  178: r1 = r0
  179: r2 = r1
  180: r1 = *(u64 *)(r10 - 0xb0)
  181: call ChecksumRewrite.Keep
  182: r0 = *(u64 *)(r10 - 0xb0)
  183: r6 = r0
  184: r6 += 0x18
  185: r1 = 0x0
  186: r5 = r1
  187: r1 = *(u64 *)(r10 - 0xa0)
  188: r2 = 0x1e
  189: r3 = r10
  190: r3 += -0x50
  191: r4 = 0x4
  192: call 0x9
  193: r1 = r0
  194: r2 = r1
  195: r1 = r6
  196: call ChecksumRewrite.Keep
  197: r0 = *(u64 *)(r10 - 0xb8)
  198: r1 = r0
  199: w1 &= 0x20
  200: if w1 == 0x0 goto +0x91
  201: *(u16 *)(r10 - 0x58) = 0x0
  202: r1 = *(u64 *)(r10 - 0xa0)
  203: r2 = 0x16
  204: r3 = r10
  205: r3 += -0x58
  206: r4 = 0x2
  207: call 0x1a
  208: r1 = r0
  209: if r1 != 0x0 goto +0x24
  210: w1 = *(u16 *)(r10 - 0x58)
  211: w1 -= 0x1
  212: w1 = w1
  213: w1 &= 0xffff
  214: *(u16 *)(r10 - 0x60) = w1
  215: w1 = *(u16 *)(r10 - 0x58)
  216: w1 = w1
  217: w2 = *(u16 *)(r10 - 0x60)
  218: w2 = w2
  219: r3 = 0x2
  220: r4 = r2
  221: r5 = r3
  222: r3 = r1
  223: r1 = *(u64 *)(r10 - 0xa0)
  224: r2 = 0x18
  225: call 0xa
  226: r1 = r0
  227: r2 = r1
  228: r1 = *(u64 *)(r10 - 0xb0)
  229: call ChecksumRewrite.Keep
  230: r0 = *(u64 *)(r10 - 0xb0)
  231: r6 = r0
  232: r6 += 0x18
  233: r1 = 0x0
  234: r5 = r1
  235: r1 = *(u64 *)(r10 - 0xa0)
  236: r2 = 0x16
  237: r3 = r10
  238: r3 += -0x60
  239: r4 = 0x2
  240: call 0x9
  241: r1 = r0
  242: r2 = r1
  243: r1 = r6
  244: call ChecksumRewrite.Keep
  245: goto +0x64
  246: w0 = 0x0
  247: exit
  248: w0 = 0x0
  249: exit
  250: w0 = 0x0
  251: exit
  252: r0 = *(u64 *)(r10 - 0xb8)
  253: r1 = r0
  254: w1 &= 0x1
  255: if w1 == 0x0 goto +0x2b
  256: *(u64 *)(r10 - 0x20) = 0x0
  257: *(u64 *)(r10 - 0x18) = 0x0
  258: r0 = *(u64 *)(r10 - 0xa8)
  259: r6 = r0
  260: r6 += 0x24
  261: r1 = *(u64 *)(r10 - 0xa0)
  262: r2 = 0x16
  263: r3 = r10
  264: r3 += -0x20
  265: r4 = 0x10
  266: call 0x1a
  267: r1 = r0
  268: if r1 != 0x0 goto +0x107
  269: r0 = *(u64 *)(r10 - 0xb0)
  270: r7 = r0
  271: r7 += 0x8
  272: w1 = *(u32 *)(r10 - 0xc)
  273: r2 = r1
  274: r4 = r6
  275: r5 = r8
  276: r1 = *(u64 *)(r10 - 0xa0)
  277: r3 = r10
  278: r3 += -0x20
  279: call ChecksumRewrite.Words
  280: r1 = r0
  281: r2 = r1
  282: r1 = r7
  283: call ChecksumRewrite.Keep
  284: r0 = *(u64 *)(r10 - 0xb0)
  285: r7 = r0
  286: r7 += 0x18
  287: r0 = *(u64 *)(r10 - 0xa8)
  288: r1 = *(u64 *)(r0 + 0x10)
  289: r3 = r6
  290: r5 = r1
  291: r1 = *(u64 *)(r10 - 0xa0)
  292: r2 = 0x16
  293: r4 = 0x10
  294: call 0x9
  295: r1 = r0
  296: r2 = r1
  297: r1 = r7
  298: call ChecksumRewrite.Keep
  299: r0 = *(u64 *)(r10 - 0xb8)
  300: r1 = r0
  301: w1 &= 0x2
  302: if w1 == 0x0 goto +0x2b
  303: *(u64 *)(r10 - 0x30) = 0x0
  304: *(u64 *)(r10 - 0x28) = 0x0
  305: r0 = *(u64 *)(r10 - 0xa8)
  306: r6 = r0
  307: r6 += 0x34
  308: r1 = *(u64 *)(r10 - 0xa0)
  309: r2 = 0x26
  310: r3 = r10
  311: r3 += -0x30
  312: r4 = 0x10
  313: call 0x1a
  314: r1 = r0
  315: if r1 != 0x0 goto +0xd6
  316: r0 = *(u64 *)(r10 - 0xb0)
  317: r7 = r0
  318: r7 += 0x8
  319: w1 = *(u32 *)(r10 - 0xc)
  320: r2 = r1
  321: r4 = r6
  322: r5 = r8
  323: r1 = *(u64 *)(r10 - 0xa0)
  324: r3 = r10
  325: r3 += -0x30
  326: call ChecksumRewrite.Words
  327: r1 = r0
  328: r2 = r1
  329: r1 = r7
  330: call ChecksumRewrite.Keep
  331: r0 = *(u64 *)(r10 - 0xb0)
  332: r7 = r0
  333: r7 += 0x18
  334: r0 = *(u64 *)(r10 - 0xa8)
  335: r1 = *(u64 *)(r0 + 0x10)
  336: r3 = r6
  337: r5 = r1
  338: r1 = *(u64 *)(r10 - 0xa0)
  339: r2 = 0x26
  340: r4 = 0x10
  341: call 0x9
  342: r1 = r0
  343: r2 = r1
  344: r1 = r7
  345: call ChecksumRewrite.Keep
  346: w1 = *(u8 *)(r10 - 0x8)
  347: if w1 == 0x6 goto +0x2
  348: w1 = *(u8 *)(r10 - 0x8)
  349: if w1 != 0x11 goto +0x37
  350: r0 = *(u64 *)(r10 - 0xb8)
  351: r1 = r0
  352: w1 &= 0x4
  353: if w1 == 0x0 goto +0x33
  354: *(u16 *)(r10 - 0x68) = 0x0
  355: r0 = *(u64 *)(r10 - 0xa8)
  356: w1 = *(u16 *)(r0 + 0x44)
  357: *(u16 *)(r10 - 0x70) = w1
  358: w1 = *(u32 *)(r10 - 0x10)
  359: r2 = r1
  360: r1 = *(u64 *)(r10 - 0xa0)
  361: r3 = r10
  362: r3 += -0x68
  363: r4 = 0x2
  364: call 0x1a
  365: r1 = r0
  366: if r1 != 0x0 goto +0xa1
  367: r0 = *(u64 *)(r10 - 0xb0)
  368: r6 = r0
  369: r6 += 0x10
  370: w1 = *(u32 *)(r10 - 0xc)
  371: w2 = *(u16 *)(r10 - 0x68)
  372: w2 = w2
  373: w3 = *(u16 *)(r10 - 0x70)
  374: w3 = w3
  375: r4 = 0x2
  376: r0 = *(u64 *)(r10 - 0xc0)
  377: r7 = r0
  378: r7 |= r4
  379: r4 = r3
  380: r3 = r2
  381: r2 = r1
  382: r5 = r7
  383: r1 = *(u64 *)(r10 - 0xa0)
  384: call 0xb
  385: r1 = r0
  386: r2 = r1
  387: r1 = r6
  388: call ChecksumRewrite.Keep
  389: r0 = *(u64 *)(r10 - 0xb0)
  390: r6 = r0
  391: r6 += 0x18
  392: w1 = *(u32 *)(r10 - 0x10)
  393: r2 = 0x0
  394: r5 = r2
  395: r2 = r1
  396: r1 = *(u64 *)(r10 - 0xa0)
  397: r3 = r10
  398: r3 += -0x70
  399: r4 = 0x2
  400: call 0x9
  401: r1 = r0
  402: r2 = r1
  403: r1 = r6
  404: call ChecksumRewrite.Keep
  405: w1 = *(u8 *)(r10 - 0x8)
  406: if w1 == 0x6 goto +0x2
  407: w1 = *(u8 *)(r10 - 0x8)
  408: if w1 != 0x11 goto +0x39
  409: r0 = *(u64 *)(r10 - 0xb8)
  410: r1 = r0
  411: w1 &= 0x8
  412: if w1 == 0x0 goto +0x35
  413: *(u16 *)(r10 - 0x78) = 0x0
  414: r0 = *(u64 *)(r10 - 0xa8)
  415: w1 = *(u16 *)(r0 + 0x46)
  416: *(u16 *)(r10 - 0x80) = w1
  417: w1 = *(u32 *)(r10 - 0x10)
  418: w1 += 0x2
  419: r2 = r1
  420: r1 = *(u64 *)(r10 - 0xa0)
  421: r3 = r10
  422: r3 += -0x78
  423: r4 = 0x2
  424: call 0x1a
  425: r1 = r0
  426: if r1 != 0x0 goto +0x63
  427: r0 = *(u64 *)(r10 - 0xb0)
  428: r6 = r0
  429: r6 += 0x10
  430: w1 = *(u32 *)(r10 - 0xc)
  431: w2 = *(u16 *)(r10 - 0x78)
  432: w2 = w2
  433: w3 = *(u16 *)(r10 - 0x80)
  434: w3 = w3
  435: r4 = 0x2
  436: r0 = *(u64 *)(r10 - 0xc0)
  437: r7 = r0
  438: r7 |= r4
  439: r4 = r3
  440: r3 = r2
  441: r2 = r1
  442: r5 = r7
  443: r1 = *(u64 *)(r10 - 0xa0)
  444: call 0xb
  445: r1 = r0
  446: r2 = r1
  447: r1 = r6
  448: call ChecksumRewrite.Keep
  449: r0 = *(u64 *)(r10 - 0xb0)
  450: r6 = r0
  451: r6 += 0x18
  452: w1 = *(u32 *)(r10 - 0x10)
  453: w1 += 0x2
  454: r2 = 0x0
  455: r5 = r2
  456: r2 = r1
  457: r1 = *(u64 *)(r10 - 0xa0)
  458: r3 = r10
  459: r3 += -0x80
  460: r4 = 0x2
  461: call 0x9
  462: r1 = r0
  463: r2 = r1
  464: r1 = r6
  465: call ChecksumRewrite.Keep
  466: w1 = *(u8 *)(r10 - 0x6)
  467: if w1 == 0x0 goto +0x36
  468: r0 = *(u64 *)(r10 - 0xb8)
  469: r1 = r0
  470: w1 &= 0x10
  471: if w1 == 0x0 goto +0x32
  472: *(u16 *)(r10 - 0x88) = 0x0
  473: r0 = *(u64 *)(r10 - 0xa8)
  474: w1 = *(u16 *)(r0 + 0x48)
  475: *(u16 *)(r10 - 0x90) = w1
  476: w1 = *(u32 *)(r10 - 0x10)
  477: w1 += 0x4
  478: r2 = r1
  479: r1 = *(u64 *)(r10 - 0xa0)
  480: r3 = r10
  481: r3 += -0x88
  482: r4 = 0x2
  483: call 0x1a
  484: r1 = r0
  485: if r1 != 0x0 goto +0x26
  486: r0 = *(u64 *)(r10 - 0xb0)
  487: r6 = r0
  488: r6 += 0x10
  489: w1 = *(u32 *)(r10 - 0xc)
  490: w2 = *(u16 *)(r10 - 0x88)
  491: w2 = w2
  492: w3 = *(u16 *)(r10 - 0x90)
  493: w3 = w3
  494: r4 = 0x2
  495: r5 = r4
  496: r4 = r3
  497: r3 = r2
  498: r2 = r1
  499: r1 = *(u64 *)(r10 - 0xa0)
  500: call 0xb
  501: r1 = r0
  502: r2 = r1
  503: r1 = r6
  504: call ChecksumRewrite.Keep
  505: r0 = *(u64 *)(r10 - 0xb0)
  506: r6 = r0
  507: r6 += 0x18
  508: w1 = *(u32 *)(r10 - 0x10)
  509: w1 += 0x4
  510: r2 = 0x0
  511: r5 = r2
  512: r2 = r1
  513: r1 = *(u64 *)(r10 - 0xa0)
  514: r3 = r10
  515: r3 += -0x90
  516: r4 = 0x2
  517: call 0x9
  518: r1 = r0
  519: r2 = r1
  520: r1 = r6
  521: call ChecksumRewrite.Keep
  522: w0 = 0x0
  523: exit
  524: w0 = 0x0
  525: exit
  526: w0 = 0x0
  527: exit
  528: w0 = 0x0
  529: exit
  530: w0 = 0x0
  531: exit
  532: w0 = 0x0
  533: exit
  534: w0 = 0x0
  535: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 24: Call ChecksumRewrite.Parse
        ; insn 98: Call ChecksumRewrite.Keep
        ; insn 113: Call ChecksumRewrite.Keep
        ; insn 128: Call ChecksumRewrite.Keep
        ; insn 166: Call ChecksumRewrite.Keep
        ; insn 181: Call ChecksumRewrite.Keep
        ; insn 196: Call ChecksumRewrite.Keep
        ; insn 229: Call ChecksumRewrite.Keep
        ; insn 244: Call ChecksumRewrite.Keep
        ; insn 279: Call ChecksumRewrite.Words
        ; insn 283: Call ChecksumRewrite.Keep
        ; insn 298: Call ChecksumRewrite.Keep
        ; insn 326: Call ChecksumRewrite.Words
        ; insn 330: Call ChecksumRewrite.Keep
        ; insn 345: Call ChecksumRewrite.Keep
        ; insn 388: Call ChecksumRewrite.Keep
        ; insn 404: Call ChecksumRewrite.Keep
        ; insn 448: Call ChecksumRewrite.Keep
        ; insn 465: Call ChecksumRewrite.Keep
        ; insn 504: Call ChecksumRewrite.Keep
        ; insn 521: Call ChecksumRewrite.Keep

ChecksumRewrite.NatByDiff:  ; 528 slots, stack 232 bytes (112 spilled)
    0: *(u64 *)(r10 - 0x80) = r1
    1: *(u32 *)(r10 - 0x78) = 0x0
    2: r1 = map[rule] ll
    4: r2 = r10
    5: r2 += -0x78
    6: call 0x1
    7: *(u64 *)(r10 - 0x88) = r0
    8: *(u32 *)(r10 - 0x78) = 0x0
    9: r1 = map[results] ll
   11: r2 = r10
   12: r2 += -0x78
   13: call 0x1
   14: *(u64 *)(r10 - 0x90) = r0
   15: r0 = *(u64 *)(r10 - 0x88)
   16: if r0 == 0x0 goto +0x1fd
   17: r0 = *(u64 *)(r10 - 0x90)
   18: if r0 == 0x0 goto +0x1fb
   19: *(u64 *)(r10 - 0x10) = 0x0
   20: *(u32 *)(r10 - 0x8) = 0x0
   21: r1 = *(u64 *)(r10 - 0x80)
   22: r2 = r10
   23: r2 += -0x10
   24: call ChecksumRewrite.Parse
   25: r1 = r0
   26: if w1 != 0x0 goto +0x2
   27: w0 = 0x0
   28: exit
   29: r5 = *(u64 *)(r10 - 0x88)
   30: w0 = *(u32 *)(r5 + 0x18)
   31: *(u64 *)(r10 - 0x98) = r0
   32: w1 = *(u8 *)(r10 - 0x8)
   33: if w1 == 0x11 goto +0x4
   34: r1 = 0x0
   35: r0 = r1
   36: *(u64 *)(r10 - 0xa0) = r0
   37: goto +0x4
   38: r0 = *(u64 *)(r10 - 0x88)
   39: r1 = *(u64 *)(r0 + 0x0)
   40: r0 = r1
   41: *(u64 *)(r10 - 0xa0) = r0
   42: r1 = 0x10
   43: r0 = *(u64 *)(r10 - 0xa0)
   44: r1 |= r0
   45: w2 = *(u8 *)(r10 - 0x7)
   46: if w2 != 0x0 goto +0x2
   47: r2 = 0x0
   48: goto +0x3
   49: r0 = *(u64 *)(r10 - 0x88)
   50: r3 = *(u64 *)(r0 + 0x8)
   51: r2 = r3
   52: r0 = r1
   53: *(u64 *)(r10 - 0xa8) = r0
   54: r0 = *(u64 *)(r10 - 0xa8)
   55: r0 |= r2
   56: *(u64 *)(r10 - 0xa8) = r0
   57: r0 = 0x0
   58: *(u64 *)(r10 - 0xb0) = r0
   59: w0 = 0x0
   60: *(u64 *)(r10 - 0xb8) = r0
   61: w1 = *(u8 *)(r10 - 0x7)
   62: if w1 != 0x0 goto +0xcc
   63: r0 = *(u64 *)(r10 - 0x98)
   64: r1 = r0
   65: w1 &= 0x1
   66: if w1 != 0x0 goto +0x6
   67: r5 = *(u64 *)(r10 - 0xb0)
   68: r0 = r5
   69: *(u64 *)(r10 - 0xc0) = r0
   70: r0 = *(u64 *)(r10 - 0xb8)
   71: r8 = r0
   72: goto +0x2e
   73: *(u32 *)(r10 - 0x38) = 0x0
   74: r0 = *(u64 *)(r10 - 0x88)
   75: w1 = *(u32 *)(r0 + 0x1c)
   76: *(u32 *)(r10 - 0x40) = w1
   77: r1 = *(u64 *)(r10 - 0x80)
   78: r2 = 0x1a
   79: r3 = r10
   80: r3 += -0x38
   81: r4 = 0x4
   82: call 0x1a
   83: r1 = r0
   84: if r1 != 0x0 goto +0xb4
   85: r0 = *(u64 *)(r10 - 0xb0)
   86: w1 = w0
   87: r5 = r1
   88: r1 = r10
   89: r1 += -0x38
   90: r2 = 0x4
   91: r3 = r10
   92: r3 += -0x40
   93: r4 = 0x4
   94: call 0x1c
   95: r6 = r0
   96: r1 = 0x0
   97: if r6 s>= r1 goto +0x2
   98: r0 = *(u64 *)(r10 - 0x90)
   99: *(u64 *)(r0 + 0x20) = r6
  100: w7 = 0x1
  101: r0 = *(u64 *)(r10 - 0x90)
  102: r9 = r0
  103: r9 += 0x18
  104: r1 = 0x0
  105: r5 = r1
  106: r1 = *(u64 *)(r10 - 0x80)
  107: r2 = 0x1a
  108: r3 = r10
  109: r3 += -0x40
  110: r4 = 0x4
  111: call 0x9
  112: r1 = r0
  113: r2 = r1
  114: r1 = r9
  115: call ChecksumRewrite.Keep
  116: r0 = r6
  117: *(u64 *)(r10 - 0xc0) = r0
  118: r8 = r7
  119: r0 = *(u64 *)(r10 - 0x98)
  120: r1 = r0
  121: w1 &= 0x2
  122: if w1 != 0x0 goto +0x5
  123: r6 = r8
  124: r5 = *(u64 *)(r10 - 0xc0)
  125: r0 = r5
  126: *(u64 *)(r10 - 0xc8) = r0
  127: goto +0x2e
  128: *(u32 *)(r10 - 0x48) = 0x0
  129: r0 = *(u64 *)(r10 - 0x88)
  130: w1 = *(u32 *)(r0 + 0x20)
  131: *(u32 *)(r10 - 0x50) = w1
  132: r1 = *(u64 *)(r10 - 0x80)
  133: r2 = 0x1e
  134: r3 = r10
  135: r3 += -0x48
  136: r4 = 0x4
  137: call 0x1a
  138: r1 = r0
  139: if r1 != 0x0 goto +0x7b
  140: r0 = *(u64 *)(r10 - 0xc0)
  141: w1 = w0
  142: r5 = r1
  143: r1 = r10
  144: r1 += -0x48
  145: r2 = 0x4
  146: r3 = r10
  147: r3 += -0x50
  148: r4 = 0x4
  149: call 0x1c
  150: r8 = r0
  151: r1 = 0x0
  152: if r8 s>= r1 goto +0x2
  153: r0 = *(u64 *)(r10 - 0x90)
  154: *(u64 *)(r0 + 0x20) = r8
  155: w9 = 0x1
  156: r0 = *(u64 *)(r10 - 0x90)
  157: r7 = r0
  158: r7 += 0x18
  159: r1 = 0x0
  160: r5 = r1
  161: r1 = *(u64 *)(r10 - 0x80)
  162: r2 = 0x1e
  163: r3 = r10
  164: r3 += -0x50
  165: r4 = 0x4
  166: call 0x9
  167: r1 = r0
  168: r2 = r1
  169: r1 = r7
  170: call ChecksumRewrite.Keep
  171: r6 = r9
  172: r0 = r8
  173: *(u64 *)(r10 - 0xc8) = r0
  174: if w6 == 0x0 goto +0x1d
  175: w1 = *(u8 *)(r10 - 0x8)
  176: if w1 == 0x1 goto +0xf
  177: r0 = *(u64 *)(r10 - 0x90)
  178: r6 = r0
  179: r6 += 0x8
  180: w1 = *(u32 *)(r10 - 0xc)
  181: r2 = 0x0
  182: r3 = r2
  183: r2 = r1
  184: r1 = *(u64 *)(r10 - 0x80)
  185: r4 = *(u64 *)(r10 - 0xc8)
  186: r5 = *(u64 *)(r10 - 0xa8)
  187: call 0xb
  188: r1 = r0
  189: r2 = r1
  190: r1 = r6
  191: call ChecksumRewrite.Keep
  192: r1 = 0x0
  193: r2 = 0x0
  194: r3 = r1
  195: r5 = r2
  196: r1 = *(u64 *)(r10 - 0x80)
  197: r2 = 0x18
  198: r4 = *(u64 *)(r10 - 0xc8)
  199: call 0xa
  200: r1 = r0
  201: r2 = r1
  202: r1 = *(u64 *)(r10 - 0x90)
  203: call ChecksumRewrite.Keep
  204: r0 = *(u64 *)(r10 - 0x98)
  205: r1 = r0
  206: w1 &= 0x20
  207: if w1 == 0x0 goto +0xc0
  208: *(u32 *)(r10 - 0x58) = 0x0
  209: r1 = *(u64 *)(r10 - 0x80)
  210: r2 = 0x14
  211: r3 = r10
  212: r3 += -0x58
  213: r4 = 0x4
  214: call 0x1a
  215: r1 = r0
  216: if r1 != 0x0 goto +0x2c
  217: w1 = *(u32 *)(r10 - 0x58)
  218: w1 -= 0x10000
  219: *(u32 *)(r10 - 0x60) = w1
  220: r1 = r10
  221: r1 += -0x58
  222: r2 = 0x4
  223: r3 = r10
  224: r3 += -0x60
  225: r4 = 0x4
  226: r5 = 0x0
  227: call 0x1c
  228: r1 = r0
  229: r2 = 0x0
  230: if r1 s>= r2 goto +0x2
  231: r0 = *(u64 *)(r10 - 0x90)
  232: *(u64 *)(r0 + 0x20) = r1
  233: r2 = 0x0
  234: r3 = 0x0
  235: r4 = r1
  236: r5 = r3
  237: r3 = r2
  238: r1 = *(u64 *)(r10 - 0x80)
  239: r2 = 0x18
  240: call 0xa
  241: r1 = r0
  242: r2 = r1
  243: r1 = *(u64 *)(r10 - 0x90)
  244: call ChecksumRewrite.Keep
  245: r0 = *(u64 *)(r10 - 0x90)
  246: r6 = r0
  247: r6 += 0x18
  248: r1 = 0x0
  249: r5 = r1
  250: r1 = *(u64 *)(r10 - 0x80)
  251: r2 = 0x14
  252: r3 = r10
  253: r3 += -0x60
  254: r4 = 0x4
  255: call 0x9
  256: r1 = r0
  257: r2 = r1
  258: r1 = r6
  259: call ChecksumRewrite.Keep
  260: goto +0x8b
  261: w0 = 0x0
  262: exit
  263: w0 = 0x0
  264: exit
  265: w0 = 0x0
  266: exit
  267: r0 = *(u64 *)(r10 - 0x98)
  268: r1 = r0
  269: w1 &= 0x1
  270: if w1 != 0x0 goto +0x7
  271: r5 = *(u64 *)(r10 - 0xb0)
  272: r0 = r5
  273: *(u64 *)(r10 - 0xd0) = r0
  274: r5 = *(u64 *)(r10 - 0xb8)
  275: r0 = r5
  276: *(u64 *)(r10 - 0xd8) = r0
  277: goto +0x2f
  278: *(u64 *)(r10 - 0x20) = 0x0
  279: *(u64 *)(r10 - 0x18) = 0x0
  280: r0 = *(u64 *)(r10 - 0x88)
  281: r8 = r0
  282: r8 += 0x24
  283: r1 = *(u64 *)(r10 - 0x80)
  284: r2 = 0x16
  285: r3 = r10
  286: r3 += -0x20
  287: r4 = 0x10
  288: call 0x1a
  289: r1 = r0
  290: if r1 != 0x0 goto +0xe9
  291: r0 = *(u64 *)(r10 - 0xb0)
  292: w1 = w0
  293: r3 = r8
  294: r5 = r1
  295: r1 = r10
  296: r1 += -0x20
  297: r2 = 0x10
  298: r4 = 0x10
  299: call 0x1c
  300: r9 = r0
  301: r1 = 0x0
  302: if r9 s>= r1 goto +0x2
  303: r0 = *(u64 *)(r10 - 0x90)
  304: *(u64 *)(r0 + 0x20) = r9
  305: w6 = 0x1
  306: r0 = *(u64 *)(r10 - 0x90)
  307: r7 = r0
  308: r7 += 0x18
  309: r0 = *(u64 *)(r10 - 0x88)
  310: r1 = *(u64 *)(r0 + 0x10)
  311: r3 = r8
  312: r5 = r1
  313: r1 = *(u64 *)(r10 - 0x80)
  314: r2 = 0x16
  315: r4 = 0x10
  316: call 0x9
  317: r1 = r0
  318: r2 = r1
  319: r1 = r7
  320: call ChecksumRewrite.Keep
  321: r0 = r9
  322: *(u64 *)(r10 - 0xd0) = r0
  323: r0 = r6
  324: *(u64 *)(r10 - 0xd8) = r0
  325: r0 = *(u64 *)(r10 - 0x98)
  326: r1 = r0
  327: w1 &= 0x2
  328: if w1 != 0x0 goto +0x7
  329: r5 = *(u64 *)(r10 - 0xd8)
  330: r0 = r5
  331: *(u64 *)(r10 - 0xe0) = r0
  332: r5 = *(u64 *)(r10 - 0xd0)
  333: r0 = r5
  334: *(u64 *)(r10 - 0xe8) = r0
  335: goto +0x2f
  336: *(u64 *)(r10 - 0x30) = 0x0
  337: *(u64 *)(r10 - 0x28) = 0x0
  338: r0 = *(u64 *)(r10 - 0x88)
  339: r8 = r0
  340: r8 += 0x34
  341: r1 = *(u64 *)(r10 - 0x80)
  342: r2 = 0x26
  343: r3 = r10
  344: r3 += -0x30
  345: r4 = 0x10
  346: call 0x1a
  347: r1 = r0
  348: if r1 != 0x0 goto +0xad
  349: r0 = *(u64 *)(r10 - 0xd0)
  350: w1 = w0
  351: r3 = r8
  352: r5 = r1
  353: r1 = r10
  354: r1 += -0x30
  355: r2 = 0x10
  356: r4 = 0x10
  357: call 0x1c
  358: r9 = r0
  359: r1 = 0x0
  360: if r9 s>= r1 goto +0x2
  361: r0 = *(u64 *)(r10 - 0x90)
  362: *(u64 *)(r0 + 0x20) = r9
  363: w7 = 0x1
  364: r0 = *(u64 *)(r10 - 0x90)
  365: r6 = r0
  366: r6 += 0x18
  367: r0 = *(u64 *)(r10 - 0x88)
  368: r1 = *(u64 *)(r0 + 0x10)
  369: r3 = r8
  370: r5 = r1
  371: r1 = *(u64 *)(r10 - 0x80)
  372: r2 = 0x26
  373: r4 = 0x10
  374: call 0x9
  375: r1 = r0
  376: r2 = r1
  377: r1 = r6
  378: call ChecksumRewrite.Keep
  379: r0 = r7
  380: *(u64 *)(r10 - 0xe0) = r0
  381: r0 = r9
  382: *(u64 *)(r10 - 0xe8) = r0
  383: r0 = *(u64 *)(r10 - 0xe0)
  384: if w0 == 0x0 goto +0xf
  385: r0 = *(u64 *)(r10 - 0x90)
  386: r6 = r0
  387: r6 += 0x8
  388: w1 = *(u32 *)(r10 - 0xc)
  389: r2 = 0x0
  390: r3 = r2
  391: r2 = r1
  392: r1 = *(u64 *)(r10 - 0x80)
  393: r4 = *(u64 *)(r10 - 0xe8)
  394: r5 = *(u64 *)(r10 - 0xa8)
  395: call 0xb
  396: r1 = r0
  397: r2 = r1
  398: r1 = r6
  399: call ChecksumRewrite.Keep
  400: w1 = *(u8 *)(r10 - 0x8)
  401: if w1 == 0x6 goto +0x5
  402: w1 = *(u8 *)(r10 - 0x8)
  403: if w1 == 0x11 goto +0x3
  404: w1 = 0x0
  405: r6 = r1
  406: goto +0x7
  407: r0 = *(u64 *)(r10 - 0x98)
  408: r1 = r0
  409: w1 &= 0xc
  410: w2 = 0x1
  411: if w1 > 0x0 goto +0x1
  412: w2 = 0x0
  413: r6 = r2
  414: w1 = *(u8 *)(r10 - 0x6)
  415: if w1 != 0x0 goto +0x3
  416: w1 = 0x0
  417: r7 = r1
  418: goto +0x7
  419: r0 = *(u64 *)(r10 - 0x98)
  420: r1 = r0
  421: w1 &= 0x10
  422: w2 = 0x1
  423: if w1 > 0x0 goto +0x1
  424: w2 = 0x0
  425: r7 = r2
  426: r1 = r6
  427: w1 |= w7
  428: if w1 == 0x0 goto +0x59
  429: if w7 != 0x0 goto +0x3
  430: w1 = *(u32 *)(r10 - 0x10)
  431: r8 = r1
  432: goto +0x3
  433: w1 = *(u32 *)(r10 - 0x10)
  434: w1 += 0x4
  435: r8 = r1
  436: *(u32 *)(r10 - 0x68) = 0x0
  437: r2 = r8
  438: r1 = *(u64 *)(r10 - 0x80)
  439: r3 = r10
  440: r3 += -0x68
  441: r4 = 0x4
  442: call 0x1a
  443: r1 = r0
  444: if r1 != 0x0 goto +0x4b
  445: w1 = *(u32 *)(r10 - 0x68)
  446: *(u32 *)(r10 - 0x70) = w1
  447: if w7 == 0x0 goto +0x6
  448: w1 = *(u32 *)(r10 - 0x70)
  449: w1 &= -0x10000
  450: r0 = *(u64 *)(r10 - 0x88)
  451: w2 = *(u16 *)(r0 + 0x48)
  452: w1 |= w2
  453: *(u32 *)(r10 - 0x70) = w1
  454: if w6 == 0x0 goto +0xa
  455: r0 = *(u64 *)(r10 - 0x98)
  456: r1 = r0
  457: w1 &= 0x4
  458: if w1 == 0x0 goto +0x6
  459: w1 = *(u32 *)(r10 - 0x70)
  460: w1 &= -0x10000
  461: r0 = *(u64 *)(r10 - 0x88)
  462: w2 = *(u16 *)(r0 + 0x44)
  463: w1 |= w2
  464: *(u32 *)(r10 - 0x70) = w1
  465: if w6 == 0x0 goto +0xb
  466: r0 = *(u64 *)(r10 - 0x98)
  467: r1 = r0
  468: w1 &= 0x8
  469: if w1 == 0x0 goto +0x7
  470: w1 = *(u32 *)(r10 - 0x70)
  471: w1 &= 0xffff
  472: r0 = *(u64 *)(r10 - 0x88)
  473: w2 = *(u16 *)(r0 + 0x46)
  474: w2 <<= 0x10
  475: w1 |= w2
  476: *(u32 *)(r10 - 0x70) = w1
  477: r1 = r10
  478: r1 += -0x68
  479: r2 = 0x4
  480: r3 = r10
  481: r3 += -0x70
  482: r4 = 0x4
  483: r5 = 0x0
  484: call 0x1c
  485: r1 = r0
  486: r2 = 0x0
  487: if r1 s>= r2 goto +0x2
  488: r0 = *(u64 *)(r10 - 0x90)
  489: *(u64 *)(r0 + 0x20) = r1
  490: r0 = *(u64 *)(r10 - 0x90)
  491: r6 = r0
  492: r6 += 0x10
  493: w2 = *(u32 *)(r10 - 0xc)
  494: r3 = 0x0
  495: r4 = r1
  496: r1 = *(u64 *)(r10 - 0x80)
  497: r5 = *(u64 *)(r10 - 0xa0)
  498: call 0xb
  499: r1 = r0
  500: r2 = r1
  501: r1 = r6
  502: call ChecksumRewrite.Keep
  503: r0 = *(u64 *)(r10 - 0x90)
  504: r6 = r0
  505: r6 += 0x18
  506: r1 = 0x0
  507: r2 = r8
  508: r5 = r1
  509: r1 = *(u64 *)(r10 - 0x80)
  510: r3 = r10
  511: r3 += -0x70
  512: r4 = 0x4
  513: call 0x9
  514: r1 = r0
  515: r2 = r1
  516: r1 = r6
  517: call ChecksumRewrite.Keep
  518: w0 = 0x0
  519: exit
  520: w0 = 0x0
  521: exit
  522: w0 = 0x0
  523: exit
  524: w0 = 0x0
  525: exit
  526: w0 = 0x0
  527: exit
        ; insn 2: MapFd rule
        ; insn 9: MapFd results
        ; insn 24: Call ChecksumRewrite.Parse
        ; insn 115: Call ChecksumRewrite.Keep
        ; insn 170: Call ChecksumRewrite.Keep
        ; insn 191: Call ChecksumRewrite.Keep
        ; insn 203: Call ChecksumRewrite.Keep
        ; insn 244: Call ChecksumRewrite.Keep
        ; insn 259: Call ChecksumRewrite.Keep
        ; insn 320: Call ChecksumRewrite.Keep
        ; insn 378: Call ChecksumRewrite.Keep
        ; insn 399: Call ChecksumRewrite.Keep
        ; insn 502: Call ChecksumRewrite.Keep
        ; insn 517: Call ChecksumRewrite.Keep

ChecksumRewrite.Errors:  ; 159 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r1 = 0x1
    2: r2 = 0x2
    3: r3 = 0x3
    4: r4 = r2
    5: r5 = r3
    6: r3 = r1
    7: r1 = r6
    8: r2 = 0x18
    9: call 0xa
   10: r1 = r0
   11: r2 = r1
   12: r1 = 0x0
   13: call ChecksumRewrite.Note
   14: r1 = 0x1
   15: r2 = 0x2
   16: r3 = 0x0
   17: r4 = r2
   18: r5 = r3
   19: r3 = r1
   20: r1 = r6
   21: r2 = 0x18
   22: call 0xa
   23: r1 = r0
   24: r2 = r1
   25: r1 = 0x1
   26: call ChecksumRewrite.Note
   27: r1 = 0x1
   28: r2 = 0x2
   29: r3 = 0x2
   30: r4 = r2
   31: r5 = r3
   32: r3 = r1
   33: r1 = r6
   34: r2 = 0x19
   35: call 0xa
   36: r1 = r0
   37: r2 = r1
   38: r1 = 0x2
   39: call ChecksumRewrite.Note
   40: r1 = 0x1
   41: r2 = 0x2
   42: r3 = 0x2
   43: r4 = r2
   44: r5 = r3
   45: r3 = r1
   46: r1 = r6
   47: r2 = 0x7d0
   48: call 0xa
   49: r1 = r0
   50: r2 = r1
   51: r1 = 0x3
   52: call ChecksumRewrite.Note
   53: r1 = 0x1
   54: r2 = 0x2
   55: r3 = 0x2
   56: r4 = r2
   57: r5 = r3
   58: r3 = r1
   59: r1 = r6
   60: r2 = 0x10000
   61: call 0xa
   62: r1 = r0
   63: r2 = r1
   64: r1 = 0x4
   65: call ChecksumRewrite.Note
   66: r1 = 0x1
   67: r2 = 0x2
   68: r3 = 0x12
   69: r4 = r2
   70: r5 = r3
   71: r3 = r1
   72: r1 = r6
   73: r2 = 0x18
   74: call 0xa
   75: r1 = r0
   76: r2 = r1
   77: r1 = 0x5
   78: call ChecksumRewrite.Note
   79: r1 = 0x1
   80: r2 = 0x2
   81: r3 = 0x3
   82: r4 = r2
   83: r5 = r3
   84: r3 = r1
   85: r1 = r6
   86: r2 = 0x32
   87: call 0xb
   88: r1 = r0
   89: r2 = r1
   90: r1 = 0x6
   91: call ChecksumRewrite.Note
   92: r1 = 0x1
   93: r2 = 0x2
   94: r3 = 0x0
   95: r4 = r2
   96: r5 = r3
   97: r3 = r1
   98: r1 = r6
   99: r2 = 0x32
  100: call 0xb
  101: r1 = r0
  102: r2 = r1
  103: r1 = 0x7
  104: call ChecksumRewrite.Note
  105: r1 = 0x1
  106: r2 = 0x2
  107: r3 = 0x2
  108: r4 = r2
  109: r5 = r3
  110: r3 = r1
  111: r1 = r6
  112: r2 = 0x33
  113: call 0xb
  114: r1 = r0
  115: r2 = r1
  116: r1 = 0x8
  117: call ChecksumRewrite.Note
  118: r1 = 0x1
  119: r2 = 0x2
  120: r3 = 0x2
  121: r4 = r2
  122: r5 = r3
  123: r3 = r1
  124: r1 = r6
  125: r2 = 0x7d0
  126: call 0xb
  127: r1 = r0
  128: r2 = r1
  129: r1 = 0x9
  130: call ChecksumRewrite.Note
  131: r1 = 0x1
  132: r2 = 0x2
  133: r3 = 0x2
  134: r4 = r2
  135: r5 = r3
  136: r3 = r1
  137: r1 = r6
  138: r2 = 0x10000
  139: call 0xb
  140: r1 = r0
  141: r2 = r1
  142: r1 = 0xa
  143: call ChecksumRewrite.Note
  144: r1 = 0x1
  145: r2 = 0x2
  146: r3 = 0x102
  147: r4 = r2
  148: r5 = r3
  149: r3 = r1
  150: r1 = r6
  151: r2 = 0x32
  152: call 0xb
  153: r1 = r0
  154: r2 = r1
  155: r1 = 0xb
  156: call ChecksumRewrite.Note
  157: w0 = 0x0
  158: exit
        ; insn 13: Call ChecksumRewrite.Note
        ; insn 26: Call ChecksumRewrite.Note
        ; insn 39: Call ChecksumRewrite.Note
        ; insn 52: Call ChecksumRewrite.Note
        ; insn 65: Call ChecksumRewrite.Note
        ; insn 78: Call ChecksumRewrite.Note
        ; insn 91: Call ChecksumRewrite.Note
        ; insn 104: Call ChecksumRewrite.Note
        ; insn 117: Call ChecksumRewrite.Note
        ; insn 130: Call ChecksumRewrite.Note
        ; insn 143: Call ChecksumRewrite.Note
        ; insn 156: Call ChecksumRewrite.Note

ChecksumRewrite.Parse:  ; 134 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: r7 = r2
    2: *(u16 *)(r10 - 0x8) = 0x0
    3: r1 = r6
    4: r2 = 0xc
    5: r3 = r10
    6: r3 += -0x8
    7: r4 = 0x2
    8: call 0x1a
    9: r1 = r0
   10: if r1 != 0x0 goto +0x79
   11: w1 = *(u16 *)(r10 - 0x8)
   12: w2 = 0x800
   13: w2 = w2
   14: r2 = be16 r2
   15: if w1 != w2 goto +0x1c
   16: *(u8 *)(r10 - 0x18) = 0x0
   17: *(u8 *)(r10 - 0x20) = 0x0
   18: r1 = r6
   19: r2 = 0xe
   20: r3 = r10
   21: r3 += -0x18
   22: r4 = 0x1
   23: call 0x1a
   24: r1 = r0
   25: if r1 != 0x0 goto +0x10
   26: r1 = r6
   27: r2 = 0x17
   28: r3 = r10
   29: r3 += -0x20
   30: r4 = 0x1
   31: call 0x1a
   32: r1 = r0
   33: if r1 != 0x0 goto +0x8
   34: w1 = *(u8 *)(r10 - 0x18)
   35: w1 &= 0xf
   36: w1 *= 0x4
   37: w1 += 0xe
   38: *(u32 *)(r7 + 0x0) = w1
   39: w1 = *(u8 *)(r10 - 0x20)
   40: *(u8 *)(r7 + 0x8) = w1
   41: goto +0x14
   42: w0 = 0x0
   43: exit
   44: w1 = *(u16 *)(r10 - 0x8)
   45: w2 = 0x86dd
   46: w2 = w2
   47: r2 = be16 r2
   48: if w1 != w2 goto +0x51
   49: *(u8 *)(r10 - 0x28) = 0x0
   50: r1 = r6
   51: r2 = 0x14
   52: r3 = r10
   53: r3 += -0x28
   54: r4 = 0x1
   55: call 0x1a
   56: r1 = r0
   57: if r1 != 0x0 goto +0x46
   58: *(u32 *)(r7 + 0x0) = 0x36
   59: w1 = *(u8 *)(r10 - 0x28)
   60: *(u8 *)(r7 + 0x8) = w1
   61: *(u8 *)(r7 + 0x9) = 0x1
   62: w1 = *(u8 *)(r7 + 0x8)
   63: if w1 != 0x6 goto +0x5
   64: w1 = *(u32 *)(r7 + 0x0)
   65: w1 += 0x10
   66: *(u32 *)(r7 + 0x4) = w1
   67: w0 = 0x1
   68: exit
   69: w1 = *(u8 *)(r7 + 0x8)
   70: if w1 != 0x11 goto +0x5
   71: w1 = *(u32 *)(r7 + 0x0)
   72: w1 += 0x6
   73: *(u32 *)(r7 + 0x4) = w1
   74: w0 = 0x1
   75: exit
   76: *(u8 *)(r10 - 0x10) = 0x0
   77: w1 = *(u32 *)(r7 + 0x0)
   78: r2 = r1
   79: r1 = r6
   80: r3 = r10
   81: r3 += -0x10
   82: r4 = 0x1
   83: call 0x1a
   84: r1 = r0
   85: if r1 != 0x0 goto +0x28
   86: w1 = *(u32 *)(r7 + 0x0)
   87: w1 += 0x2
   88: *(u32 *)(r7 + 0x4) = w1
   89: w1 = *(u8 *)(r7 + 0x9)
   90: if w1 != 0x0 goto +0x10
   91: w1 = *(u8 *)(r7 + 0x8)
   92: if w1 != 0x1 goto +0xb
   93: w1 = *(u8 *)(r10 - 0x10)
   94: if w1 == 0x8 goto +0x6
   95: w1 = *(u8 *)(r10 - 0x10)
   96: w2 = 0x1
   97: if w1 == 0x0 goto +0x1
   98: w2 = 0x0
   99: r1 = r2
  100: goto +0x15
  101: w2 = 0x1
  102: r1 = r2
  103: goto +0x12
  104: w2 = 0x0
  105: r1 = r2
  106: goto +0xf
  107: w2 = *(u8 *)(r7 + 0x8)
  108: if w2 != 0x3a goto +0xb
  109: w2 = *(u8 *)(r10 - 0x10)
  110: if w2 == 0x80 goto +0x6
  111: w2 = *(u8 *)(r10 - 0x10)
  112: w3 = 0x1
  113: if w2 == 0x81 goto +0x1
  114: w3 = 0x0
  115: r1 = r3
  116: goto +0x5
  117: w2 = 0x1
  118: r1 = r2
  119: goto +0x2
  120: w2 = 0x0
  121: r1 = r2
  122: *(u8 *)(r7 + 0xa) = w1
  123: w1 = *(u8 *)(r7 + 0xa)
  124: w0 = w1
  125: exit
  126: w0 = 0x0
  127: exit
  128: w0 = 0x0
  129: exit
  130: w0 = 0x0
  131: exit
  132: w0 = 0x0
  133: exit

ChecksumRewrite.Words:  ; 61 slots, stack 16 bytes (16 spilled)
    0: *(u64 *)(r10 - 0x8) = r1
    1: r9 = r2
    2: r6 = r3
    3: r7 = r4
    4: r1 = r5
    5: r2 = 0x4
    6: r0 = r1
    7: *(u64 *)(r10 - 0x10) = r0
    8: r0 = *(u64 *)(r10 - 0x10)
    9: r0 |= r2
   10: *(u64 *)(r10 - 0x10) = r0
   11: w1 = *(u32 *)(r6 + 0x0)
   12: w1 = w1
   13: w2 = *(u32 *)(r7 + 0x0)
   14: w2 = w2
   15: r3 = r1
   16: r4 = r2
   17: r2 = r9
   18: r1 = *(u64 *)(r10 - 0x8)
   19: r5 = *(u64 *)(r10 - 0x10)
   20: call 0xb
   21: r8 = r0
   22: w1 = *(u32 *)(r6 + 0x4)
   23: w1 = w1
   24: w2 = *(u32 *)(r7 + 0x4)
   25: w2 = w2
   26: r3 = r1
   27: r4 = r2
   28: r2 = r9
   29: r1 = *(u64 *)(r10 - 0x8)
   30: r5 = *(u64 *)(r10 - 0x10)
   31: call 0xb
   32: r1 = r0
   33: r8 |= r1
   34: w1 = *(u32 *)(r6 + 0x8)
   35: w1 = w1
   36: w2 = *(u32 *)(r7 + 0x8)
   37: w2 = w2
   38: r3 = r1
   39: r4 = r2
   40: r2 = r9
   41: r1 = *(u64 *)(r10 - 0x8)
   42: r5 = *(u64 *)(r10 - 0x10)
   43: call 0xb
   44: r1 = r0
   45: r8 |= r1
   46: w1 = *(u32 *)(r6 + 0xc)
   47: w1 = w1
   48: w2 = *(u32 *)(r7 + 0xc)
   49: w2 = w2
   50: r3 = r1
   51: r4 = r2
   52: r2 = r9
   53: r1 = *(u64 *)(r10 - 0x8)
   54: r5 = *(u64 *)(r10 - 0x10)
   55: call 0xb
   56: r1 = r0
   57: r2 = r8
   58: r2 |= r1
   59: r0 = r2
   60: exit

ChecksumRewrite.Keep:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r3 = *(u64 *)(r1 + 0x0)
    1: r4 = 0x1
    2: if r3 == r4 goto +0x1
    3: if r2 == 0x0 goto +0x1
    4: *(u64 *)(r1 + 0x0) = r2
    5: r0 = 0x0
    6: exit

ChecksumRewrite.Note:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[errors] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd errors
