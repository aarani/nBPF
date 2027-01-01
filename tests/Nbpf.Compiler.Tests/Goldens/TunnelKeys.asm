object Nbpf.Compiler.Fixtures.TunnelKeys

TunnelKeys.Encapsulate:  ; 51 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r3 = r1
    4: r3 += 0x6
    5: if r3 > r2 goto +0x2b
    6: w1 = *(u8 *)(r1 + 0x5)
    7: *(u32 *)(r10 - 0x38) = w1
    8: r1 = map[routes] ll
   10: r2 = r10
   11: r2 += -0x38
   12: call 0x1
   13: if r0 == 0x0 goto +0x23
   14: *(u64 *)(r10 - 0x30) = 0x0
   15: *(u64 *)(r10 - 0x28) = 0x0
   16: *(u64 *)(r10 - 0x20) = 0x0
   17: *(u64 *)(r10 - 0x18) = 0x0
   18: *(u64 *)(r10 - 0x10) = 0x0
   19: *(u32 *)(r10 - 0x8) = 0x0
   20: w1 = *(u32 *)(r0 + 0x8)
   21: *(u32 *)(r10 - 0x30) = w1
   22: w1 = *(u32 *)(r0 + 0xc)
   23: *(u32 *)(r10 - 0x2c) = w1
   24: w1 = *(u32 *)(r0 + 0x10)
   25: *(u32 *)(r10 - 0x28) = w1
   26: w1 = *(u32 *)(r0 + 0x14)
   27: *(u32 *)(r10 - 0x24) = w1
   28: w1 = *(u32 *)(r0 + 0x18)
   29: *(u32 *)(r10 - 0x20) = w1
   30: w1 = *(u8 *)(r0 + 0x30)
   31: *(u8 *)(r10 - 0x1c) = w1
   32: w1 = *(u8 *)(r0 + 0x31)
   33: *(u8 *)(r10 - 0x1b) = w1
   34: w1 = *(u32 *)(r0 + 0x2c)
   35: *(u32 *)(r10 - 0x18) = w1
   36: r4 = *(u64 *)(r0 + 0x0)
   37: r1 = r6
   38: r2 = r10
   39: r2 += -0x30
   40: r3 = 0x1c
   41: call 0x15
   42: r6 = r0
   43: r2 = r6
   44: r1 = 0x0
   45: call TunnelKeys.Store
   46: if r6 != 0x0 goto +0x2
   47: w0 = 0x0
   48: exit
   49: w0 = 0x2
   50: exit
        ; insn 8: MapFd routes
        ; insn 45: Call TunnelKeys.Store

