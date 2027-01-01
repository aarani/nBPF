object Nbpf.Compiler.Fixtures.UsdtProbes

UsdtProbes.ReadArgs:  ; 706 slots, stack 144 bytes (0 spilled)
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
   50: if r7 == 0x0 goto +0x43
   51: w1 = *(u16 *)(r7 + 0x128)
   52: w1 <<= 0x10
   53: w1 s>>= 0x10
   54: if w1 s<= 0x0 goto +0x3f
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
   67: if w1 == 0x0 goto +0x32
   68: w1 = *(u16 *)(r7 + 0xe)
   69: r3 = r6
   70: r3 += r1
   71: r1 = r10
   72: r1 += -0x10
   73: r2 = 0x8
   74: call 0x71
   75: if r0 != 0x0 goto +0x2a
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
   86: if r0 != 0x0 goto +0x1f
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
  102: if r0 != 0x0 goto +0xf
  103: w1 = *(u8 *)(r7 + 0x11)
  104: w1 <<= 0x18
  105: w1 s>>= 0x18
  106: r2 = *(u64 *)(r10 - 0x10)
  107: w1 &= 0x3f
  108: r2 <<= r1
  109: *(u64 *)(r10 - 0x10) = r2
  110: w3 = *(u8 *)(r7 + 0x10)
  111: if w3 != 0x0 goto +0x2
  112: r2 >>= r1
  113: goto +0x1
  114: r2 s>>= r1
  115: *(u64 *)(r10 - 0x8) = r2
  116: w8 = 0x1
  117: goto +0x1
  118: w8 = 0x0
  119: r3 = *(u64 *)(r10 - 0x8)
  120: r2 = r8
  121: r1 = 0x0
  122: call UsdtProbes.Record
  123: *(u64 *)(r10 - 0x8) = 0x0
  124: r1 = r6
  125: call 0xae
  126: *(u32 *)(r10 - 0x90) = w0
  127: r1 = map[__bpf_usdt_specs] ll
  129: r2 = r10
  130: r2 += -0x90
  131: call 0x1
  132: r7 = r0
  133: if r7 == 0x0 goto +0x43
  134: w1 = *(u16 *)(r7 + 0x128)
  135: w1 <<= 0x10
  136: w1 s>>= 0x10
  137: if w1 s<= 0x1 goto +0x3f
  138: w9 = *(u8 *)(r7 + 0x20)
  139: *(u64 *)(r10 - 0x20) = 0x0
  140: if w9 != 0x0 goto +0x3
  141: r1 = *(u64 *)(r7 + 0x18)
  142: *(u64 *)(r10 - 0x20) = r1
  143: goto +0x2a
  144: r1 = r9
  145: w1 -= 0x1
  146: if w1 > 0x2 goto +0x2
  147: w1 = 0x1
  148: goto +0x1
  149: w1 = 0x0
  150: if w1 == 0x0 goto +0x32
  151: w1 = *(u16 *)(r7 + 0x26)
  152: r3 = r6
  153: r3 += r1
  154: r1 = r10
  155: r1 += -0x20
  156: r2 = 0x8
  157: call 0x71
  158: if r0 != 0x0 goto +0x2a
  159: if w9 != 0x3 goto +0x11
  160: *(u64 *)(r10 - 0x28) = 0x0
  161: w1 = *(u16 *)(r7 + 0x22)
  162: w1 &= 0xfff
  163: r3 = r6
  164: r3 += r1
  165: r1 = r10
  166: r1 += -0x28
  167: r2 = 0x8
  168: call 0x71
  169: if r0 != 0x0 goto +0x1f
  170: r1 = *(u64 *)(r10 - 0x20)
  171: r2 = *(u64 *)(r10 - 0x28)
  172: w3 = *(u16 *)(r7 + 0x22)
  173: w3 s>>= 0xc
  174: r2 <<= r3
  175: r1 += r2
  176: *(u64 *)(r10 - 0x20) = r1
  177: if w9 == 0x1 goto +0x8
  178: r3 = *(u64 *)(r10 - 0x20)
  179: r1 = *(u64 *)(r7 + 0x18)
  180: r3 += r1
  181: r1 = r10
  182: r1 += -0x20
  183: r2 = 0x8
  184: call 0x70
  185: if r0 != 0x0 goto +0xf
  186: w1 = *(u8 *)(r7 + 0x29)
  187: w1 <<= 0x18
  188: w1 s>>= 0x18
  189: r2 = *(u64 *)(r10 - 0x20)
  190: w1 &= 0x3f
  191: r2 <<= r1
  192: *(u64 *)(r10 - 0x20) = r2
  193: w3 = *(u8 *)(r7 + 0x28)
  194: if w3 != 0x0 goto +0x2
  195: r2 >>= r1
  196: goto +0x1
  197: r2 s>>= r1
  198: *(u64 *)(r10 - 0x8) = r2
  199: w8 = 0x1
  200: goto +0x1
  201: w8 = 0x0
  202: r3 = *(u64 *)(r10 - 0x8)
  203: r2 = r8
  204: r1 = 0x1
  205: call UsdtProbes.Record
  206: *(u64 *)(r10 - 0x8) = 0x0
  207: r1 = r6
  208: call 0xae
  209: *(u32 *)(r10 - 0x90) = w0
  210: r1 = map[__bpf_usdt_specs] ll
  212: r2 = r10
  213: r2 += -0x90
  214: call 0x1
  215: r7 = r0
  216: if r7 == 0x0 goto +0x43
  217: w1 = *(u16 *)(r7 + 0x128)
  218: w1 <<= 0x10
  219: w1 s>>= 0x10
  220: if w1 s<= 0x2 goto +0x3f
  221: w9 = *(u8 *)(r7 + 0x38)
  222: *(u64 *)(r10 - 0x30) = 0x0
  223: if w9 != 0x0 goto +0x3
  224: r1 = *(u64 *)(r7 + 0x30)
  225: *(u64 *)(r10 - 0x30) = r1
  226: goto +0x2a
  227: r1 = r9
  228: w1 -= 0x1
  229: if w1 > 0x2 goto +0x2
  230: w1 = 0x1
  231: goto +0x1
  232: w1 = 0x0
  233: if w1 == 0x0 goto +0x32
  234: w1 = *(u16 *)(r7 + 0x3e)
  235: r3 = r6
  236: r3 += r1
  237: r1 = r10
  238: r1 += -0x30
  239: r2 = 0x8
  240: call 0x71
  241: if r0 != 0x0 goto +0x2a
  242: if w9 != 0x3 goto +0x11
  243: *(u64 *)(r10 - 0x38) = 0x0
  244: w1 = *(u16 *)(r7 + 0x3a)
  245: w1 &= 0xfff
  246: r3 = r6
  247: r3 += r1
  248: r1 = r10
  249: r1 += -0x38
  250: r2 = 0x8
  251: call 0x71
  252: if r0 != 0x0 goto +0x1f
  253: r1 = *(u64 *)(r10 - 0x30)
  254: r2 = *(u64 *)(r10 - 0x38)
  255: w3 = *(u16 *)(r7 + 0x3a)
  256: w3 s>>= 0xc
  257: r2 <<= r3
  258: r1 += r2
  259: *(u64 *)(r10 - 0x30) = r1
  260: if w9 == 0x1 goto +0x8
  261: r3 = *(u64 *)(r10 - 0x30)
  262: r1 = *(u64 *)(r7 + 0x30)
  263: r3 += r1
  264: r1 = r10
  265: r1 += -0x30
  266: r2 = 0x8
  267: call 0x70
  268: if r0 != 0x0 goto +0xf
  269: w1 = *(u8 *)(r7 + 0x41)
  270: w1 <<= 0x18
  271: w1 s>>= 0x18
  272: r2 = *(u64 *)(r10 - 0x30)
  273: w1 &= 0x3f
  274: r2 <<= r1
  275: *(u64 *)(r10 - 0x30) = r2
  276: w3 = *(u8 *)(r7 + 0x40)
  277: if w3 != 0x0 goto +0x2
  278: r2 >>= r1
  279: goto +0x1
  280: r2 s>>= r1
  281: *(u64 *)(r10 - 0x8) = r2
  282: w8 = 0x1
  283: goto +0x1
  284: w8 = 0x0
  285: r3 = *(u64 *)(r10 - 0x8)
  286: r2 = r8
  287: r1 = 0x2
  288: call UsdtProbes.Record
  289: *(u64 *)(r10 - 0x8) = 0x0
  290: r1 = r6
  291: call 0xae
  292: *(u32 *)(r10 - 0x90) = w0
  293: r1 = map[__bpf_usdt_specs] ll
  295: r2 = r10
  296: r2 += -0x90
  297: call 0x1
  298: r7 = r0
  299: if r7 == 0x0 goto +0x43
  300: w1 = *(u16 *)(r7 + 0x128)
  301: w1 <<= 0x10
  302: w1 s>>= 0x10
  303: if w1 s<= 0x3 goto +0x3f
  304: w9 = *(u8 *)(r7 + 0x50)
  305: *(u64 *)(r10 - 0x40) = 0x0
  306: if w9 != 0x0 goto +0x3
  307: r1 = *(u64 *)(r7 + 0x48)
  308: *(u64 *)(r10 - 0x40) = r1
  309: goto +0x2a
  310: r1 = r9
  311: w1 -= 0x1
  312: if w1 > 0x2 goto +0x2
  313: w1 = 0x1
  314: goto +0x1
  315: w1 = 0x0
  316: if w1 == 0x0 goto +0x32
  317: w1 = *(u16 *)(r7 + 0x56)
  318: r3 = r6
  319: r3 += r1
  320: r1 = r10
  321: r1 += -0x40
  322: r2 = 0x8
  323: call 0x71
  324: if r0 != 0x0 goto +0x2a
  325: if w9 != 0x3 goto +0x11
  326: *(u64 *)(r10 - 0x48) = 0x0
  327: w1 = *(u16 *)(r7 + 0x52)
  328: w1 &= 0xfff
  329: r3 = r6
  330: r3 += r1
  331: r1 = r10
  332: r1 += -0x48
  333: r2 = 0x8
  334: call 0x71
  335: if r0 != 0x0 goto +0x1f
  336: r1 = *(u64 *)(r10 - 0x40)
  337: r2 = *(u64 *)(r10 - 0x48)
  338: w3 = *(u16 *)(r7 + 0x52)
  339: w3 s>>= 0xc
  340: r2 <<= r3
  341: r1 += r2
  342: *(u64 *)(r10 - 0x40) = r1
  343: if w9 == 0x1 goto +0x8
  344: r3 = *(u64 *)(r10 - 0x40)
  345: r1 = *(u64 *)(r7 + 0x48)
  346: r3 += r1
  347: r1 = r10
  348: r1 += -0x40
  349: r2 = 0x8
  350: call 0x70
  351: if r0 != 0x0 goto +0xf
  352: w1 = *(u8 *)(r7 + 0x59)
  353: w1 <<= 0x18
  354: w1 s>>= 0x18
  355: r2 = *(u64 *)(r10 - 0x40)
  356: w1 &= 0x3f
  357: r2 <<= r1
  358: *(u64 *)(r10 - 0x40) = r2
  359: w3 = *(u8 *)(r7 + 0x58)
  360: if w3 != 0x0 goto +0x2
  361: r2 >>= r1
  362: goto +0x1
  363: r2 s>>= r1
  364: *(u64 *)(r10 - 0x8) = r2
  365: w8 = 0x1
  366: goto +0x1
  367: w8 = 0x0
  368: r3 = *(u64 *)(r10 - 0x8)
  369: r2 = r8
  370: r1 = 0x3
  371: call UsdtProbes.Record
  372: *(u64 *)(r10 - 0x8) = 0x0
  373: r1 = r6
  374: call 0xae
  375: *(u32 *)(r10 - 0x90) = w0
  376: r1 = map[__bpf_usdt_specs] ll
  378: r2 = r10
  379: r2 += -0x90
  380: call 0x1
  381: r7 = r0
  382: if r7 == 0x0 goto +0x43
  383: w1 = *(u16 *)(r7 + 0x128)
  384: w1 <<= 0x10
  385: w1 s>>= 0x10
  386: if w1 s<= 0x4 goto +0x3f
  387: w9 = *(u8 *)(r7 + 0x68)
  388: *(u64 *)(r10 - 0x50) = 0x0
  389: if w9 != 0x0 goto +0x3
  390: r1 = *(u64 *)(r7 + 0x60)
  391: *(u64 *)(r10 - 0x50) = r1
  392: goto +0x2a
  393: r1 = r9
  394: w1 -= 0x1
  395: if w1 > 0x2 goto +0x2
  396: w1 = 0x1
  397: goto +0x1
  398: w1 = 0x0
  399: if w1 == 0x0 goto +0x32
  400: w1 = *(u16 *)(r7 + 0x6e)
  401: r3 = r6
  402: r3 += r1
  403: r1 = r10
  404: r1 += -0x50
  405: r2 = 0x8
  406: call 0x71
  407: if r0 != 0x0 goto +0x2a
  408: if w9 != 0x3 goto +0x11
  409: *(u64 *)(r10 - 0x58) = 0x0
  410: w1 = *(u16 *)(r7 + 0x6a)
  411: w1 &= 0xfff
  412: r3 = r6
  413: r3 += r1
  414: r1 = r10
  415: r1 += -0x58
  416: r2 = 0x8
  417: call 0x71
  418: if r0 != 0x0 goto +0x1f
  419: r1 = *(u64 *)(r10 - 0x50)
  420: r2 = *(u64 *)(r10 - 0x58)
  421: w3 = *(u16 *)(r7 + 0x6a)
  422: w3 s>>= 0xc
  423: r2 <<= r3
  424: r1 += r2
  425: *(u64 *)(r10 - 0x50) = r1
  426: if w9 == 0x1 goto +0x8
  427: r3 = *(u64 *)(r10 - 0x50)
  428: r1 = *(u64 *)(r7 + 0x60)
  429: r3 += r1
  430: r1 = r10
  431: r1 += -0x50
  432: r2 = 0x8
  433: call 0x70
  434: if r0 != 0x0 goto +0xf
  435: w1 = *(u8 *)(r7 + 0x71)
  436: w1 <<= 0x18
  437: w1 s>>= 0x18
  438: r2 = *(u64 *)(r10 - 0x50)
  439: w1 &= 0x3f
  440: r2 <<= r1
  441: *(u64 *)(r10 - 0x50) = r2
  442: w3 = *(u8 *)(r7 + 0x70)
  443: if w3 != 0x0 goto +0x2
  444: r2 >>= r1
  445: goto +0x1
  446: r2 s>>= r1
  447: *(u64 *)(r10 - 0x8) = r2
  448: w8 = 0x1
  449: goto +0x1
  450: w8 = 0x0
  451: r3 = *(u64 *)(r10 - 0x8)
  452: r2 = r8
  453: r1 = 0x4
  454: call UsdtProbes.Record
  455: *(u64 *)(r10 - 0x8) = 0x0
  456: r1 = r6
  457: call 0xae
  458: *(u32 *)(r10 - 0x90) = w0
  459: r1 = map[__bpf_usdt_specs] ll
  461: r2 = r10
  462: r2 += -0x90
  463: call 0x1
  464: r7 = r0
  465: if r7 == 0x0 goto +0x43
  466: w1 = *(u16 *)(r7 + 0x128)
  467: w1 <<= 0x10
  468: w1 s>>= 0x10
  469: if w1 s<= 0x5 goto +0x3f
  470: w9 = *(u8 *)(r7 + 0x80)
  471: *(u64 *)(r10 - 0x60) = 0x0
  472: if w9 != 0x0 goto +0x3
  473: r1 = *(u64 *)(r7 + 0x78)
  474: *(u64 *)(r10 - 0x60) = r1
  475: goto +0x2a
  476: r1 = r9
  477: w1 -= 0x1
  478: if w1 > 0x2 goto +0x2
  479: w1 = 0x1
  480: goto +0x1
  481: w1 = 0x0
  482: if w1 == 0x0 goto +0x32
  483: w1 = *(u16 *)(r7 + 0x86)
  484: r3 = r6
  485: r3 += r1
  486: r1 = r10
  487: r1 += -0x60
  488: r2 = 0x8
  489: call 0x71
  490: if r0 != 0x0 goto +0x2a
  491: if w9 != 0x3 goto +0x11
  492: *(u64 *)(r10 - 0x68) = 0x0
  493: w1 = *(u16 *)(r7 + 0x82)
  494: w1 &= 0xfff
  495: r3 = r6
  496: r3 += r1
  497: r1 = r10
  498: r1 += -0x68
  499: r2 = 0x8
  500: call 0x71
  501: if r0 != 0x0 goto +0x1f
  502: r1 = *(u64 *)(r10 - 0x60)
  503: r2 = *(u64 *)(r10 - 0x68)
  504: w3 = *(u16 *)(r7 + 0x82)
  505: w3 s>>= 0xc
  506: r2 <<= r3
  507: r1 += r2
  508: *(u64 *)(r10 - 0x60) = r1
  509: if w9 == 0x1 goto +0x8
  510: r3 = *(u64 *)(r10 - 0x60)
  511: r1 = *(u64 *)(r7 + 0x78)
  512: r3 += r1
  513: r1 = r10
  514: r1 += -0x60
  515: r2 = 0x8
  516: call 0x70
  517: if r0 != 0x0 goto +0xf
  518: w1 = *(u8 *)(r7 + 0x89)
  519: w1 <<= 0x18
  520: w1 s>>= 0x18
  521: r2 = *(u64 *)(r10 - 0x60)
  522: w1 &= 0x3f
  523: r2 <<= r1
  524: *(u64 *)(r10 - 0x60) = r2
  525: w3 = *(u8 *)(r7 + 0x88)
  526: if w3 != 0x0 goto +0x2
  527: r2 >>= r1
  528: goto +0x1
  529: r2 s>>= r1
  530: *(u64 *)(r10 - 0x8) = r2
  531: w8 = 0x1
  532: goto +0x1
  533: w8 = 0x0
  534: r3 = *(u64 *)(r10 - 0x8)
  535: r2 = r8
  536: r1 = 0x5
  537: call UsdtProbes.Record
  538: *(u64 *)(r10 - 0x8) = 0x0
  539: r1 = r6
  540: call 0xae
  541: *(u32 *)(r10 - 0x90) = w0
  542: r1 = map[__bpf_usdt_specs] ll
  544: r2 = r10
  545: r2 += -0x90
  546: call 0x1
  547: r7 = r0
  548: if r7 == 0x0 goto +0x43
  549: w1 = *(u16 *)(r7 + 0x128)
  550: w1 <<= 0x10
  551: w1 s>>= 0x10
  552: if w1 s<= 0x6 goto +0x3f
  553: w9 = *(u8 *)(r7 + 0x98)
  554: *(u64 *)(r10 - 0x70) = 0x0
  555: if w9 != 0x0 goto +0x3
  556: r1 = *(u64 *)(r7 + 0x90)
  557: *(u64 *)(r10 - 0x70) = r1
  558: goto +0x2a
  559: r1 = r9
  560: w1 -= 0x1
  561: if w1 > 0x2 goto +0x2
  562: w1 = 0x1
  563: goto +0x1
  564: w1 = 0x0
  565: if w1 == 0x0 goto +0x32
  566: w1 = *(u16 *)(r7 + 0x9e)
  567: r3 = r6
  568: r3 += r1
  569: r1 = r10
  570: r1 += -0x70
  571: r2 = 0x8
  572: call 0x71
  573: if r0 != 0x0 goto +0x2a
  574: if w9 != 0x3 goto +0x11
  575: *(u64 *)(r10 - 0x78) = 0x0
  576: w1 = *(u16 *)(r7 + 0x9a)
  577: w1 &= 0xfff
  578: r3 = r6
  579: r3 += r1
  580: r1 = r10
  581: r1 += -0x78
  582: r2 = 0x8
  583: call 0x71
  584: if r0 != 0x0 goto +0x1f
  585: r1 = *(u64 *)(r10 - 0x70)
  586: r2 = *(u64 *)(r10 - 0x78)
  587: w3 = *(u16 *)(r7 + 0x9a)
  588: w3 s>>= 0xc
  589: r2 <<= r3
  590: r1 += r2
  591: *(u64 *)(r10 - 0x70) = r1
  592: if w9 == 0x1 goto +0x8
  593: r3 = *(u64 *)(r10 - 0x70)
  594: r1 = *(u64 *)(r7 + 0x90)
  595: r3 += r1
  596: r1 = r10
  597: r1 += -0x70
  598: r2 = 0x8
  599: call 0x70
  600: if r0 != 0x0 goto +0xf
  601: w1 = *(u8 *)(r7 + 0xa1)
  602: w1 <<= 0x18
  603: w1 s>>= 0x18
  604: r2 = *(u64 *)(r10 - 0x70)
  605: w1 &= 0x3f
  606: r2 <<= r1
  607: *(u64 *)(r10 - 0x70) = r2
  608: w3 = *(u8 *)(r7 + 0xa0)
  609: if w3 != 0x0 goto +0x2
  610: r2 >>= r1
  611: goto +0x1
  612: r2 s>>= r1
  613: *(u64 *)(r10 - 0x8) = r2
  614: w8 = 0x1
  615: goto +0x1
  616: w8 = 0x0
  617: r3 = *(u64 *)(r10 - 0x8)
  618: r2 = r8
  619: r1 = 0x6
  620: call UsdtProbes.Record
  621: *(u64 *)(r10 - 0x8) = 0x0
  622: r1 = r6
  623: call 0xae
  624: *(u32 *)(r10 - 0x90) = w0
  625: r1 = map[__bpf_usdt_specs] ll
  627: r2 = r10
  628: r2 += -0x90
  629: call 0x1
  630: r7 = r0
  631: if r7 == 0x0 goto +0x43
  632: w1 = *(u16 *)(r7 + 0x128)
  633: w1 <<= 0x10
  634: w1 s>>= 0x10
  635: if w1 s<= 0x7 goto +0x3f
  636: w9 = *(u8 *)(r7 + 0xb0)
  637: *(u64 *)(r10 - 0x80) = 0x0
  638: if w9 != 0x0 goto +0x3
  639: r1 = *(u64 *)(r7 + 0xa8)
  640: *(u64 *)(r10 - 0x80) = r1
  641: goto +0x2a
  642: r1 = r9
  643: w1 -= 0x1
  644: if w1 > 0x2 goto +0x2
  645: w1 = 0x1
  646: goto +0x1
  647: w1 = 0x0
  648: if w1 == 0x0 goto +0x32
  649: w1 = *(u16 *)(r7 + 0xb6)
  650: r3 = r6
  651: r3 += r1
  652: r1 = r10
  653: r1 += -0x80
  654: r2 = 0x8
  655: call 0x71
  656: if r0 != 0x0 goto +0x2a
  657: if w9 != 0x3 goto +0x11
  658: *(u64 *)(r10 - 0x88) = 0x0
  659: w1 = *(u16 *)(r7 + 0xb2)
  660: w1 &= 0xfff
  661: r6 += r1
  662: r3 = r6
  663: r1 = r10
  664: r1 += -0x88
  665: r2 = 0x8
  666: call 0x71
  667: if r0 != 0x0 goto +0x1f
  668: r1 = *(u64 *)(r10 - 0x80)
  669: r2 = *(u64 *)(r10 - 0x88)
  670: w3 = *(u16 *)(r7 + 0xb2)
  671: w3 s>>= 0xc
  672: r2 <<= r3
  673: r1 += r2
  674: *(u64 *)(r10 - 0x80) = r1
  675: if w9 == 0x1 goto +0x8
  676: r3 = *(u64 *)(r10 - 0x80)
  677: r1 = *(u64 *)(r7 + 0xa8)
  678: r3 += r1
  679: r1 = r10
  680: r1 += -0x80
  681: r2 = 0x8
  682: call 0x70
  683: if r0 != 0x0 goto +0xf
  684: w1 = *(u8 *)(r7 + 0xb9)
  685: w1 <<= 0x18
  686: w1 s>>= 0x18
  687: r2 = *(u64 *)(r10 - 0x80)
  688: w1 &= 0x3f
  689: r2 <<= r1
  690: *(u64 *)(r10 - 0x80) = r2
  691: w3 = *(u8 *)(r7 + 0xb8)
  692: if w3 != 0x0 goto +0x2
  693: r2 >>= r1
  694: goto +0x1
  695: r2 s>>= r1
  696: *(u64 *)(r10 - 0x8) = r2
  697: w8 = 0x1
  698: goto +0x1
  699: w8 = 0x0
  700: r3 = *(u64 *)(r10 - 0x8)
  701: r2 = r8
  702: r1 = 0x7
  703: call UsdtProbes.Record
  704: w0 = 0x0
  705: exit
        ; insn 1: GlobalData Hits
        ; insn 5: GlobalData Hits
        ; insn 11: MapFd __bpf_usdt_specs
        ; insn 20: GlobalData Cookie
        ; insn 26: MapFd __bpf_usdt_specs
        ; insn 37: GlobalData Count
        ; insn 44: MapFd __bpf_usdt_specs
        ; insn 122: Call UsdtProbes.Record
        ; insn 127: MapFd __bpf_usdt_specs
        ; insn 205: Call UsdtProbes.Record
        ; insn 210: MapFd __bpf_usdt_specs
        ; insn 288: Call UsdtProbes.Record
        ; insn 293: MapFd __bpf_usdt_specs
        ; insn 371: Call UsdtProbes.Record
        ; insn 376: MapFd __bpf_usdt_specs
        ; insn 454: Call UsdtProbes.Record
        ; insn 459: MapFd __bpf_usdt_specs
        ; insn 537: Call UsdtProbes.Record
        ; insn 542: MapFd __bpf_usdt_specs
        ; insn 620: Call UsdtProbes.Record
        ; insn 625: MapFd __bpf_usdt_specs
        ; insn 703: Call UsdtProbes.Record

