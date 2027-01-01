object Nbpf.Compiler.Fixtures.UsdtProbes

UsdtProbes.ReadArgs:  ; 746 slots, stack 144 bytes (0 spilled)
    0: r6 = r1
    1: r1 = global[Hits] ll
    3: r1 = *(u64 *)(r1 + 0x0)
    4: r1 += 0x1
    5: r2 = global[Hits] ll
    7: *(u64 *)(r2 + 0x0) = r1
    8: r1 = r6
    9: call 0xae
   10: *(u32 *)(r10 - 0x90) = w0
   11: r1 = map[__bpf_usdt_specs] ll
   13: r2 = r10
   14: r2 += -0x90
   15: call 0x1
   16: if r0 == 0x0 goto +0x2
   17: r1 = *(u64 *)(r0 + 0x120)
   18: goto +0x1
   19: r1 = 0x0
   20: r2 = global[Cookie] ll
   22: *(u64 *)(r2 + 0x0) = r1
   23: r1 = r6
   24: call 0xae
   25: *(u32 *)(r10 - 0x90) = w0
   26: r1 = map[__bpf_usdt_specs] ll
   28: r2 = r10
   29: r2 += -0x90
   30: call 0x1
   31: if r0 == 0x0 goto +0x4
   32: w1 = *(u16 *)(r0 + 0x128)
   33: w1 <<= 0x10
   34: w1 s>>= 0x10
   35: goto +0x1
   36: w1 = 0x0
   37: r2 = global[Count] ll
   39: *(u32 *)(r2 + 0x0) = w1
   40: *(u64 *)(r10 - 0x8) = 0x0
   41: r1 = r6
   42: call 0xae
   43: *(u32 *)(r10 - 0x90) = w0
   44: r1 = map[__bpf_usdt_specs] ll
   46: r2 = r10
   47: r2 += -0x90
   48: call 0x1
   49: r7 = r0
   50: if r7 == 0x0 goto +0x48
   51: w1 = *(u16 *)(r7 + 0x128)
   52: w1 <<= 0x10
   53: w1 s>>= 0x10
   54: if w1 s<= 0x0 goto +0x44
   55: w9 = *(u8 *)(r7 + 0x8)
   56: *(u64 *)(r10 - 0x10) = 0x0
   57: if w9 != 0x0 goto +0x3
   58: r1 = *(u64 *)(r7 + 0x0)
   59: *(u64 *)(r10 - 0x10) = r1
   60: goto +0x2a
   61: r1 = r9
   62: w1 -= 0x1
   63: if w1 > 0x2 goto +0x2
   64: w1 = 0x1
   65: goto +0x1
   66: w1 = 0x0
   67: if w1 == 0x0 goto +0x37
   68: w1 = *(u16 *)(r7 + 0xe)
   69: r3 = r6
   70: r3 += r1
   71: r1 = r10
   72: r1 += -0x10
   73: r2 = 0x8
   74: call 0x71
   75: if r0 != 0x0 goto +0x2f
   76: if w9 != 0x3 goto +0x11
   77: *(u64 *)(r10 - 0x18) = 0x0
   78: w1 = *(u16 *)(r7 + 0xa)
   79: w1 &= 0xfff
   80: r3 = r6
   81: r3 += r1
   82: r1 = r10
   83: r1 += -0x18
   84: r2 = 0x8
   85: call 0x71
   86: if r0 != 0x0 goto +0x24
   87: r1 = *(u64 *)(r10 - 0x10)
   88: r2 = *(u64 *)(r10 - 0x18)
   89: w3 = *(u16 *)(r7 + 0xa)
   90: w3 s>>= 0xc
   91: r2 <<= r3
   92: r1 += r2
   93: *(u64 *)(r10 - 0x10) = r1
   94: if w9 == 0x1 goto +0x8
   95: r3 = *(u64 *)(r10 - 0x10)
   96: r1 = *(u64 *)(r7 + 0x0)
   97: r3 += r1
   98: r1 = r10
   99: r1 += -0x10
  100: r2 = 0x8
  101: call 0x70
  102: if r0 != 0x0 goto +0x14
  103: w1 = *(u8 *)(r7 + 0x11)
  104: w1 <<= 0x18
  105: w1 s>>= 0x18
  106: r2 = *(u64 *)(r10 - 0x10)
  107: r3 = r1
  108: w3 &= 0x3f
  109: r2 <<= r3
  110: *(u64 *)(r10 - 0x10) = r2
  111: w2 = *(u8 *)(r7 + 0x10)
  112: if w2 != 0x0 goto +0x4
  113: r2 = *(u64 *)(r10 - 0x10)
  114: w1 &= 0x3f
  115: r2 >>= r1
  116: goto +0x3
  117: r2 = *(u64 *)(r10 - 0x10)
  118: w1 &= 0x3f
  119: r2 s>>= r1
  120: *(u64 *)(r10 - 0x8) = r2
  121: w8 = 0x1
  122: goto +0x1
  123: w8 = 0x0
  124: r3 = *(u64 *)(r10 - 0x8)
  125: r2 = r8
  126: r1 = 0x0
  127: call UsdtProbes.Record
  128: *(u64 *)(r10 - 0x8) = 0x0
  129: r1 = r6
  130: call 0xae
  131: *(u32 *)(r10 - 0x90) = w0
  132: r1 = map[__bpf_usdt_specs] ll
  134: r2 = r10
  135: r2 += -0x90
  136: call 0x1
  137: r7 = r0
  138: if r7 == 0x0 goto +0x48
  139: w1 = *(u16 *)(r7 + 0x128)
  140: w1 <<= 0x10
  141: w1 s>>= 0x10
  142: if w1 s<= 0x1 goto +0x44
  143: w9 = *(u8 *)(r7 + 0x20)
  144: *(u64 *)(r10 - 0x20) = 0x0
  145: if w9 != 0x0 goto +0x3
  146: r1 = *(u64 *)(r7 + 0x18)
  147: *(u64 *)(r10 - 0x20) = r1
  148: goto +0x2a
  149: r1 = r9
  150: w1 -= 0x1
  151: if w1 > 0x2 goto +0x2
  152: w1 = 0x1
  153: goto +0x1
  154: w1 = 0x0
  155: if w1 == 0x0 goto +0x37
  156: w1 = *(u16 *)(r7 + 0x26)
  157: r3 = r6
  158: r3 += r1
  159: r1 = r10
  160: r1 += -0x20
  161: r2 = 0x8
  162: call 0x71
  163: if r0 != 0x0 goto +0x2f
  164: if w9 != 0x3 goto +0x11
  165: *(u64 *)(r10 - 0x28) = 0x0
  166: w1 = *(u16 *)(r7 + 0x22)
  167: w1 &= 0xfff
  168: r3 = r6
  169: r3 += r1
  170: r1 = r10
  171: r1 += -0x28
  172: r2 = 0x8
  173: call 0x71
  174: if r0 != 0x0 goto +0x24
  175: r1 = *(u64 *)(r10 - 0x20)
  176: r2 = *(u64 *)(r10 - 0x28)
  177: w3 = *(u16 *)(r7 + 0x22)
  178: w3 s>>= 0xc
  179: r2 <<= r3
  180: r1 += r2
  181: *(u64 *)(r10 - 0x20) = r1
  182: if w9 == 0x1 goto +0x8
  183: r3 = *(u64 *)(r10 - 0x20)
  184: r1 = *(u64 *)(r7 + 0x18)
  185: r3 += r1
  186: r1 = r10
  187: r1 += -0x20
  188: r2 = 0x8
  189: call 0x70
  190: if r0 != 0x0 goto +0x14
  191: w1 = *(u8 *)(r7 + 0x29)
  192: w1 <<= 0x18
  193: w1 s>>= 0x18
  194: r2 = *(u64 *)(r10 - 0x20)
  195: r3 = r1
  196: w3 &= 0x3f
  197: r2 <<= r3
  198: *(u64 *)(r10 - 0x20) = r2
  199: w2 = *(u8 *)(r7 + 0x28)
  200: if w2 != 0x0 goto +0x4
  201: r2 = *(u64 *)(r10 - 0x20)
  202: w1 &= 0x3f
  203: r2 >>= r1
  204: goto +0x3
  205: r2 = *(u64 *)(r10 - 0x20)
  206: w1 &= 0x3f
  207: r2 s>>= r1
  208: *(u64 *)(r10 - 0x8) = r2
  209: w8 = 0x1
  210: goto +0x1
  211: w8 = 0x0
  212: r3 = *(u64 *)(r10 - 0x8)
  213: r2 = r8
  214: r1 = 0x1
  215: call UsdtProbes.Record
  216: *(u64 *)(r10 - 0x8) = 0x0
  217: r1 = r6
  218: call 0xae
  219: *(u32 *)(r10 - 0x90) = w0
  220: r1 = map[__bpf_usdt_specs] ll
  222: r2 = r10
  223: r2 += -0x90
  224: call 0x1
  225: r7 = r0
  226: if r7 == 0x0 goto +0x48
  227: w1 = *(u16 *)(r7 + 0x128)
  228: w1 <<= 0x10
  229: w1 s>>= 0x10
  230: if w1 s<= 0x2 goto +0x44
  231: w9 = *(u8 *)(r7 + 0x38)
  232: *(u64 *)(r10 - 0x30) = 0x0
  233: if w9 != 0x0 goto +0x3
  234: r1 = *(u64 *)(r7 + 0x30)
  235: *(u64 *)(r10 - 0x30) = r1
  236: goto +0x2a
  237: r1 = r9
  238: w1 -= 0x1
  239: if w1 > 0x2 goto +0x2
  240: w1 = 0x1
  241: goto +0x1
  242: w1 = 0x0
  243: if w1 == 0x0 goto +0x37
  244: w1 = *(u16 *)(r7 + 0x3e)
  245: r3 = r6
  246: r3 += r1
  247: r1 = r10
  248: r1 += -0x30
  249: r2 = 0x8
  250: call 0x71
  251: if r0 != 0x0 goto +0x2f
  252: if w9 != 0x3 goto +0x11
  253: *(u64 *)(r10 - 0x38) = 0x0
  254: w1 = *(u16 *)(r7 + 0x3a)
  255: w1 &= 0xfff
  256: r3 = r6
  257: r3 += r1
  258: r1 = r10
  259: r1 += -0x38
  260: r2 = 0x8
  261: call 0x71
  262: if r0 != 0x0 goto +0x24
  263: r1 = *(u64 *)(r10 - 0x30)
  264: r2 = *(u64 *)(r10 - 0x38)
  265: w3 = *(u16 *)(r7 + 0x3a)
  266: w3 s>>= 0xc
  267: r2 <<= r3
  268: r1 += r2
  269: *(u64 *)(r10 - 0x30) = r1
  270: if w9 == 0x1 goto +0x8
  271: r3 = *(u64 *)(r10 - 0x30)
  272: r1 = *(u64 *)(r7 + 0x30)
  273: r3 += r1
  274: r1 = r10
  275: r1 += -0x30
  276: r2 = 0x8
  277: call 0x70
  278: if r0 != 0x0 goto +0x14
  279: w1 = *(u8 *)(r7 + 0x41)
  280: w1 <<= 0x18
  281: w1 s>>= 0x18
  282: r2 = *(u64 *)(r10 - 0x30)
  283: r3 = r1
  284: w3 &= 0x3f
  285: r2 <<= r3
  286: *(u64 *)(r10 - 0x30) = r2
  287: w2 = *(u8 *)(r7 + 0x40)
  288: if w2 != 0x0 goto +0x4
  289: r2 = *(u64 *)(r10 - 0x30)
  290: w1 &= 0x3f
  291: r2 >>= r1
  292: goto +0x3
  293: r2 = *(u64 *)(r10 - 0x30)
  294: w1 &= 0x3f
  295: r2 s>>= r1
  296: *(u64 *)(r10 - 0x8) = r2
  297: w8 = 0x1
  298: goto +0x1
  299: w8 = 0x0
  300: r3 = *(u64 *)(r10 - 0x8)
  301: r2 = r8
  302: r1 = 0x2
  303: call UsdtProbes.Record
  304: *(u64 *)(r10 - 0x8) = 0x0
  305: r1 = r6
  306: call 0xae
  307: *(u32 *)(r10 - 0x90) = w0
  308: r1 = map[__bpf_usdt_specs] ll
  310: r2 = r10
  311: r2 += -0x90
  312: call 0x1
  313: r7 = r0
  314: if r7 == 0x0 goto +0x48
  315: w1 = *(u16 *)(r7 + 0x128)
  316: w1 <<= 0x10
  317: w1 s>>= 0x10
  318: if w1 s<= 0x3 goto +0x44
  319: w9 = *(u8 *)(r7 + 0x50)
  320: *(u64 *)(r10 - 0x40) = 0x0
  321: if w9 != 0x0 goto +0x3
  322: r1 = *(u64 *)(r7 + 0x48)
  323: *(u64 *)(r10 - 0x40) = r1
  324: goto +0x2a
  325: r1 = r9
  326: w1 -= 0x1
  327: if w1 > 0x2 goto +0x2
  328: w1 = 0x1
  329: goto +0x1
  330: w1 = 0x0
  331: if w1 == 0x0 goto +0x37
  332: w1 = *(u16 *)(r7 + 0x56)
  333: r3 = r6
  334: r3 += r1
  335: r1 = r10
  336: r1 += -0x40
  337: r2 = 0x8
  338: call 0x71
  339: if r0 != 0x0 goto +0x2f
  340: if w9 != 0x3 goto +0x11
  341: *(u64 *)(r10 - 0x48) = 0x0
  342: w1 = *(u16 *)(r7 + 0x52)
  343: w1 &= 0xfff
  344: r3 = r6
  345: r3 += r1
  346: r1 = r10
  347: r1 += -0x48
  348: r2 = 0x8
  349: call 0x71
  350: if r0 != 0x0 goto +0x24
  351: r1 = *(u64 *)(r10 - 0x40)
  352: r2 = *(u64 *)(r10 - 0x48)
  353: w3 = *(u16 *)(r7 + 0x52)
  354: w3 s>>= 0xc
  355: r2 <<= r3
  356: r1 += r2
  357: *(u64 *)(r10 - 0x40) = r1
  358: if w9 == 0x1 goto +0x8
  359: r3 = *(u64 *)(r10 - 0x40)
  360: r1 = *(u64 *)(r7 + 0x48)
  361: r3 += r1
  362: r1 = r10
  363: r1 += -0x40
  364: r2 = 0x8
  365: call 0x70
  366: if r0 != 0x0 goto +0x14
  367: w1 = *(u8 *)(r7 + 0x59)
  368: w1 <<= 0x18
  369: w1 s>>= 0x18
  370: r2 = *(u64 *)(r10 - 0x40)
  371: r3 = r1
  372: w3 &= 0x3f
  373: r2 <<= r3
  374: *(u64 *)(r10 - 0x40) = r2
  375: w2 = *(u8 *)(r7 + 0x58)
  376: if w2 != 0x0 goto +0x4
  377: r2 = *(u64 *)(r10 - 0x40)
  378: w1 &= 0x3f
  379: r2 >>= r1
  380: goto +0x3
  381: r2 = *(u64 *)(r10 - 0x40)
  382: w1 &= 0x3f
  383: r2 s>>= r1
  384: *(u64 *)(r10 - 0x8) = r2
  385: w8 = 0x1
  386: goto +0x1
  387: w8 = 0x0
  388: r3 = *(u64 *)(r10 - 0x8)
  389: r2 = r8
  390: r1 = 0x3
  391: call UsdtProbes.Record
  392: *(u64 *)(r10 - 0x8) = 0x0
  393: r1 = r6
  394: call 0xae
  395: *(u32 *)(r10 - 0x90) = w0
  396: r1 = map[__bpf_usdt_specs] ll
  398: r2 = r10
  399: r2 += -0x90
  400: call 0x1
  401: r7 = r0
  402: if r7 == 0x0 goto +0x48
  403: w1 = *(u16 *)(r7 + 0x128)
  404: w1 <<= 0x10
  405: w1 s>>= 0x10
  406: if w1 s<= 0x4 goto +0x44
  407: w9 = *(u8 *)(r7 + 0x68)
  408: *(u64 *)(r10 - 0x50) = 0x0
  409: if w9 != 0x0 goto +0x3
  410: r1 = *(u64 *)(r7 + 0x60)
  411: *(u64 *)(r10 - 0x50) = r1
  412: goto +0x2a
  413: r1 = r9
  414: w1 -= 0x1
  415: if w1 > 0x2 goto +0x2
  416: w1 = 0x1
  417: goto +0x1
  418: w1 = 0x0
  419: if w1 == 0x0 goto +0x37
  420: w1 = *(u16 *)(r7 + 0x6e)
  421: r3 = r6
  422: r3 += r1
  423: r1 = r10
  424: r1 += -0x50
  425: r2 = 0x8
  426: call 0x71
  427: if r0 != 0x0 goto +0x2f
  428: if w9 != 0x3 goto +0x11
  429: *(u64 *)(r10 - 0x58) = 0x0
  430: w1 = *(u16 *)(r7 + 0x6a)
  431: w1 &= 0xfff
  432: r3 = r6
  433: r3 += r1
  434: r1 = r10
  435: r1 += -0x58
  436: r2 = 0x8
  437: call 0x71
  438: if r0 != 0x0 goto +0x24
  439: r1 = *(u64 *)(r10 - 0x50)
  440: r2 = *(u64 *)(r10 - 0x58)
  441: w3 = *(u16 *)(r7 + 0x6a)
  442: w3 s>>= 0xc
  443: r2 <<= r3
  444: r1 += r2
  445: *(u64 *)(r10 - 0x50) = r1
  446: if w9 == 0x1 goto +0x8
  447: r3 = *(u64 *)(r10 - 0x50)
  448: r1 = *(u64 *)(r7 + 0x60)
  449: r3 += r1
  450: r1 = r10
  451: r1 += -0x50
  452: r2 = 0x8
  453: call 0x70
  454: if r0 != 0x0 goto +0x14
  455: w1 = *(u8 *)(r7 + 0x71)
  456: w1 <<= 0x18
  457: w1 s>>= 0x18
  458: r2 = *(u64 *)(r10 - 0x50)
  459: r3 = r1
  460: w3 &= 0x3f
  461: r2 <<= r3
  462: *(u64 *)(r10 - 0x50) = r2
  463: w2 = *(u8 *)(r7 + 0x70)
  464: if w2 != 0x0 goto +0x4
  465: r2 = *(u64 *)(r10 - 0x50)
  466: w1 &= 0x3f
  467: r2 >>= r1
  468: goto +0x3
  469: r2 = *(u64 *)(r10 - 0x50)
  470: w1 &= 0x3f
  471: r2 s>>= r1
  472: *(u64 *)(r10 - 0x8) = r2
  473: w8 = 0x1
  474: goto +0x1
  475: w8 = 0x0
  476: r3 = *(u64 *)(r10 - 0x8)
  477: r2 = r8
  478: r1 = 0x4
  479: call UsdtProbes.Record
  480: *(u64 *)(r10 - 0x8) = 0x0
  481: r1 = r6
  482: call 0xae
  483: *(u32 *)(r10 - 0x90) = w0
  484: r1 = map[__bpf_usdt_specs] ll
  486: r2 = r10
  487: r2 += -0x90
  488: call 0x1
  489: r7 = r0
  490: if r7 == 0x0 goto +0x48
  491: w1 = *(u16 *)(r7 + 0x128)
  492: w1 <<= 0x10
  493: w1 s>>= 0x10
  494: if w1 s<= 0x5 goto +0x44
  495: w9 = *(u8 *)(r7 + 0x80)
  496: *(u64 *)(r10 - 0x60) = 0x0
  497: if w9 != 0x0 goto +0x3
  498: r1 = *(u64 *)(r7 + 0x78)
  499: *(u64 *)(r10 - 0x60) = r1
  500: goto +0x2a
  501: r1 = r9
  502: w1 -= 0x1
  503: if w1 > 0x2 goto +0x2
  504: w1 = 0x1
  505: goto +0x1
  506: w1 = 0x0
  507: if w1 == 0x0 goto +0x37
  508: w1 = *(u16 *)(r7 + 0x86)
  509: r3 = r6
  510: r3 += r1
  511: r1 = r10
  512: r1 += -0x60
  513: r2 = 0x8
  514: call 0x71
  515: if r0 != 0x0 goto +0x2f
  516: if w9 != 0x3 goto +0x11
  517: *(u64 *)(r10 - 0x68) = 0x0
  518: w1 = *(u16 *)(r7 + 0x82)
  519: w1 &= 0xfff
  520: r3 = r6
  521: r3 += r1
  522: r1 = r10
  523: r1 += -0x68
  524: r2 = 0x8
  525: call 0x71
  526: if r0 != 0x0 goto +0x24
  527: r1 = *(u64 *)(r10 - 0x60)
  528: r2 = *(u64 *)(r10 - 0x68)
  529: w3 = *(u16 *)(r7 + 0x82)
  530: w3 s>>= 0xc
  531: r2 <<= r3
  532: r1 += r2
  533: *(u64 *)(r10 - 0x60) = r1
  534: if w9 == 0x1 goto +0x8
  535: r3 = *(u64 *)(r10 - 0x60)
  536: r1 = *(u64 *)(r7 + 0x78)
  537: r3 += r1
  538: r1 = r10
  539: r1 += -0x60
  540: r2 = 0x8
  541: call 0x70
  542: if r0 != 0x0 goto +0x14
  543: w1 = *(u8 *)(r7 + 0x89)
  544: w1 <<= 0x18
  545: w1 s>>= 0x18
  546: r2 = *(u64 *)(r10 - 0x60)
  547: r3 = r1
  548: w3 &= 0x3f
  549: r2 <<= r3
  550: *(u64 *)(r10 - 0x60) = r2
  551: w2 = *(u8 *)(r7 + 0x88)
  552: if w2 != 0x0 goto +0x4
  553: r2 = *(u64 *)(r10 - 0x60)
  554: w1 &= 0x3f
  555: r2 >>= r1
  556: goto +0x3
  557: r2 = *(u64 *)(r10 - 0x60)
  558: w1 &= 0x3f
  559: r2 s>>= r1
  560: *(u64 *)(r10 - 0x8) = r2
  561: w8 = 0x1
  562: goto +0x1
  563: w8 = 0x0
  564: r3 = *(u64 *)(r10 - 0x8)
  565: r2 = r8
  566: r1 = 0x5
  567: call UsdtProbes.Record
  568: *(u64 *)(r10 - 0x8) = 0x0
  569: r1 = r6
  570: call 0xae
  571: *(u32 *)(r10 - 0x90) = w0
  572: r1 = map[__bpf_usdt_specs] ll
  574: r2 = r10
  575: r2 += -0x90
  576: call 0x1
  577: r7 = r0
  578: if r7 == 0x0 goto +0x48
  579: w1 = *(u16 *)(r7 + 0x128)
  580: w1 <<= 0x10
  581: w1 s>>= 0x10
  582: if w1 s<= 0x6 goto +0x44
  583: w9 = *(u8 *)(r7 + 0x98)
  584: *(u64 *)(r10 - 0x70) = 0x0
  585: if w9 != 0x0 goto +0x3
  586: r1 = *(u64 *)(r7 + 0x90)
  587: *(u64 *)(r10 - 0x70) = r1
  588: goto +0x2a
  589: r1 = r9
  590: w1 -= 0x1
  591: if w1 > 0x2 goto +0x2
  592: w1 = 0x1
  593: goto +0x1
  594: w1 = 0x0
  595: if w1 == 0x0 goto +0x37
  596: w1 = *(u16 *)(r7 + 0x9e)
  597: r3 = r6
  598: r3 += r1
  599: r1 = r10
  600: r1 += -0x70
  601: r2 = 0x8
  602: call 0x71
  603: if r0 != 0x0 goto +0x2f
  604: if w9 != 0x3 goto +0x11
  605: *(u64 *)(r10 - 0x78) = 0x0
  606: w1 = *(u16 *)(r7 + 0x9a)
  607: w1 &= 0xfff
  608: r3 = r6
  609: r3 += r1
  610: r1 = r10
  611: r1 += -0x78
  612: r2 = 0x8
  613: call 0x71
  614: if r0 != 0x0 goto +0x24
  615: r1 = *(u64 *)(r10 - 0x70)
  616: r2 = *(u64 *)(r10 - 0x78)
  617: w3 = *(u16 *)(r7 + 0x9a)
  618: w3 s>>= 0xc
  619: r2 <<= r3
  620: r1 += r2
  621: *(u64 *)(r10 - 0x70) = r1
  622: if w9 == 0x1 goto +0x8
  623: r3 = *(u64 *)(r10 - 0x70)
  624: r1 = *(u64 *)(r7 + 0x90)
  625: r3 += r1
  626: r1 = r10
  627: r1 += -0x70
  628: r2 = 0x8
  629: call 0x70
  630: if r0 != 0x0 goto +0x14
  631: w1 = *(u8 *)(r7 + 0xa1)
  632: w1 <<= 0x18
  633: w1 s>>= 0x18
  634: r2 = *(u64 *)(r10 - 0x70)
  635: r3 = r1
  636: w3 &= 0x3f
  637: r2 <<= r3
  638: *(u64 *)(r10 - 0x70) = r2
  639: w2 = *(u8 *)(r7 + 0xa0)
  640: if w2 != 0x0 goto +0x4
  641: r2 = *(u64 *)(r10 - 0x70)
  642: w1 &= 0x3f
  643: r2 >>= r1
  644: goto +0x3
  645: r2 = *(u64 *)(r10 - 0x70)
  646: w1 &= 0x3f
  647: r2 s>>= r1
  648: *(u64 *)(r10 - 0x8) = r2
  649: w8 = 0x1
  650: goto +0x1
  651: w8 = 0x0
  652: r3 = *(u64 *)(r10 - 0x8)
  653: r2 = r8
  654: r1 = 0x6
  655: call UsdtProbes.Record
  656: *(u64 *)(r10 - 0x8) = 0x0
  657: r1 = r6
  658: call 0xae
  659: *(u32 *)(r10 - 0x90) = w0
  660: r1 = map[__bpf_usdt_specs] ll
  662: r2 = r10
  663: r2 += -0x90
  664: call 0x1
  665: r7 = r0
  666: if r7 == 0x0 goto +0x48
  667: w1 = *(u16 *)(r7 + 0x128)
  668: w1 <<= 0x10
  669: w1 s>>= 0x10
  670: if w1 s<= 0x7 goto +0x44
  671: w9 = *(u8 *)(r7 + 0xb0)
  672: *(u64 *)(r10 - 0x80) = 0x0
  673: if w9 != 0x0 goto +0x3
  674: r1 = *(u64 *)(r7 + 0xa8)
  675: *(u64 *)(r10 - 0x80) = r1
  676: goto +0x2a
  677: r1 = r9
  678: w1 -= 0x1
  679: if w1 > 0x2 goto +0x2
  680: w1 = 0x1
  681: goto +0x1
  682: w1 = 0x0
  683: if w1 == 0x0 goto +0x37
  684: w1 = *(u16 *)(r7 + 0xb6)
  685: r3 = r6
  686: r3 += r1
  687: r1 = r10
  688: r1 += -0x80
  689: r2 = 0x8
  690: call 0x71
  691: if r0 != 0x0 goto +0x2f
  692: if w9 != 0x3 goto +0x11
  693: *(u64 *)(r10 - 0x88) = 0x0
  694: w1 = *(u16 *)(r7 + 0xb2)
  695: w1 &= 0xfff
  696: r6 += r1
  697: r3 = r6
  698: r1 = r10
  699: r1 += -0x88
  700: r2 = 0x8
  701: call 0x71
  702: if r0 != 0x0 goto +0x24
  703: r1 = *(u64 *)(r10 - 0x80)
  704: r2 = *(u64 *)(r10 - 0x88)
  705: w3 = *(u16 *)(r7 + 0xb2)
  706: w3 s>>= 0xc
  707: r2 <<= r3
  708: r1 += r2
  709: *(u64 *)(r10 - 0x80) = r1
  710: if w9 == 0x1 goto +0x8
  711: r3 = *(u64 *)(r10 - 0x80)
  712: r1 = *(u64 *)(r7 + 0xa8)
  713: r3 += r1
  714: r1 = r10
  715: r1 += -0x80
  716: r2 = 0x8
  717: call 0x70
  718: if r0 != 0x0 goto +0x14
  719: w1 = *(u8 *)(r7 + 0xb9)
  720: w1 <<= 0x18
  721: w1 s>>= 0x18
  722: r2 = *(u64 *)(r10 - 0x80)
  723: r3 = r1
  724: w3 &= 0x3f
  725: r2 <<= r3
  726: *(u64 *)(r10 - 0x80) = r2
  727: w2 = *(u8 *)(r7 + 0xb8)
  728: if w2 != 0x0 goto +0x4
  729: r2 = *(u64 *)(r10 - 0x80)
  730: w1 &= 0x3f
  731: r2 >>= r1
  732: goto +0x3
  733: r2 = *(u64 *)(r10 - 0x80)
  734: w1 &= 0x3f
  735: r2 s>>= r1
  736: *(u64 *)(r10 - 0x8) = r2
  737: w8 = 0x1
  738: goto +0x1
  739: w8 = 0x0
  740: r3 = *(u64 *)(r10 - 0x8)
  741: r2 = r8
  742: r1 = 0x7
  743: call UsdtProbes.Record
  744: w0 = 0x0
  745: exit
        ; insn 1: GlobalData Hits
        ; insn 5: GlobalData Hits
        ; insn 11: MapFd __bpf_usdt_specs
        ; insn 20: GlobalData Cookie
        ; insn 26: MapFd __bpf_usdt_specs
        ; insn 37: GlobalData Count
        ; insn 44: MapFd __bpf_usdt_specs
        ; insn 127: Call UsdtProbes.Record
        ; insn 132: MapFd __bpf_usdt_specs
        ; insn 215: Call UsdtProbes.Record
        ; insn 220: MapFd __bpf_usdt_specs
        ; insn 303: Call UsdtProbes.Record
        ; insn 308: MapFd __bpf_usdt_specs
        ; insn 391: Call UsdtProbes.Record
        ; insn 396: MapFd __bpf_usdt_specs
        ; insn 479: Call UsdtProbes.Record
        ; insn 484: MapFd __bpf_usdt_specs
        ; insn 567: Call UsdtProbes.Record
        ; insn 572: MapFd __bpf_usdt_specs
        ; insn 655: Call UsdtProbes.Record
        ; insn 660: MapFd __bpf_usdt_specs
        ; insn 743: Call UsdtProbes.Record