TunnelKeys.EncapsulateWhole:  ; 59 slots, stack 56 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r3 = r1
    4: r3 += 0x6
    5: if r3 > r2 goto +0x33
    6: w1 = *(u8 *)(r1 + 0x5)
    7: *(u32 *)(r10 - 0x38) = w1
    8: r1 = map[routes] ll
   10: r2 = r10
   11: r2 += -0x38
   12: call 0x1
   13: if r0 == 0x0 goto +0x2b
   14: *(u64 *)(r10 - 0x30) = 0x0
   15: *(u64 *)(r10 - 0x28) = 0x0
   16: *(u64 *)(r10 - 0x20) = 0x0
   17: *(u64 *)(r10 - 0x18) = 0x0
   18: *(u64 *)(r10 - 0x10) = 0x0
   19: *(u32 *)(r10 - 0x8) = 0x0
   20: w1 = *(u32 *)(r0 + 0x8)
   21: *(u32 *)(r10 - 0x30) = w1
   22: w1 = *(u32 *)(r0 + 0xc)
   23: *(u32 *)(r10 - 0x2c) = w1
   24: w1 = *(u32 *)(r0 + 0x10)
   25: *(u32 *)(r10 - 0x28) = w1
   26: w1 = *(u32 *)(r0 + 0x14)
   27: *(u32 *)(r10 - 0x24) = w1
   28: w1 = *(u32 *)(r0 + 0x18)
   29: *(u32 *)(r10 - 0x20) = w1
   30: w1 = *(u32 *)(r0 + 0x1c)
   31: *(u32 *)(r10 - 0x14) = w1
   32: w1 = *(u32 *)(r0 + 0x20)
   33: *(u32 *)(r10 - 0x10) = w1
   34: w1 = *(u32 *)(r0 + 0x24)
   35: *(u32 *)(r10 - 0xc) = w1
   36: w1 = *(u32 *)(r0 + 0x28)
   37: *(u32 *)(r10 - 0x8) = w1
   38: w1 = *(u8 *)(r0 + 0x30)
   39: *(u8 *)(r10 - 0x1c) = w1
   40: w1 = *(u8 *)(r0 + 0x31)
   41: *(u8 *)(r10 - 0x1b) = w1
   42: w1 = *(u32 *)(r0 + 0x2c)
   43: *(u32 *)(r10 - 0x18) = w1
   44: r4 = *(u64 *)(r0 + 0x0)
   45: r1 = r6
   46: r2 = r10
   47: r2 += -0x30
   48: r3 = 0x2c
   49: call 0x15
   50: r6 = r0
   51: r2 = r6
   52: r1 = 0x0
   53: call TunnelKeys.Store
   54: if r6 != 0x0 goto +0x2
   55: w0 = 0x0
   56: exit
   57: w0 = 0x2
   58: exit
        ; insn 8: MapFd routes
        ; insn 53: Call TunnelKeys.Store

TunnelKeys.Decapsulate:  ; 68 slots, stack 112 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x70) = 0x0
    2: r1 = map[readFlags] ll
    4: r2 = r10
    5: r2 += -0x70
    6: call 0x1
    7: if r0 == 0x0 goto +0x3a
    8: r7 = *(u64 *)(r0 + 0x0)
    9: *(u64 *)(r10 - 0x30) = 0x0
   10: *(u64 *)(r10 - 0x28) = 0x0
   11: *(u64 *)(r10 - 0x20) = 0x0
   12: *(u64 *)(r10 - 0x18) = 0x0
   13: *(u64 *)(r10 - 0x10) = 0x0
   14: *(u32 *)(r10 - 0x8) = 0x0
   15: *(u64 *)(r10 - 0x68) = 0x0
   16: *(u64 *)(r10 - 0x60) = 0x0
   17: *(u64 *)(r10 - 0x58) = 0x0
   18: *(u64 *)(r10 - 0x50) = 0x0
   19: *(u64 *)(r10 - 0x48) = 0x0
   20: *(u64 *)(r10 - 0x40) = 0x0
   21: *(u64 *)(r10 - 0x38) = 0x0
   22: r1 = r6
   23: r4 = r7
   24: r2 = r10
   25: r2 += -0x30
   26: r3 = 0x1c
   27: call 0x14
   28: *(u64 *)(r10 - 0x68) = r0
   29: r1 = *(u64 *)(r10 - 0x68)
   30: *(u64 *)(r10 - 0x60) = r1
   31: r1 = *(u64 *)(r10 - 0x60)
   32: if r1 == 0x0 goto +0x8
   33: r7 |= 0x1
   34: r1 = r6
   35: r4 = r7
   36: r2 = r10
   37: r2 += -0x30
   38: r3 = 0x1c
   39: call 0x14
   40: *(u64 *)(r10 - 0x60) = r0
   41: w1 = *(u32 *)(r10 - 0x30)
   42: *(u32 *)(r10 - 0x58) = w1
   43: w1 = *(u32 *)(r10 - 0x2c)
   44: *(u32 *)(r10 - 0x54) = w1
   45: w1 = *(u32 *)(r10 - 0x28)
   46: *(u32 *)(r10 - 0x50) = w1
   47: w1 = *(u32 *)(r10 - 0x24)
   48: *(u32 *)(r10 - 0x4c) = w1
   49: w1 = *(u32 *)(r10 - 0x20)
   50: *(u32 *)(r10 - 0x48) = w1
   51: w1 = *(u8 *)(r10 - 0x1c)
   52: *(u8 *)(r10 - 0x34) = w1
   53: w1 = *(u8 *)(r10 - 0x1b)
   54: *(u8 *)(r10 - 0x33) = w1
   55: w1 = *(u16 *)(r10 - 0x1a)
   56: r1 = be16 r1
   57: *(u16 *)(r10 - 0x32) = w1
   58: r1 = map[received] ll
   60: r2 = r10
   61: r2 += -0x30
   62: r3 = r10
   63: r3 += -0x68
   64: r4 = 0x0
   65: call 0x2
   66: w0 = 0x0
   67: exit
        ; insn 2: MapFd readFlags
        ; insn 58: MapFd received