UsdtProbes.Typed:  ; 712 slots, stack 256 bytes (56 spilled)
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
   11: if r7 == 0x0 goto +0x43
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x3f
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
   28: if w1 == 0x0 goto +0x32
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2a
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
   47: if r0 != 0x0 goto +0x1f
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
   63: if r0 != 0x0 goto +0xf
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: w1 &= 0x3f
   69: r2 <<= r1
   70: *(u64 *)(r10 - 0x10) = r2
   71: w3 = *(u8 *)(r7 + 0x10)
   72: if w3 != 0x0 goto +0x2
   73: r2 >>= r1
   74: goto +0x1
   75: r2 s>>= r1
   76: *(u64 *)(r10 - 0x8) = r2
   77: w8 = 0x1
   78: goto +0x1
   79: w8 = 0x0
   80: if w8 != 0x0 goto +0x3
   81: r0 = 0x0
   82: *(u64 *)(r10 - 0xd0) = r0
   83: goto +0x2
   84: r0 = *(u64 *)(r10 - 0x8)
   85: *(u64 *)(r10 - 0xd0) = r0
   86: *(u64 *)(r10 - 0x20) = 0x0
   87: r1 = r6
   88: call 0xae
   89: *(u32 *)(r10 - 0xc8) = w0
   90: r1 = map[__bpf_usdt_specs] ll
   92: r2 = r10
   93: r2 += -0xc8
   94: call 0x1
   95: r8 = r0
   96: if r8 == 0x0 goto +0x43
   97: w1 = *(u16 *)(r8 + 0x128)
   98: w1 <<= 0x10
   99: w1 s>>= 0x10
  100: if w1 s<= 0x1 goto +0x3f
  101: w7 = *(u8 *)(r8 + 0x20)
  102: *(u64 *)(r10 - 0x28) = 0x0
  103: if w7 != 0x0 goto +0x3
  104: r1 = *(u64 *)(r8 + 0x18)
  105: *(u64 *)(r10 - 0x28) = r1
  106: goto +0x2a
  107: r1 = r7
  108: w1 -= 0x1
  109: if w1 > 0x2 goto +0x2
  110: w1 = 0x1
  111: goto +0x1
  112: w1 = 0x0
  113: if w1 == 0x0 goto +0x32
  114: w1 = *(u16 *)(r8 + 0x26)
  115: r3 = r6
  116: r3 += r1
  117: r1 = r10
  118: r1 += -0x28
  119: r2 = 0x8
  120: call 0x71
  121: if r0 != 0x0 goto +0x2a
  122: if w7 != 0x3 goto +0x11
  123: *(u64 *)(r10 - 0x30) = 0x0
  124: w1 = *(u16 *)(r8 + 0x22)
  125: w1 &= 0xfff
  126: r3 = r6
  127: r3 += r1
  128: r1 = r10
  129: r1 += -0x30
  130: r2 = 0x8
  131: call 0x71
  132: if r0 != 0x0 goto +0x1f
  133: r1 = *(u64 *)(r10 - 0x28)
  134: r2 = *(u64 *)(r10 - 0x30)
  135: w3 = *(u16 *)(r8 + 0x22)
  136: w3 s>>= 0xc
  137: r2 <<= r3
  138: r1 += r2
  139: *(u64 *)(r10 - 0x28) = r1
  140: if w7 == 0x1 goto +0x8
  141: r3 = *(u64 *)(r10 - 0x28)
  142: r1 = *(u64 *)(r8 + 0x18)
  143: r3 += r1
  144: r1 = r10
  145: r1 += -0x28
  146: r2 = 0x8
  147: call 0x70
  148: if r0 != 0x0 goto +0xf
  149: w1 = *(u8 *)(r8 + 0x29)
  150: w1 <<= 0x18
  151: w1 s>>= 0x18
  152: r2 = *(u64 *)(r10 - 0x28)
  153: w1 &= 0x3f
  154: r2 <<= r1
  155: *(u64 *)(r10 - 0x28) = r2
  156: w3 = *(u8 *)(r8 + 0x28)
  157: if w3 != 0x0 goto +0x2
  158: r2 >>= r1
  159: goto +0x1
  160: r2 s>>= r1
  161: *(u64 *)(r10 - 0x20) = r2
  162: w9 = 0x1
  163: goto +0x1
  164: w9 = 0x0
  165: if w9 != 0x0 goto +0x3
  166: r0 = 0x0
  167: *(u64 *)(r10 - 0xd8) = r0
  168: goto +0x2
  169: r0 = *(u64 *)(r10 - 0x20)
  170: *(u64 *)(r10 - 0xd8) = r0
  171: *(u64 *)(r10 - 0x38) = 0x0
  172: r1 = r6
  173: call 0xae
  174: *(u32 *)(r10 - 0xc8) = w0
  175: r1 = map[__bpf_usdt_specs] ll
  177: r2 = r10
  178: r2 += -0xc8
  179: call 0x1
  180: r8 = r0
  181: if r8 == 0x0 goto +0x43
  182: w1 = *(u16 *)(r8 + 0x128)
  183: w1 <<= 0x10
  184: w1 s>>= 0x10
  185: if w1 s<= 0x2 goto +0x3f
  186: w7 = *(u8 *)(r8 + 0x38)
  187: *(u64 *)(r10 - 0x40) = 0x0
  188: if w7 != 0x0 goto +0x3
  189: r1 = *(u64 *)(r8 + 0x30)
  190: *(u64 *)(r10 - 0x40) = r1
  191: goto +0x2a
  192: r1 = r7
  193: w1 -= 0x1
  194: if w1 > 0x2 goto +0x2
  195: w1 = 0x1
  196: goto +0x1
  197: w1 = 0x0
  198: if w1 == 0x0 goto +0x32
  199: w1 = *(u16 *)(r8 + 0x3e)
  200: r3 = r6
  201: r3 += r1
  202: r1 = r10
  203: r1 += -0x40
  204: r2 = 0x8
  205: call 0x71
  206: if r0 != 0x0 goto +0x2a
  207: if w7 != 0x3 goto +0x11
  208: *(u64 *)(r10 - 0x48) = 0x0
  209: w1 = *(u16 *)(r8 + 0x3a)
  210: w1 &= 0xfff
  211: r3 = r6
  212: r3 += r1
  213: r1 = r10
  214: r1 += -0x48
  215: r2 = 0x8
  216: call 0x71
  217: if r0 != 0x0 goto +0x1f
  218: r1 = *(u64 *)(r10 - 0x40)
  219: r2 = *(u64 *)(r10 - 0x48)
  220: w3 = *(u16 *)(r8 + 0x3a)
  221: w3 s>>= 0xc
  222: r2 <<= r3
  223: r1 += r2
  224: *(u64 *)(r10 - 0x40) = r1
  225: if w7 == 0x1 goto +0x8
  226: r3 = *(u64 *)(r10 - 0x40)
  227: r1 = *(u64 *)(r8 + 0x30)
  228: r3 += r1
  229: r1 = r10
  230: r1 += -0x40
  231: r2 = 0x8
  232: call 0x70
  233: if r0 != 0x0 goto +0xf
  234: w1 = *(u8 *)(r8 + 0x41)
  235: w1 <<= 0x18
  236: w1 s>>= 0x18
  237: r2 = *(u64 *)(r10 - 0x40)
  238: w1 &= 0x3f
  239: r2 <<= r1
  240: *(u64 *)(r10 - 0x40) = r2
  241: w3 = *(u8 *)(r8 + 0x40)
  242: if w3 != 0x0 goto +0x2
  243: r2 >>= r1
  244: goto +0x1
  245: r2 s>>= r1
  246: *(u64 *)(r10 - 0x38) = r2
  247: w9 = 0x1
  248: goto +0x1
  249: w9 = 0x0
  250: if w9 != 0x0 goto +0x3
  251: r0 = 0x0
  252: *(u64 *)(r10 - 0xe0) = r0
  253: goto +0x2
  254: r0 = *(u64 *)(r10 - 0x38)
  255: *(u64 *)(r10 - 0xe0) = r0
  256: *(u64 *)(r10 - 0x50) = 0x0
  257: r1 = r6
  258: call 0xae
  259: *(u32 *)(r10 - 0xc8) = w0
  260: r1 = map[__bpf_usdt_specs] ll
  262: r2 = r10
  263: r2 += -0xc8
  264: call 0x1
  265: r8 = r0
  266: if r8 == 0x0 goto +0x43
  267: w1 = *(u16 *)(r8 + 0x128)
  268: w1 <<= 0x10
  269: w1 s>>= 0x10
  270: if w1 s<= 0x3 goto +0x3f
  271: w7 = *(u8 *)(r8 + 0x50)
  272: *(u64 *)(r10 - 0x58) = 0x0
  273: if w7 != 0x0 goto +0x3
  274: r1 = *(u64 *)(r8 + 0x48)
  275: *(u64 *)(r10 - 0x58) = r1
  276: goto +0x2a
  277: r1 = r7
  278: w1 -= 0x1
  279: if w1 > 0x2 goto +0x2
  280: w1 = 0x1
  281: goto +0x1
  282: w1 = 0x0
  283: if w1 == 0x0 goto +0x32
  284: w1 = *(u16 *)(r8 + 0x56)
  285: r3 = r6
  286: r3 += r1
  287: r1 = r10
  288: r1 += -0x58
  289: r2 = 0x8
  290: call 0x71
  291: if r0 != 0x0 goto +0x2a
  292: if w7 != 0x3 goto +0x11
  293: *(u64 *)(r10 - 0x60) = 0x0
  294: w1 = *(u16 *)(r8 + 0x52)
  295: w1 &= 0xfff
  296: r3 = r6
  297: r3 += r1
  298: r1 = r10
  299: r1 += -0x60
  300: r2 = 0x8
  301: call 0x71
  302: if r0 != 0x0 goto +0x1f
  303: r1 = *(u64 *)(r10 - 0x58)
  304: r2 = *(u64 *)(r10 - 0x60)
  305: w3 = *(u16 *)(r8 + 0x52)
  306: w3 s>>= 0xc
  307: r2 <<= r3
  308: r1 += r2
  309: *(u64 *)(r10 - 0x58) = r1
  310: if w7 == 0x1 goto +0x8
  311: r3 = *(u64 *)(r10 - 0x58)
  312: r1 = *(u64 *)(r8 + 0x48)
  313: r3 += r1
  314: r1 = r10
  315: r1 += -0x58
  316: r2 = 0x8
  317: call 0x70
  318: if r0 != 0x0 goto +0xf
  319: w1 = *(u8 *)(r8 + 0x59)
  320: w1 <<= 0x18
  321: w1 s>>= 0x18
  322: r2 = *(u64 *)(r10 - 0x58)
  323: w1 &= 0x3f
  324: r2 <<= r1
  325: *(u64 *)(r10 - 0x58) = r2
  326: w3 = *(u8 *)(r8 + 0x58)
  327: if w3 != 0x0 goto +0x2
  328: r2 >>= r1
  329: goto +0x1
  330: r2 s>>= r1
  331: *(u64 *)(r10 - 0x50) = r2
  332: w9 = 0x1
  333: goto +0x1
  334: w9 = 0x0
  335: if w9 != 0x0 goto +0x3
  336: r0 = 0x0
  337: *(u64 *)(r10 - 0xe8) = r0
  338: goto +0x2
  339: r0 = *(u64 *)(r10 - 0x50)
  340: *(u64 *)(r10 - 0xe8) = r0
  341: *(u64 *)(r10 - 0x68) = 0x0
  342: r1 = r6
  343: call 0xae
  344: *(u32 *)(r10 - 0xc8) = w0
  345: r1 = map[__bpf_usdt_specs] ll
  347: r2 = r10
  348: r2 += -0xc8
  349: call 0x1
  350: r8 = r0
  351: if r8 == 0x0 goto +0x43
  352: w1 = *(u16 *)(r8 + 0x128)
  353: w1 <<= 0x10
  354: w1 s>>= 0x10
  355: if w1 s<= 0x4 goto +0x3f
  356: w7 = *(u8 *)(r8 + 0x68)
  357: *(u64 *)(r10 - 0x70) = 0x0
  358: if w7 != 0x0 goto +0x3
  359: r1 = *(u64 *)(r8 + 0x60)
  360: *(u64 *)(r10 - 0x70) = r1
  361: goto +0x2a
  362: r1 = r7
  363: w1 -= 0x1
  364: if w1 > 0x2 goto +0x2
  365: w1 = 0x1
  366: goto +0x1
  367: w1 = 0x0
  368: if w1 == 0x0 goto +0x32
  369: w1 = *(u16 *)(r8 + 0x6e)
  370: r3 = r6
  371: r3 += r1
  372: r1 = r10
  373: r1 += -0x70
  374: r2 = 0x8
  375: call 0x71
  376: if r0 != 0x0 goto +0x2a
  377: if w7 != 0x3 goto +0x11
  378: *(u64 *)(r10 - 0x78) = 0x0
  379: w1 = *(u16 *)(r8 + 0x6a)
  380: w1 &= 0xfff
  381: r3 = r6
  382: r3 += r1
  383: r1 = r10
  384: r1 += -0x78
  385: r2 = 0x8
  386: call 0x71
  387: if r0 != 0x0 goto +0x1f
  388: r1 = *(u64 *)(r10 - 0x70)
  389: r2 = *(u64 *)(r10 - 0x78)
  390: w3 = *(u16 *)(r8 + 0x6a)
  391: w3 s>>= 0xc
  392: r2 <<= r3
  393: r1 += r2
  394: *(u64 *)(r10 - 0x70) = r1
  395: if w7 == 0x1 goto +0x8
  396: r3 = *(u64 *)(r10 - 0x70)
  397: r1 = *(u64 *)(r8 + 0x60)
  398: r3 += r1
  399: r1 = r10
  400: r1 += -0x70
  401: r2 = 0x8
  402: call 0x70
  403: if r0 != 0x0 goto +0xf
  404: w1 = *(u8 *)(r8 + 0x71)
  405: w1 <<= 0x18
  406: w1 s>>= 0x18
  407: r2 = *(u64 *)(r10 - 0x70)
  408: w1 &= 0x3f
  409: r2 <<= r1
  410: *(u64 *)(r10 - 0x70) = r2
  411: w3 = *(u8 *)(r8 + 0x70)
  412: if w3 != 0x0 goto +0x2
  413: r2 >>= r1
  414: goto +0x1
  415: r2 s>>= r1
  416: *(u64 *)(r10 - 0x68) = r2
  417: w9 = 0x1
  418: goto +0x1
  419: w9 = 0x0
  420: if w9 != 0x0 goto +0x3
  421: r0 = 0x0
  422: *(u64 *)(r10 - 0xf0) = r0
  423: goto +0x2
  424: r0 = *(u64 *)(r10 - 0x68)
  425: *(u64 *)(r10 - 0xf0) = r0
  426: *(u64 *)(r10 - 0x80) = 0x0
  427: r1 = r6
  428: call 0xae
  429: *(u32 *)(r10 - 0xc8) = w0
  430: r1 = map[__bpf_usdt_specs] ll
  432: r2 = r10
  433: r2 += -0xc8
  434: call 0x1
  435: r8 = r0
  436: if r8 == 0x0 goto +0x43
  437: w1 = *(u16 *)(r8 + 0x128)
  438: w1 <<= 0x10
  439: w1 s>>= 0x10
  440: if w1 s<= 0x5 goto +0x3f
  441: w7 = *(u8 *)(r8 + 0x80)
  442: *(u64 *)(r10 - 0x88) = 0x0
  443: if w7 != 0x0 goto +0x3
  444: r1 = *(u64 *)(r8 + 0x78)
  445: *(u64 *)(r10 - 0x88) = r1
  446: goto +0x2a
  447: r1 = r7
  448: w1 -= 0x1
  449: if w1 > 0x2 goto +0x2
  450: w1 = 0x1
  451: goto +0x1
  452: w1 = 0x0
  453: if w1 == 0x0 goto +0x32
  454: w1 = *(u16 *)(r8 + 0x86)
  455: r3 = r6
  456: r3 += r1
  457: r1 = r10
  458: r1 += -0x88
  459: r2 = 0x8
  460: call 0x71
  461: if r0 != 0x0 goto +0x2a
  462: if w7 != 0x3 goto +0x11
  463: *(u64 *)(r10 - 0x90) = 0x0
  464: w1 = *(u16 *)(r8 + 0x82)
  465: w1 &= 0xfff
  466: r3 = r6
  467: r3 += r1
  468: r1 = r10
  469: r1 += -0x90
  470: r2 = 0x8
  471: call 0x71
  472: if r0 != 0x0 goto +0x1f
  473: r1 = *(u64 *)(r10 - 0x88)
  474: r2 = *(u64 *)(r10 - 0x90)
  475: w3 = *(u16 *)(r8 + 0x82)
  476: w3 s>>= 0xc
  477: r2 <<= r3
  478: r1 += r2
  479: *(u64 *)(r10 - 0x88) = r1
  480: if w7 == 0x1 goto +0x8
  481: r3 = *(u64 *)(r10 - 0x88)
  482: r1 = *(u64 *)(r8 + 0x78)
  483: r3 += r1
  484: r1 = r10
  485: r1 += -0x88
  486: r2 = 0x8
  487: call 0x70
  488: if r0 != 0x0 goto +0xf
  489: w1 = *(u8 *)(r8 + 0x89)
  490: w1 <<= 0x18
  491: w1 s>>= 0x18
  492: r2 = *(u64 *)(r10 - 0x88)
  493: w1 &= 0x3f
  494: r2 <<= r1
  495: *(u64 *)(r10 - 0x88) = r2
  496: w3 = *(u8 *)(r8 + 0x88)
  497: if w3 != 0x0 goto +0x2
  498: r2 >>= r1
  499: goto +0x1
  500: r2 s>>= r1
  501: *(u64 *)(r10 - 0x80) = r2
  502: w9 = 0x1
  503: goto +0x1
  504: w9 = 0x0
  505: if w9 != 0x0 goto +0x3
  506: r0 = 0x0
  507: *(u64 *)(r10 - 0xf8) = r0
  508: goto +0x2
  509: r0 = *(u64 *)(r10 - 0x80)
  510: *(u64 *)(r10 - 0xf8) = r0
  511: *(u64 *)(r10 - 0x98) = 0x0
  512: r1 = r6
  513: call 0xae
  514: *(u32 *)(r10 - 0xc8) = w0
  515: r1 = map[__bpf_usdt_specs] ll
  517: r2 = r10
  518: r2 += -0xc8
  519: call 0x1
  520: r8 = r0
  521: if r8 == 0x0 goto +0x43
  522: w1 = *(u16 *)(r8 + 0x128)
  523: w1 <<= 0x10
  524: w1 s>>= 0x10
  525: if w1 s<= 0x6 goto +0x3f
  526: w7 = *(u8 *)(r8 + 0x98)
  527: *(u64 *)(r10 - 0xa0) = 0x0
  528: if w7 != 0x0 goto +0x3
  529: r1 = *(u64 *)(r8 + 0x90)
  530: *(u64 *)(r10 - 0xa0) = r1
  531: goto +0x2a
  532: r1 = r7
  533: w1 -= 0x1
  534: if w1 > 0x2 goto +0x2
  535: w1 = 0x1
  536: goto +0x1
  537: w1 = 0x0
  538: if w1 == 0x0 goto +0x32
  539: w1 = *(u16 *)(r8 + 0x9e)
  540: r3 = r6
  541: r3 += r1
  542: r1 = r10
  543: r1 += -0xa0
  544: r2 = 0x8
  545: call 0x71
  546: if r0 != 0x0 goto +0x2a
  547: if w7 != 0x3 goto +0x11
  548: *(u64 *)(r10 - 0xa8) = 0x0
  549: w1 = *(u16 *)(r8 + 0x9a)
  550: w1 &= 0xfff
  551: r3 = r6
  552: r3 += r1
  553: r1 = r10
  554: r1 += -0xa8
  555: r2 = 0x8
  556: call 0x71
  557: if r0 != 0x0 goto +0x1f
  558: r1 = *(u64 *)(r10 - 0xa0)
  559: r2 = *(u64 *)(r10 - 0xa8)
  560: w3 = *(u16 *)(r8 + 0x9a)
  561: w3 s>>= 0xc
  562: r2 <<= r3
  563: r1 += r2
  564: *(u64 *)(r10 - 0xa0) = r1
  565: if w7 == 0x1 goto +0x8
  566: r3 = *(u64 *)(r10 - 0xa0)
  567: r1 = *(u64 *)(r8 + 0x90)
  568: r3 += r1
  569: r1 = r10
  570: r1 += -0xa0
  571: r2 = 0x8
  572: call 0x70
  573: if r0 != 0x0 goto +0xf
  574: w1 = *(u8 *)(r8 + 0xa1)
  575: w1 <<= 0x18
  576: w1 s>>= 0x18
  577: r2 = *(u64 *)(r10 - 0xa0)
  578: w1 &= 0x3f
  579: r2 <<= r1
  580: *(u64 *)(r10 - 0xa0) = r2
  581: w3 = *(u8 *)(r8 + 0xa0)
  582: if w3 != 0x0 goto +0x2
  583: r2 >>= r1
  584: goto +0x1
  585: r2 s>>= r1
  586: *(u64 *)(r10 - 0x98) = r2
  587: w9 = 0x1
  588: goto +0x1
  589: w9 = 0x0
  590: if w9 != 0x0 goto +0x3
  591: r0 = 0x0
  592: *(u64 *)(r10 - 0x100) = r0
  593: goto +0x2
  594: r0 = *(u64 *)(r10 - 0x98)
  595: *(u64 *)(r10 - 0x100) = r0
  596: *(u64 *)(r10 - 0xb0) = 0x0
  597: r1 = r6
  598: call 0xae
  599: *(u32 *)(r10 - 0xc8) = w0
  600: r1 = map[__bpf_usdt_specs] ll
  602: r2 = r10
  603: r2 += -0xc8
  604: call 0x1
  605: r8 = r0
  606: if r8 == 0x0 goto +0x43
  607: w1 = *(u16 *)(r8 + 0x128)
  608: w1 <<= 0x10
  609: w1 s>>= 0x10
  610: if w1 s<= 0x7 goto +0x3f
  611: w7 = *(u8 *)(r8 + 0xb0)
  612: *(u64 *)(r10 - 0xb8) = 0x0
  613: if w7 != 0x0 goto +0x3
  614: r1 = *(u64 *)(r8 + 0xa8)
  615: *(u64 *)(r10 - 0xb8) = r1
  616: goto +0x2a
  617: r1 = r7
  618: w1 -= 0x1
  619: if w1 > 0x2 goto +0x2
  620: w1 = 0x1
  621: goto +0x1
  622: w1 = 0x0
  623: if w1 == 0x0 goto +0x32
  624: w1 = *(u16 *)(r8 + 0xb6)
  625: r3 = r6
  626: r3 += r1
  627: r1 = r10
  628: r1 += -0xb8
  629: r2 = 0x8
  630: call 0x71
  631: if r0 != 0x0 goto +0x2a
  632: if w7 != 0x3 goto +0x11
  633: *(u64 *)(r10 - 0xc0) = 0x0
  634: w1 = *(u16 *)(r8 + 0xb2)
  635: w1 &= 0xfff
  636: r6 += r1
  637: r3 = r6
  638: r1 = r10
  639: r1 += -0xc0
  640: r2 = 0x8
  641: call 0x71
  642: if r0 != 0x0 goto +0x1f
  643: r1 = *(u64 *)(r10 - 0xb8)
  644: r2 = *(u64 *)(r10 - 0xc0)
  645: w3 = *(u16 *)(r8 + 0xb2)
  646: w3 s>>= 0xc
  647: r2 <<= r3
  648: r1 += r2
  649: *(u64 *)(r10 - 0xb8) = r1
  650: if w7 == 0x1 goto +0x8
  651: r3 = *(u64 *)(r10 - 0xb8)
  652: r1 = *(u64 *)(r8 + 0xa8)
  653: r3 += r1
  654: r1 = r10
  655: r1 += -0xb8
  656: r2 = 0x8
  657: call 0x70
  658: if r0 != 0x0 goto +0xf
  659: w1 = *(u8 *)(r8 + 0xb9)
  660: w1 <<= 0x18
  661: w1 s>>= 0x18
  662: r2 = *(u64 *)(r10 - 0xb8)
  663: w1 &= 0x3f
  664: r2 <<= r1
  665: *(u64 *)(r10 - 0xb8) = r2
  666: w3 = *(u8 *)(r8 + 0xb8)
  667: if w3 != 0x0 goto +0x2
  668: r2 >>= r1
  669: goto +0x1
  670: r2 s>>= r1
  671: *(u64 *)(r10 - 0xb0) = r2
  672: w9 = 0x1
  673: goto +0x1
  674: w9 = 0x0
  675: if w9 != 0x0 goto +0x2
  676: r1 = 0x0
  677: goto +0x1
  678: r1 = *(u64 *)(r10 - 0xb0)
  679: r2 = global[Number] ll
  681: r0 = *(u64 *)(r10 - 0xd0)
  682: *(u32 *)(r2 + 0x0) = w0
  683: r2 = global[Value] ll
  685: r0 = *(u64 *)(r10 - 0xd8)
  686: *(u64 *)(r2 + 0x0) = r0
  687: r2 = global[Constant] ll
  689: r0 = *(u64 *)(r10 - 0xe0)
  690: *(u32 *)(r2 + 0x0) = w0
  691: r2 = global[Second] ll
  693: r0 = *(u64 *)(r10 - 0xe8)
  694: *(u16 *)(r2 + 0x0) = w0
  695: r2 = global[Third] ll
  697: r0 = *(u64 *)(r10 - 0xf0)
  698: *(u8 *)(r2 + 0x0) = w0
  699: r2 = global[Element] ll
  701: r0 = *(u64 *)(r10 - 0xf8)
  702: *(u64 *)(r2 + 0x0) = r0
  703: r2 = global[Negative] ll
  705: r0 = *(u64 *)(r10 - 0x100)
  706: *(u32 *)(r2 + 0x0) = w0
  707: r2 = global[Beyond] ll
  709: *(u64 *)(r2 + 0x0) = r1
  710: w0 = 0x0
  711: exit
        ; insn 5: MapFd __bpf_usdt_specs
        ; insn 90: MapFd __bpf_usdt_specs
        ; insn 175: MapFd __bpf_usdt_specs
        ; insn 260: MapFd __bpf_usdt_specs
        ; insn 345: MapFd __bpf_usdt_specs
        ; insn 430: MapFd __bpf_usdt_specs
        ; insn 515: MapFd __bpf_usdt_specs
        ; insn 600: MapFd __bpf_usdt_specs
        ; insn 679: GlobalData Number
        ; insn 683: GlobalData Value
        ; insn 687: GlobalData Constant
        ; insn 691: GlobalData Second
        ; insn 695: GlobalData Third
        ; insn 699: GlobalData Element
        ; insn 703: GlobalData Negative
        ; insn 707: GlobalData Beyond