UsdtProbes.Typed:  ; 752 slots, stack 256 bytes (56 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r6
    3: call 0xae
    4: *(u32 *)(r10 - 0xc8) = w0
    5: r1 = map[__bpf_usdt_specs] ll
    7: r2 = r10
    8: r2 += -0xc8
    9: call 0x1
   10: r7 = r0
   11: if r7 == 0x0 goto +0x48
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x44
   16: w9 = *(u8 *)(r7 + 0x8)
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: if w9 != 0x0 goto +0x3
   19: r1 = *(u64 *)(r7 + 0x0)
   20: *(u64 *)(r10 - 0x10) = r1
   21: goto +0x2a
   22: r1 = r9
   23: w1 -= 0x1
   24: if w1 > 0x2 goto +0x2
   25: w1 = 0x1
   26: goto +0x1
   27: w1 = 0x0
   28: if w1 == 0x0 goto +0x37
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2f
   37: if w9 != 0x3 goto +0x11
   38: *(u64 *)(r10 - 0x18) = 0x0
   39: w1 = *(u16 *)(r7 + 0xa)
   40: w1 &= 0xfff
   41: r3 = r6
   42: r3 += r1
   43: r1 = r10
   44: r1 += -0x18
   45: r2 = 0x8
   46: call 0x71
   47: if r0 != 0x0 goto +0x24
   48: r1 = *(u64 *)(r10 - 0x10)
   49: r2 = *(u64 *)(r10 - 0x18)
   50: w3 = *(u16 *)(r7 + 0xa)
   51: w3 s>>= 0xc
   52: r2 <<= r3
   53: r1 += r2
   54: *(u64 *)(r10 - 0x10) = r1
   55: if w9 == 0x1 goto +0x8
   56: r3 = *(u64 *)(r10 - 0x10)
   57: r1 = *(u64 *)(r7 + 0x0)
   58: r3 += r1
   59: r1 = r10
   60: r1 += -0x10
   61: r2 = 0x8
   62: call 0x70
   63: if r0 != 0x0 goto +0x14
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: r3 = r1
   69: w3 &= 0x3f
   70: r2 <<= r3
   71: *(u64 *)(r10 - 0x10) = r2
   72: w2 = *(u8 *)(r7 + 0x10)
   73: if w2 != 0x0 goto +0x4
   74: r2 = *(u64 *)(r10 - 0x10)
   75: w1 &= 0x3f
   76: r2 >>= r1
   77: goto +0x3
   78: r2 = *(u64 *)(r10 - 0x10)
   79: w1 &= 0x3f
   80: r2 s>>= r1
   81: *(u64 *)(r10 - 0x8) = r2
   82: w8 = 0x1
   83: goto +0x1
   84: w8 = 0x0
   85: if w8 != 0x0 goto +0x3
   86: r0 = 0x0
   87: *(u64 *)(r10 - 0xd0) = r0
   88: goto +0x2
   89: r0 = *(u64 *)(r10 - 0x8)
   90: *(u64 *)(r10 - 0xd0) = r0
   91: *(u64 *)(r10 - 0x20) = 0x0
   92: r1 = r6
   93: call 0xae
   94: *(u32 *)(r10 - 0xc8) = w0
   95: r1 = map[__bpf_usdt_specs] ll
   97: r2 = r10
   98: r2 += -0xc8
   99: call 0x1
  100: r8 = r0
  101: if r8 == 0x0 goto +0x48
  102: w1 = *(u16 *)(r8 + 0x128)
  103: w1 <<= 0x10
  104: w1 s>>= 0x10
  105: if w1 s<= 0x1 goto +0x44
  106: w7 = *(u8 *)(r8 + 0x20)
  107: *(u64 *)(r10 - 0x28) = 0x0
  108: if w7 != 0x0 goto +0x3
  109: r1 = *(u64 *)(r8 + 0x18)
  110: *(u64 *)(r10 - 0x28) = r1
  111: goto +0x2a
  112: r1 = r7
  113: w1 -= 0x1
  114: if w1 > 0x2 goto +0x2
  115: w1 = 0x1
  116: goto +0x1
  117: w1 = 0x0
  118: if w1 == 0x0 goto +0x37
  119: w1 = *(u16 *)(r8 + 0x26)
  120: r3 = r6
  121: r3 += r1
  122: r1 = r10
  123: r1 += -0x28
  124: r2 = 0x8
  125: call 0x71
  126: if r0 != 0x0 goto +0x2f
  127: if w7 != 0x3 goto +0x11
  128: *(u64 *)(r10 - 0x30) = 0x0
  129: w1 = *(u16 *)(r8 + 0x22)
  130: w1 &= 0xfff
  131: r3 = r6
  132: r3 += r1
  133: r1 = r10
  134: r1 += -0x30
  135: r2 = 0x8
  136: call 0x71
  137: if r0 != 0x0 goto +0x24
  138: r1 = *(u64 *)(r10 - 0x28)
  139: r2 = *(u64 *)(r10 - 0x30)
  140: w3 = *(u16 *)(r8 + 0x22)
  141: w3 s>>= 0xc
  142: r2 <<= r3
  143: r1 += r2
  144: *(u64 *)(r10 - 0x28) = r1
  145: if w7 == 0x1 goto +0x8
  146: r3 = *(u64 *)(r10 - 0x28)
  147: r1 = *(u64 *)(r8 + 0x18)
  148: r3 += r1
  149: r1 = r10
  150: r1 += -0x28
  151: r2 = 0x8
  152: call 0x70
  153: if r0 != 0x0 goto +0x14
  154: w1 = *(u8 *)(r8 + 0x29)
  155: w1 <<= 0x18
  156: w1 s>>= 0x18
  157: r2 = *(u64 *)(r10 - 0x28)
  158: r3 = r1
  159: w3 &= 0x3f
  160: r2 <<= r3
  161: *(u64 *)(r10 - 0x28) = r2
  162: w2 = *(u8 *)(r8 + 0x28)
  163: if w2 != 0x0 goto +0x4
  164: r2 = *(u64 *)(r10 - 0x28)
  165: w1 &= 0x3f
  166: r2 >>= r1
  167: goto +0x3
  168: r2 = *(u64 *)(r10 - 0x28)
  169: w1 &= 0x3f
  170: r2 s>>= r1
  171: *(u64 *)(r10 - 0x20) = r2
  172: w9 = 0x1
  173: goto +0x1
  174: w9 = 0x0
  175: if w9 != 0x0 goto +0x3
  176: r0 = 0x0
  177: *(u64 *)(r10 - 0xd8) = r0
  178: goto +0x2
  179: r0 = *(u64 *)(r10 - 0x20)
  180: *(u64 *)(r10 - 0xd8) = r0
  181: *(u64 *)(r10 - 0x38) = 0x0
  182: r1 = r6
  183: call 0xae
  184: *(u32 *)(r10 - 0xc8) = w0
  185: r1 = map[__bpf_usdt_specs] ll
  187: r2 = r10
  188: r2 += -0xc8
  189: call 0x1
  190: r8 = r0
  191: if r8 == 0x0 goto +0x48
  192: w1 = *(u16 *)(r8 + 0x128)
  193: w1 <<= 0x10
  194: w1 s>>= 0x10
  195: if w1 s<= 0x2 goto +0x44
  196: w7 = *(u8 *)(r8 + 0x38)
  197: *(u64 *)(r10 - 0x40) = 0x0
  198: if w7 != 0x0 goto +0x3
  199: r1 = *(u64 *)(r8 + 0x30)
  200: *(u64 *)(r10 - 0x40) = r1
  201: goto +0x2a
  202: r1 = r7
  203: w1 -= 0x1
  204: if w1 > 0x2 goto +0x2
  205: w1 = 0x1
  206: goto +0x1
  207: w1 = 0x0
  208: if w1 == 0x0 goto +0x37
  209: w1 = *(u16 *)(r8 + 0x3e)
  210: r3 = r6
  211: r3 += r1
  212: r1 = r10
  213: r1 += -0x40
  214: r2 = 0x8
  215: call 0x71
  216: if r0 != 0x0 goto +0x2f
  217: if w7 != 0x3 goto +0x11
  218: *(u64 *)(r10 - 0x48) = 0x0
  219: w1 = *(u16 *)(r8 + 0x3a)
  220: w1 &= 0xfff
  221: r3 = r6
  222: r3 += r1
  223: r1 = r10
  224: r1 += -0x48
  225: r2 = 0x8
  226: call 0x71
  227: if r0 != 0x0 goto +0x24
  228: r1 = *(u64 *)(r10 - 0x40)
  229: r2 = *(u64 *)(r10 - 0x48)
  230: w3 = *(u16 *)(r8 + 0x3a)
  231: w3 s>>= 0xc
  232: r2 <<= r3
  233: r1 += r2
  234: *(u64 *)(r10 - 0x40) = r1
  235: if w7 == 0x1 goto +0x8
  236: r3 = *(u64 *)(r10 - 0x40)
  237: r1 = *(u64 *)(r8 + 0x30)
  238: r3 += r1
  239: r1 = r10
  240: r1 += -0x40
  241: r2 = 0x8
  242: call 0x70
  243: if r0 != 0x0 goto +0x14
  244: w1 = *(u8 *)(r8 + 0x41)
  245: w1 <<= 0x18
  246: w1 s>>= 0x18
  247: r2 = *(u64 *)(r10 - 0x40)
  248: r3 = r1
  249: w3 &= 0x3f
  250: r2 <<= r3
  251: *(u64 *)(r10 - 0x40) = r2
  252: w2 = *(u8 *)(r8 + 0x40)
  253: if w2 != 0x0 goto +0x4
  254: r2 = *(u64 *)(r10 - 0x40)
  255: w1 &= 0x3f
  256: r2 >>= r1
  257: goto +0x3
  258: r2 = *(u64 *)(r10 - 0x40)
  259: w1 &= 0x3f
  260: r2 s>>= r1
  261: *(u64 *)(r10 - 0x38) = r2
  262: w9 = 0x1
  263: goto +0x1
  264: w9 = 0x0
  265: if w9 != 0x0 goto +0x3
  266: r0 = 0x0
  267: *(u64 *)(r10 - 0xe0) = r0
  268: goto +0x2
  269: r0 = *(u64 *)(r10 - 0x38)
  270: *(u64 *)(r10 - 0xe0) = r0
  271: *(u64 *)(r10 - 0x50) = 0x0
  272: r1 = r6
  273: call 0xae
  274: *(u32 *)(r10 - 0xc8) = w0
  275: r1 = map[__bpf_usdt_specs] ll
  277: r2 = r10
  278: r2 += -0xc8
  279: call 0x1
  280: r8 = r0
  281: if r8 == 0x0 goto +0x48
  282: w1 = *(u16 *)(r8 + 0x128)
  283: w1 <<= 0x10
  284: w1 s>>= 0x10
  285: if w1 s<= 0x3 goto +0x44
  286: w7 = *(u8 *)(r8 + 0x50)
  287: *(u64 *)(r10 - 0x58) = 0x0
  288: if w7 != 0x0 goto +0x3
  289: r1 = *(u64 *)(r8 + 0x48)
  290: *(u64 *)(r10 - 0x58) = r1
  291: goto +0x2a
  292: r1 = r7
  293: w1 -= 0x1
  294: if w1 > 0x2 goto +0x2
  295: w1 = 0x1
  296: goto +0x1
  297: w1 = 0x0
  298: if w1 == 0x0 goto +0x37
  299: w1 = *(u16 *)(r8 + 0x56)
  300: r3 = r6
  301: r3 += r1
  302: r1 = r10
  303: r1 += -0x58
  304: r2 = 0x8
  305: call 0x71
  306: if r0 != 0x0 goto +0x2f
  307: if w7 != 0x3 goto +0x11
  308: *(u64 *)(r10 - 0x60) = 0x0
  309: w1 = *(u16 *)(r8 + 0x52)
  310: w1 &= 0xfff
  311: r3 = r6
  312: r3 += r1
  313: r1 = r10
  314: r1 += -0x60
  315: r2 = 0x8
  316: call 0x71
  317: if r0 != 0x0 goto +0x24
  318: r1 = *(u64 *)(r10 - 0x58)
  319: r2 = *(u64 *)(r10 - 0x60)
  320: w3 = *(u16 *)(r8 + 0x52)
  321: w3 s>>= 0xc
  322: r2 <<= r3
  323: r1 += r2
  324: *(u64 *)(r10 - 0x58) = r1
  325: if w7 == 0x1 goto +0x8
  326: r3 = *(u64 *)(r10 - 0x58)
  327: r1 = *(u64 *)(r8 + 0x48)
  328: r3 += r1
  329: r1 = r10
  330: r1 += -0x58
  331: r2 = 0x8
  332: call 0x70
  333: if r0 != 0x0 goto +0x14
  334: w1 = *(u8 *)(r8 + 0x59)
  335: w1 <<= 0x18
  336: w1 s>>= 0x18
  337: r2 = *(u64 *)(r10 - 0x58)
  338: r3 = r1
  339: w3 &= 0x3f
  340: r2 <<= r3
  341: *(u64 *)(r10 - 0x58) = r2
  342: w2 = *(u8 *)(r8 + 0x58)
  343: if w2 != 0x0 goto +0x4
  344: r2 = *(u64 *)(r10 - 0x58)
  345: w1 &= 0x3f
  346: r2 >>= r1
  347: goto +0x3
  348: r2 = *(u64 *)(r10 - 0x58)
  349: w1 &= 0x3f
  350: r2 s>>= r1
  351: *(u64 *)(r10 - 0x50) = r2
  352: w9 = 0x1
  353: goto +0x1
  354: w9 = 0x0
  355: if w9 != 0x0 goto +0x3
  356: r0 = 0x0
  357: *(u64 *)(r10 - 0xe8) = r0
  358: goto +0x2
  359: r0 = *(u64 *)(r10 - 0x50)
  360: *(u64 *)(r10 - 0xe8) = r0
  361: *(u64 *)(r10 - 0x68) = 0x0
  362: r1 = r6
  363: call 0xae
  364: *(u32 *)(r10 - 0xc8) = w0
  365: r1 = map[__bpf_usdt_specs] ll
  367: r2 = r10
  368: r2 += -0xc8
  369: call 0x1
  370: r8 = r0
  371: if r8 == 0x0 goto +0x48
  372: w1 = *(u16 *)(r8 + 0x128)
  373: w1 <<= 0x10
  374: w1 s>>= 0x10
  375: if w1 s<= 0x4 goto +0x44
  376: w7 = *(u8 *)(r8 + 0x68)
  377: *(u64 *)(r10 - 0x70) = 0x0
  378: if w7 != 0x0 goto +0x3
  379: r1 = *(u64 *)(r8 + 0x60)
  380: *(u64 *)(r10 - 0x70) = r1
  381: goto +0x2a
  382: r1 = r7
  383: w1 -= 0x1
  384: if w1 > 0x2 goto +0x2
  385: w1 = 0x1
  386: goto +0x1
  387: w1 = 0x0
  388: if w1 == 0x0 goto +0x37
  389: w1 = *(u16 *)(r8 + 0x6e)
  390: r3 = r6
  391: r3 += r1
  392: r1 = r10
  393: r1 += -0x70
  394: r2 = 0x8
  395: call 0x71
  396: if r0 != 0x0 goto +0x2f
  397: if w7 != 0x3 goto +0x11
  398: *(u64 *)(r10 - 0x78) = 0x0
  399: w1 = *(u16 *)(r8 + 0x6a)
  400: w1 &= 0xfff
  401: r3 = r6
  402: r3 += r1
  403: r1 = r10
  404: r1 += -0x78
  405: r2 = 0x8
  406: call 0x71
  407: if r0 != 0x0 goto +0x24
  408: r1 = *(u64 *)(r10 - 0x70)
  409: r2 = *(u64 *)(r10 - 0x78)
  410: w3 = *(u16 *)(r8 + 0x6a)
  411: w3 s>>= 0xc
  412: r2 <<= r3
  413: r1 += r2
  414: *(u64 *)(r10 - 0x70) = r1
  415: if w7 == 0x1 goto +0x8
  416: r3 = *(u64 *)(r10 - 0x70)
  417: r1 = *(u64 *)(r8 + 0x60)
  418: r3 += r1
  419: r1 = r10
  420: r1 += -0x70
  421: r2 = 0x8
  422: call 0x70
  423: if r0 != 0x0 goto +0x14
  424: w1 = *(u8 *)(r8 + 0x71)
  425: w1 <<= 0x18
  426: w1 s>>= 0x18
  427: r2 = *(u64 *)(r10 - 0x70)
  428: r3 = r1
  429: w3 &= 0x3f
  430: r2 <<= r3
  431: *(u64 *)(r10 - 0x70) = r2
  432: w2 = *(u8 *)(r8 + 0x70)
  433: if w2 != 0x0 goto +0x4
  434: r2 = *(u64 *)(r10 - 0x70)
  435: w1 &= 0x3f
  436: r2 >>= r1
  437: goto +0x3
  438: r2 = *(u64 *)(r10 - 0x70)
  439: w1 &= 0x3f
  440: r2 s>>= r1
  441: *(u64 *)(r10 - 0x68) = r2
  442: w9 = 0x1
  443: goto +0x1
  444: w9 = 0x0
  445: if w9 != 0x0 goto +0x3
  446: r0 = 0x0
  447: *(u64 *)(r10 - 0xf0) = r0
  448: goto +0x2
  449: r0 = *(u64 *)(r10 - 0x68)
  450: *(u64 *)(r10 - 0xf0) = r0
  451: *(u64 *)(r10 - 0x80) = 0x0
  452: r1 = r6
  453: call 0xae
  454: *(u32 *)(r10 - 0xc8) = w0
  455: r1 = map[__bpf_usdt_specs] ll
  457: r2 = r10
  458: r2 += -0xc8
  459: call 0x1
  460: r8 = r0
  461: if r8 == 0x0 goto +0x48
  462: w1 = *(u16 *)(r8 + 0x128)
  463: w1 <<= 0x10
  464: w1 s>>= 0x10
  465: if w1 s<= 0x5 goto +0x44
  466: w7 = *(u8 *)(r8 + 0x80)
  467: *(u64 *)(r10 - 0x88) = 0x0
  468: if w7 != 0x0 goto +0x3
  469: r1 = *(u64 *)(r8 + 0x78)
  470: *(u64 *)(r10 - 0x88) = r1
  471: goto +0x2a
  472: r1 = r7
  473: w1 -= 0x1
  474: if w1 > 0x2 goto +0x2
  475: w1 = 0x1
  476: goto +0x1
  477: w1 = 0x0
  478: if w1 == 0x0 goto +0x37
  479: w1 = *(u16 *)(r8 + 0x86)
  480: r3 = r6
  481: r3 += r1
  482: r1 = r10
  483: r1 += -0x88
  484: r2 = 0x8
  485: call 0x71
  486: if r0 != 0x0 goto +0x2f
  487: if w7 != 0x3 goto +0x11
  488: *(u64 *)(r10 - 0x90) = 0x0
  489: w1 = *(u16 *)(r8 + 0x82)
  490: w1 &= 0xfff
  491: r3 = r6
  492: r3 += r1
  493: r1 = r10
  494: r1 += -0x90
  495: r2 = 0x8
  496: call 0x71
  497: if r0 != 0x0 goto +0x24
  498: r1 = *(u64 *)(r10 - 0x88)
  499: r2 = *(u64 *)(r10 - 0x90)
  500: w3 = *(u16 *)(r8 + 0x82)
  501: w3 s>>= 0xc
  502: r2 <<= r3
  503: r1 += r2
  504: *(u64 *)(r10 - 0x88) = r1
  505: if w7 == 0x1 goto +0x8
  506: r3 = *(u64 *)(r10 - 0x88)
  507: r1 = *(u64 *)(r8 + 0x78)
  508: r3 += r1
  509: r1 = r10
  510: r1 += -0x88
  511: r2 = 0x8
  512: call 0x70
  513: if r0 != 0x0 goto +0x14
  514: w1 = *(u8 *)(r8 + 0x89)
  515: w1 <<= 0x18
  516: w1 s>>= 0x18
  517: r2 = *(u64 *)(r10 - 0x88)
  518: r3 = r1
  519: w3 &= 0x3f
  520: r2 <<= r3
  521: *(u64 *)(r10 - 0x88) = r2
  522: w2 = *(u8 *)(r8 + 0x88)
  523: if w2 != 0x0 goto +0x4
  524: r2 = *(u64 *)(r10 - 0x88)
  525: w1 &= 0x3f
  526: r2 >>= r1
  527: goto +0x3
  528: r2 = *(u64 *)(r10 - 0x88)
  529: w1 &= 0x3f
  530: r2 s>>= r1
  531: *(u64 *)(r10 - 0x80) = r2
  532: w9 = 0x1
  533: goto +0x1
  534: w9 = 0x0
  535: if w9 != 0x0 goto +0x3
  536: r0 = 0x0
  537: *(u64 *)(r10 - 0xf8) = r0
  538: goto +0x2
  539: r0 = *(u64 *)(r10 - 0x80)
  540: *(u64 *)(r10 - 0xf8) = r0
  541: *(u64 *)(r10 - 0x98) = 0x0
  542: r1 = r6
  543: call 0xae
  544: *(u32 *)(r10 - 0xc8) = w0
  545: r1 = map[__bpf_usdt_specs] ll
  547: r2 = r10
  548: r2 += -0xc8
  549: call 0x1
  550: r8 = r0
  551: if r8 == 0x0 goto +0x48
  552: w1 = *(u16 *)(r8 + 0x128)
  553: w1 <<= 0x10
  554: w1 s>>= 0x10
  555: if w1 s<= 0x6 goto +0x44
  556: w7 = *(u8 *)(r8 + 0x98)
  557: *(u64 *)(r10 - 0xa0) = 0x0
  558: if w7 != 0x0 goto +0x3
  559: r1 = *(u64 *)(r8 + 0x90)
  560: *(u64 *)(r10 - 0xa0) = r1
  561: goto +0x2a
  562: r1 = r7
  563: w1 -= 0x1
  564: if w1 > 0x2 goto +0x2
  565: w1 = 0x1
  566: goto +0x1
  567: w1 = 0x0
  568: if w1 == 0x0 goto +0x37
  569: w1 = *(u16 *)(r8 + 0x9e)
  570: r3 = r6
  571: r3 += r1
  572: r1 = r10
  573: r1 += -0xa0
  574: r2 = 0x8
  575: call 0x71
  576: if r0 != 0x0 goto +0x2f
  577: if w7 != 0x3 goto +0x11
  578: *(u64 *)(r10 - 0xa8) = 0x0
  579: w1 = *(u16 *)(r8 + 0x9a)
  580: w1 &= 0xfff
  581: r3 = r6
  582: r3 += r1
  583: r1 = r10
  584: r1 += -0xa8
  585: r2 = 0x8
  586: call 0x71
  587: if r0 != 0x0 goto +0x24
  588: r1 = *(u64 *)(r10 - 0xa0)
  589: r2 = *(u64 *)(r10 - 0xa8)
  590: w3 = *(u16 *)(r8 + 0x9a)
  591: w3 s>>= 0xc
  592: r2 <<= r3
  593: r1 += r2
  594: *(u64 *)(r10 - 0xa0) = r1
  595: if w7 == 0x1 goto +0x8
  596: r3 = *(u64 *)(r10 - 0xa0)
  597: r1 = *(u64 *)(r8 + 0x90)
  598: r3 += r1
  599: r1 = r10
  600: r1 += -0xa0
  601: r2 = 0x8
  602: call 0x70
  603: if r0 != 0x0 goto +0x14
  604: w1 = *(u8 *)(r8 + 0xa1)
  605: w1 <<= 0x18
  606: w1 s>>= 0x18
  607: r2 = *(u64 *)(r10 - 0xa0)
  608: r3 = r1
  609: w3 &= 0x3f
  610: r2 <<= r3
  611: *(u64 *)(r10 - 0xa0) = r2
  612: w2 = *(u8 *)(r8 + 0xa0)
  613: if w2 != 0x0 goto +0x4
  614: r2 = *(u64 *)(r10 - 0xa0)
  615: w1 &= 0x3f
  616: r2 >>= r1
  617: goto +0x3
  618: r2 = *(u64 *)(r10 - 0xa0)
  619: w1 &= 0x3f
  620: r2 s>>= r1
  621: *(u64 *)(r10 - 0x98) = r2
  622: w9 = 0x1
  623: goto +0x1
  624: w9 = 0x0
  625: if w9 != 0x0 goto +0x3
  626: r0 = 0x0
  627: *(u64 *)(r10 - 0x100) = r0
  628: goto +0x2
  629: r0 = *(u64 *)(r10 - 0x98)
  630: *(u64 *)(r10 - 0x100) = r0
  631: *(u64 *)(r10 - 0xb0) = 0x0
  632: r1 = r6
  633: call 0xae
  634: *(u32 *)(r10 - 0xc8) = w0
  635: r1 = map[__bpf_usdt_specs] ll
  637: r2 = r10
  638: r2 += -0xc8
  639: call 0x1
  640: r8 = r0
  641: if r8 == 0x0 goto +0x48
  642: w1 = *(u16 *)(r8 + 0x128)
  643: w1 <<= 0x10
  644: w1 s>>= 0x10
  645: if w1 s<= 0x7 goto +0x44
  646: w7 = *(u8 *)(r8 + 0xb0)
  647: *(u64 *)(r10 - 0xb8) = 0x0
  648: if w7 != 0x0 goto +0x3
  649: r1 = *(u64 *)(r8 + 0xa8)
  650: *(u64 *)(r10 - 0xb8) = r1
  651: goto +0x2a
  652: r1 = r7
  653: w1 -= 0x1
  654: if w1 > 0x2 goto +0x2
  655: w1 = 0x1
  656: goto +0x1
  657: w1 = 0x0
  658: if w1 == 0x0 goto +0x37
  659: w1 = *(u16 *)(r8 + 0xb6)
  660: r3 = r6
  661: r3 += r1
  662: r1 = r10
  663: r1 += -0xb8
  664: r2 = 0x8
  665: call 0x71
  666: if r0 != 0x0 goto +0x2f
  667: if w7 != 0x3 goto +0x11
  668: *(u64 *)(r10 - 0xc0) = 0x0
  669: w1 = *(u16 *)(r8 + 0xb2)
  670: w1 &= 0xfff
  671: r6 += r1
  672: r3 = r6
  673: r1 = r10
  674: r1 += -0xc0
  675: r2 = 0x8
  676: call 0x71
  677: if r0 != 0x0 goto +0x24
  678: r1 = *(u64 *)(r10 - 0xb8)
  679: r2 = *(u64 *)(r10 - 0xc0)
  680: w3 = *(u16 *)(r8 + 0xb2)
  681: w3 s>>= 0xc
  682: r2 <<= r3
  683: r1 += r2
  684: *(u64 *)(r10 - 0xb8) = r1
  685: if w7 == 0x1 goto +0x8
  686: r3 = *(u64 *)(r10 - 0xb8)
  687: r1 = *(u64 *)(r8 + 0xa8)
  688: r3 += r1
  689: r1 = r10
  690: r1 += -0xb8
  691: r2 = 0x8
  692: call 0x70
  693: if r0 != 0x0 goto +0x14
  694: w1 = *(u8 *)(r8 + 0xb9)
  695: w1 <<= 0x18
  696: w1 s>>= 0x18
  697: r2 = *(u64 *)(r10 - 0xb8)
  698: r3 = r1
  699: w3 &= 0x3f
  700: r2 <<= r3
  701: *(u64 *)(r10 - 0xb8) = r2
  702: w2 = *(u8 *)(r8 + 0xb8)
  703: if w2 != 0x0 goto +0x4
  704: r2 = *(u64 *)(r10 - 0xb8)
  705: w1 &= 0x3f
  706: r2 >>= r1
  707: goto +0x3
  708: r2 = *(u64 *)(r10 - 0xb8)
  709: w1 &= 0x3f
  710: r2 s>>= r1
  711: *(u64 *)(r10 - 0xb0) = r2
  712: w9 = 0x1
  713: goto +0x1
  714: w9 = 0x0
  715: if w9 != 0x0 goto +0x2
  716: r1 = 0x0
  717: goto +0x1
  718: r1 = *(u64 *)(r10 - 0xb0)
  719: r2 = global[Number] ll
  721: r0 = *(u64 *)(r10 - 0xd0)
  722: *(u32 *)(r2 + 0x0) = w0
  723: r2 = global[Value] ll
  725: r0 = *(u64 *)(r10 - 0xd8)
  726: *(u64 *)(r2 + 0x0) = r0
  727: r2 = global[Constant] ll
  729: r0 = *(u64 *)(r10 - 0xe0)
  730: *(u32 *)(r2 + 0x0) = w0
  731: r2 = global[Second] ll
  733: r0 = *(u64 *)(r10 - 0xe8)
  734: *(u16 *)(r2 + 0x0) = w0
  735: r2 = global[Third] ll
  737: r0 = *(u64 *)(r10 - 0xf0)
  738: *(u8 *)(r2 + 0x0) = w0
  739: r2 = global[Element] ll
  741: r0 = *(u64 *)(r10 - 0xf8)
  742: *(u64 *)(r2 + 0x0) = r0
  743: r2 = global[Negative] ll
  745: r0 = *(u64 *)(r10 - 0x100)
  746: *(u32 *)(r2 + 0x0) = w0
  747: r2 = global[Beyond] ll
  749: *(u64 *)(r2 + 0x0) = r1
  750: w0 = 0x0
  751: exit
        ; insn 5: MapFd __bpf_usdt_specs
        ; insn 95: MapFd __bpf_usdt_specs
        ; insn 185: MapFd __bpf_usdt_specs
        ; insn 275: MapFd __bpf_usdt_specs
        ; insn 365: MapFd __bpf_usdt_specs
        ; insn 455: MapFd __bpf_usdt_specs
        ; insn 545: MapFd __bpf_usdt_specs
        ; insn 635: MapFd __bpf_usdt_specs
        ; insn 719: GlobalData Number
        ; insn 723: GlobalData Value
        ; insn 727: GlobalData Constant
        ; insn 731: GlobalData Second
        ; insn 735: GlobalData Third
        ; insn 739: GlobalData Element
        ; insn 743: GlobalData Negative
        ; insn 747: GlobalData Beyond

UsdtProbes.SumTwice:  ; 103 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r6
    3: call 0xae
    4: *(u32 *)(r10 - 0x20) = w0
    5: r1 = map[__bpf_usdt_specs] ll
    7: r2 = r10
    8: r2 += -0x20
    9: call 0x1
   10: r7 = r0
   11: if r7 == 0x0 goto +0x48
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x44
   16: w9 = *(u8 *)(r7 + 0x8)
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: if w9 != 0x0 goto +0x3
   19: r1 = *(u64 *)(r7 + 0x0)
   20: *(u64 *)(r10 - 0x10) = r1
   21: goto +0x2a
   22: r1 = r9
   23: w1 -= 0x1
   24: if w1 > 0x2 goto +0x2
   25: w1 = 0x1
   26: goto +0x1
   27: w1 = 0x0
   28: if w1 == 0x0 goto +0x37
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2f
   37: if w9 != 0x3 goto +0x11
   38: *(u64 *)(r10 - 0x18) = 0x0
   39: w1 = *(u16 *)(r7 + 0xa)
   40: w1 &= 0xfff
   41: r3 = r6
   42: r3 += r1
   43: r1 = r10
   44: r1 += -0x18
   45: r2 = 0x8
   46: call 0x71
   47: if r0 != 0x0 goto +0x24
   48: r1 = *(u64 *)(r10 - 0x10)
   49: r2 = *(u64 *)(r10 - 0x18)
   50: w3 = *(u16 *)(r7 + 0xa)
   51: w3 s>>= 0xc
   52: r2 <<= r3
   53: r1 += r2
   54: *(u64 *)(r10 - 0x10) = r1
   55: if w9 == 0x1 goto +0x8
   56: r3 = *(u64 *)(r10 - 0x10)
   57: r1 = *(u64 *)(r7 + 0x0)
   58: r3 += r1
   59: r1 = r10
   60: r1 += -0x10
   61: r2 = 0x8
   62: call 0x70
   63: if r0 != 0x0 goto +0x14
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: r3 = r1
   69: w3 &= 0x3f
   70: r2 <<= r3
   71: *(u64 *)(r10 - 0x10) = r2
   72: w2 = *(u8 *)(r7 + 0x10)
   73: if w2 != 0x0 goto +0x4
   74: r2 = *(u64 *)(r10 - 0x10)
   75: w1 &= 0x3f
   76: r2 >>= r1
   77: goto +0x3
   78: r2 = *(u64 *)(r10 - 0x10)
   79: w1 &= 0x3f
   80: r2 s>>= r1
   81: *(u64 *)(r10 - 0x8) = r2
   82: w8 = 0x1
   83: goto +0x1
   84: w8 = 0x0
   85: if w8 != 0x0 goto +0x2
   86: r1 = 0x0
   87: goto +0x1
   88: r1 = *(u64 *)(r10 - 0x8)
   89: r2 = global[Sum] ll
   91: lock *(u64 *)(r2 + 0x0) += r1
   92: r7 = global[SumAgain] ll
   94: r1 = r6
   95: call UsdtProbes.First
   96: lock *(u64 *)(r7 + 0x0) += r0
   97: r1 = global[Hits] ll
   99: r2 = 0x1
  100: lock *(u64 *)(r1 + 0x0) += r2
  101: w0 = 0x0
  102: exit
        ; insn 5: MapFd __bpf_usdt_specs
        ; insn 89: GlobalData Sum
        ; insn 92: GlobalData SumAgain
        ; insn 95: Call UsdtProbes.First
        ; insn 97: GlobalData Hits

UsdtProbes.Record:  ; 27 slots, stack 8 bytes (0 spilled)
    0: r6 = r1
    1: r8 = r2
    2: r7 = r3
    3: *(u32 *)(r10 - 0x8) = w6
    4: r1 = map[arguments] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x1
    9: r9 = r0
   10: *(u32 *)(r10 - 0x8) = w6
   11: r1 = map[read] ll
   13: r2 = r10
   14: r2 += -0x8
   15: call 0x1
   16: if r9 == 0x0 goto +0x8
   17: if r0 == 0x0 goto +0x7
   18: *(u64 *)(r9 + 0x0) = r7
   19: w1 = 0x1
   20: if w8 > 0x0 goto +0x1
   21: w1 = 0x0
   22: r1 <<= 0x20
   23: r1 s>>= 0x20
   24: *(u64 *)(r0 + 0x0) = r1
   25: r0 = 0x0
   26: exit
        ; insn 4: MapFd arguments
        ; insn 11: MapFd read

UsdtProbes.First:  ; 90 slots, stack 32 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r6
    3: call 0xae
    4: *(u32 *)(r10 - 0x20) = w0
    5: r1 = map[__bpf_usdt_specs] ll
    7: r2 = r10
    8: r2 += -0x20
    9: call 0x1
   10: r7 = r0
   11: if r7 == 0x0 goto +0x48
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x44
   16: w9 = *(u8 *)(r7 + 0x8)
   17: *(u64 *)(r10 - 0x10) = 0x0
   18: if w9 != 0x0 goto +0x3
   19: r1 = *(u64 *)(r7 + 0x0)
   20: *(u64 *)(r10 - 0x10) = r1
   21: goto +0x2a
   22: r1 = r9
   23: w1 -= 0x1
   24: if w1 > 0x2 goto +0x2
   25: w1 = 0x1
   26: goto +0x1
   27: w1 = 0x0
   28: if w1 == 0x0 goto +0x37
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2f
   37: if w9 != 0x3 goto +0x11
   38: *(u64 *)(r10 - 0x18) = 0x0
   39: w1 = *(u16 *)(r7 + 0xa)
   40: w1 &= 0xfff
   41: r6 += r1
   42: r3 = r6
   43: r1 = r10
   44: r1 += -0x18
   45: r2 = 0x8
   46: call 0x71
   47: if r0 != 0x0 goto +0x24
   48: r1 = *(u64 *)(r10 - 0x10)
   49: r2 = *(u64 *)(r10 - 0x18)
   50: w3 = *(u16 *)(r7 + 0xa)
   51: w3 s>>= 0xc
   52: r2 <<= r3
   53: r1 += r2
   54: *(u64 *)(r10 - 0x10) = r1
   55: if w9 == 0x1 goto +0x8
   56: r3 = *(u64 *)(r10 - 0x10)
   57: r1 = *(u64 *)(r7 + 0x0)
   58: r3 += r1
   59: r1 = r10
   60: r1 += -0x10
   61: r2 = 0x8
   62: call 0x70
   63: if r0 != 0x0 goto +0x14
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: r3 = r1
   69: w3 &= 0x3f
   70: r2 <<= r3
   71: *(u64 *)(r10 - 0x10) = r2
   72: w2 = *(u8 *)(r7 + 0x10)
   73: if w2 != 0x0 goto +0x4
   74: r2 = *(u64 *)(r10 - 0x10)
   75: w1 &= 0x3f
   76: r2 >>= r1
   77: goto +0x3
   78: r2 = *(u64 *)(r10 - 0x10)
   79: w1 &= 0x3f
   80: r2 s>>= r1
   81: *(u64 *)(r10 - 0x8) = r2
   82: w8 = 0x1
   83: goto +0x1
   84: w8 = 0x0
   85: if w8 != 0x0 goto +0x2
   86: r0 = 0x0
   87: goto +0x1
   88: r0 = *(u64 *)(r10 - 0x8)
   89: exit
        ; insn 5: MapFd __bpf_usdt_specs