TunnelKeys.DecapsulateWhole:  ; 64 slots, stack 104 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u64 *)(r10 - 0x68) = 0x0
    8: *(u64 *)(r10 - 0x60) = 0x0
    9: *(u64 *)(r10 - 0x58) = 0x0
   10: *(u64 *)(r10 - 0x50) = 0x0
   11: *(u64 *)(r10 - 0x48) = 0x0
   12: *(u64 *)(r10 - 0x40) = 0x0
   13: *(u64 *)(r10 - 0x38) = 0x0
   14: r1 = r6
   15: r2 = r10
   16: r2 += -0x30
   17: r3 = 0x2c
   18: r4 = 0x0
   19: call 0x14
   20: *(u64 *)(r10 - 0x68) = r0
   21: r1 = *(u64 *)(r10 - 0x68)
   22: *(u64 *)(r10 - 0x60) = r1
   23: r1 = *(u64 *)(r10 - 0x60)
   24: if r1 == 0x0 goto +0x7
   25: r1 = r6
   26: r2 = r10
   27: r2 += -0x30
   28: r3 = 0x2c
   29: r4 = 0x1
   30: call 0x14
   31: *(u64 *)(r10 - 0x60) = r0
   32: w1 = *(u32 *)(r10 - 0x30)
   33: *(u32 *)(r10 - 0x58) = w1
   34: w1 = *(u32 *)(r10 - 0x2c)
   35: *(u32 *)(r10 - 0x54) = w1
   36: w1 = *(u32 *)(r10 - 0x28)
   37: *(u32 *)(r10 - 0x50) = w1
   38: w1 = *(u32 *)(r10 - 0x24)
   39: *(u32 *)(r10 - 0x4c) = w1
   40: w1 = *(u32 *)(r10 - 0x20)
   41: *(u32 *)(r10 - 0x48) = w1
   42: w1 = *(u32 *)(r10 - 0x14)
   43: *(u32 *)(r10 - 0x44) = w1
   44: w1 = *(u32 *)(r10 - 0x10)
   45: *(u32 *)(r10 - 0x40) = w1
   46: w1 = *(u32 *)(r10 - 0xc)
   47: *(u32 *)(r10 - 0x3c) = w1
   48: w1 = *(u32 *)(r10 - 0x8)
   49: *(u32 *)(r10 - 0x38) = w1
   50: w1 = *(u8 *)(r10 - 0x1c)
   51: *(u8 *)(r10 - 0x34) = w1
   52: w1 = *(u8 *)(r10 - 0x1b)
   53: *(u8 *)(r10 - 0x33) = w1
   54: r1 = map[received] ll
   56: r2 = r10
   57: r2 += -0x30
   58: r3 = r10
   59: r3 += -0x68
   60: r4 = 0x0
   61: call 0x2
   62: w0 = 0x0
   63: exit
        ; insn 54: MapFd received