UsdtProbes.SumTwice:  ; 98 slots, stack 32 bytes (0 spilled)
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
   11: if r7 == 0x0 goto +0x43
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x3f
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
   28: if w1 == 0x0 goto +0x32
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2a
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
   47: if r0 != 0x0 goto +0x1f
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
   63: if r0 != 0x0 goto +0xf
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: w1 &= 0x3f
   69: r2 <<= r1
   70: *(u64 *)(r10 - 0x10) = r2
   71: w3 = *(u8 *)(r7 + 0x10)
   72: if w3 != 0x0 goto +0x2
   73: r2 >>= r1
   74: goto +0x1
   75: r2 s>>= r1
   76: *(u64 *)(r10 - 0x8) = r2
   77: w8 = 0x1
   78: goto +0x1
   79: w8 = 0x0
   80: if w8 != 0x0 goto +0x2
   81: r1 = 0x0
   82: goto +0x1
   83: r1 = *(u64 *)(r10 - 0x8)
   84: r2 = global[Sum] ll
   86: lock *(u64 *)(r2 + 0x0) += r1
   87: r7 = global[SumAgain] ll
   89: r1 = r6
   90: call UsdtProbes.First
   91: lock *(u64 *)(r7 + 0x0) += r0
   92: r1 = global[Hits] ll
   94: r2 = 0x1
   95: lock *(u64 *)(r1 + 0x0) += r2
   96: w0 = 0x0
   97: exit
        ; insn 5: MapFd __bpf_usdt_specs
        ; insn 84: GlobalData Sum
        ; insn 87: GlobalData SumAgain
        ; insn 90: Call UsdtProbes.First
        ; insn 92: GlobalData Hits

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