TunnelKeys.SetSizes:  ; 104 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u32 *)(r10 - 0x30) = 0x1
    8: *(u32 *)(r10 - 0x2c) = 0xa000002
    9: r1 = r6
   10: r2 = r10
   11: r2 += -0x30
   12: r3 = 0x2c
   13: r4 = 0x0
   14: call 0x15
   15: r2 = r0
   16: r1 = 0x1
   17: call TunnelKeys.Store
   18: r1 = r6
   19: r2 = r10
   20: r2 += -0x30
   21: r3 = 0x1c
   22: r4 = 0x0
   23: call 0x15
   24: r2 = r0
   25: r1 = 0x2
   26: call TunnelKeys.Store
   27: r1 = r6
   28: r2 = r10
   29: r2 += -0x30
   30: r3 = 0x18
   31: r4 = 0x0
   32: call 0x15
   33: r2 = r0
   34: r1 = 0x3
   35: call TunnelKeys.Store
   36: r1 = r6
   37: r2 = r10
   38: r2 += -0x30
   39: r3 = 0x8
   40: r4 = 0x0
   41: call 0x15
   42: r2 = r0
   43: r1 = 0x4
   44: call TunnelKeys.Store
   45: r1 = r6
   46: r2 = r10
   47: r2 += -0x30
   48: r3 = 0xc
   49: r4 = 0x0
   50: call 0x15
   51: r2 = r0
   52: r1 = 0x5
   53: call TunnelKeys.Store
   54: r1 = r6
   55: r2 = r10
   56: r2 += -0x30
   57: r3 = 0x1c
   58: r4 = 0x8000
   59: call 0x15
   60: r2 = r0
   61: r1 = 0x6
   62: call TunnelKeys.Store
   63: r1 = r6
   64: r2 = r10
   65: r2 += -0x30
   66: r3 = 0x1c
   67: r4 = 0x10
   68: call 0x15
   69: r2 = r0
   70: r1 = 0x7
   71: call TunnelKeys.Store
   72: *(u16 *)(r10 - 0x1a) = 0x1
   73: r1 = r6
   74: r2 = r10
   75: r2 += -0x30
   76: r3 = 0x1c
   77: r4 = 0x0
   78: call 0x15
   79: r2 = r0
   80: r1 = 0x8
   81: call TunnelKeys.Store
   82: *(u16 *)(r10 - 0x1a) = 0x0
   83: *(u32 *)(r10 - 0x18) = 0x1
   84: r1 = r6
   85: r2 = r10
   86: r2 += -0x30
   87: r3 = 0x1c
   88: r4 = 0x0
   89: call 0x15
   90: r2 = r0
   91: r1 = 0x9
   92: call TunnelKeys.Store
   93: r1 = r6
   94: r2 = r10
   95: r2 += -0x30
   96: r3 = 0x1c
   97: r4 = 0x1
   98: call 0x15
   99: r2 = r0
  100: r1 = 0xa
  101: call TunnelKeys.Store
  102: w0 = 0x0
  103: exit
        ; insn 17: Call TunnelKeys.Store
        ; insn 26: Call TunnelKeys.Store
        ; insn 35: Call TunnelKeys.Store
        ; insn 44: Call TunnelKeys.Store
        ; insn 53: Call TunnelKeys.Store
        ; insn 62: Call TunnelKeys.Store
        ; insn 71: Call TunnelKeys.Store
        ; insn 81: Call TunnelKeys.Store
        ; insn 92: Call TunnelKeys.Store
        ; insn 101: Call TunnelKeys.Store