UsdtProbes.First:  ; 85 slots, stack 32 bytes (0 spilled)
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
   11: if r7 == 0x0 goto +0x43
   12: w1 = *(u16 *)(r7 + 0x128)
   13: w1 <<= 0x10
   14: w1 s>>= 0x10
   15: if w1 s<= 0x0 goto +0x3f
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
   28: if w1 == 0x0 goto +0x32
   29: w1 = *(u16 *)(r7 + 0xe)
   30: r3 = r6
   31: r3 += r1
   32: r1 = r10
   33: r1 += -0x10
   34: r2 = 0x8
   35: call 0x71
   36: if r0 != 0x0 goto +0x2a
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
   47: if r0 != 0x0 goto +0x1f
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
   63: if r0 != 0x0 goto +0xf
   64: w1 = *(u8 *)(r7 + 0x11)
   65: w1 <<= 0x18
   66: w1 s>>= 0x18
   67: r2 = *(u64 *)(r10 - 0x10)
   68: w1 &= 0x3f
   69: r2 <<= r1
   70: *(u64 *)(r10 - 0x10) = r2
   71: w3 = *(u8 *)(r7 + 0x10)
   72: if w3 != 0x0 goto +0x2
   73: r2 >>= r1
   74: goto +0x1
   75: r2 s>>= r1
   76: *(u64 *)(r10 - 0x8) = r2
   77: w8 = 0x1
   78: goto +0x1
   79: w8 = 0x0
   80: if w8 != 0x0 goto +0x2
   81: r0 = 0x0
   82: goto +0x1
   83: r0 = *(u64 *)(r10 - 0x8)
   84: exit
        ; insn 5: MapFd __bpf_usdt_specs