TunnelKeys.GetSizes:  ; 131 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u32 *)(r10 - 0x30) = 0xffff
    8: r1 = r6
    9: r2 = r10
   10: r2 += -0x30
   11: r3 = 0x1c
   12: r4 = 0x0
   13: call 0x14
   14: r2 = r0
   15: r1 = 0x10
   16: call TunnelKeys.Store
   17: w2 = *(u32 *)(r10 - 0x30)
   18: r1 = 0x11
   19: call TunnelKeys.Store
   20: *(u32 *)(r10 - 0x30) = 0xffff
   21: r1 = r6
   22: r2 = r10
   23: r2 += -0x30
   24: r3 = 0x1c
   25: r4 = 0x1
   26: call 0x14
   27: r2 = r0
   28: r1 = 0x12
   29: call TunnelKeys.Store
   30: w2 = *(u32 *)(r10 - 0x30)
   31: r1 = 0x13
   32: call TunnelKeys.Store
   33: r1 = r6
   34: r2 = r10
   35: r2 += -0x30
   36: r3 = 0x2c
   37: r4 = 0x0
   38: call 0x14
   39: r2 = r0
   40: r1 = 0x14
   41: call TunnelKeys.Store
   42: r1 = r6
   43: r2 = r10
   44: r2 += -0x30
   45: r3 = 0x18
   46: r4 = 0x0
   47: call 0x14
   48: r2 = r0
   49: r1 = 0x15
   50: call TunnelKeys.Store
   51: *(u64 *)(r10 - 0x30) = 0x0
   52: *(u64 *)(r10 - 0x28) = 0x0
   53: *(u64 *)(r10 - 0x20) = 0x0
   54: *(u64 *)(r10 - 0x18) = 0x0
   55: *(u64 *)(r10 - 0x10) = 0x0
   56: *(u32 *)(r10 - 0x8) = 0x0
   57: r1 = r6
   58: r2 = r10
   59: r2 += -0x30
   60: r3 = 0x8
   61: r4 = 0x0
   62: call 0x14
   63: r2 = r0
   64: r1 = 0x16
   65: call TunnelKeys.Store
   66: w2 = *(u32 *)(r10 - 0x30)
   67: r1 = 0x17
   68: call TunnelKeys.Store
   69: w2 = *(u32 *)(r10 - 0x2c)
   70: r1 = 0x18
   71: call TunnelKeys.Store
   72: r1 = r6
   73: r2 = r10
   74: r2 += -0x30
   75: r3 = 0xc
   76: r4 = 0x0
   77: call 0x14
   78: r2 = r0
   79: r1 = 0x19
   80: call TunnelKeys.Store
   81: r1 = r6
   82: r2 = r10
   83: r2 += -0x30
   84: r3 = 0x1c
   85: r4 = 0x8000
   86: call 0x14
   87: r2 = r0
   88: r1 = 0x1a
   89: call TunnelKeys.Store
   90: r1 = r6
   91: r2 = r10
   92: r2 += -0x30
   93: r3 = 0x1c
   94: r4 = 0x10
   95: call 0x14
   96: r2 = r0
   97: r1 = 0x1b
   98: call TunnelKeys.Store
   99: r1 = r6
  100: r2 = r10
  101: r2 += -0x30
  102: r3 = 0x8
  103: r4 = 0x1
  104: call 0x14
  105: r2 = r0
  106: r1 = 0x1c
  107: call TunnelKeys.Store
  108: r1 = r6
  109: r2 = r10
  110: r2 += -0x30
  111: r3 = 0x18
  112: r4 = 0x1
  113: call 0x14
  114: r2 = r0
  115: r1 = 0x1d
  116: call TunnelKeys.Store
  117: r1 = r6
  118: r2 = r10
  119: r2 += -0x30
  120: r3 = 0x2c
  121: r4 = 0x1
  122: call 0x14
  123: r2 = r0
  124: r1 = 0x1e
  125: call TunnelKeys.Store
  126: r1 = 0x1f
  127: r2 = 0x1
  128: call TunnelKeys.Store
  129: w0 = 0x0
  130: exit
        ; insn 16: Call TunnelKeys.Store
        ; insn 19: Call TunnelKeys.Store
        ; insn 29: Call TunnelKeys.Store
        ; insn 32: Call TunnelKeys.Store
        ; insn 41: Call TunnelKeys.Store
        ; insn 50: Call TunnelKeys.Store
        ; insn 65: Call TunnelKeys.Store
        ; insn 68: Call TunnelKeys.Store
        ; insn 71: Call TunnelKeys.Store
        ; insn 80: Call TunnelKeys.Store
        ; insn 89: Call TunnelKeys.Store
        ; insn 98: Call TunnelKeys.Store
        ; insn 107: Call TunnelKeys.Store
        ; insn 116: Call TunnelKeys.Store
        ; insn 125: Call TunnelKeys.Store
        ; insn 128: Call TunnelKeys.Store

TunnelKeys.Store:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[results] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: *(u64 *)(r0 + 0x0) = r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd results
