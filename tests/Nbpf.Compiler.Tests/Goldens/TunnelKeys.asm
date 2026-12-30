object Nbpf.Compiler.Fixtures.TunnelKeys

TunnelKeys.Encapsulate:  ; 63 slots, stack 64 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r1 += 0x5
    4: r3 = r1
    5: r3 += 0x1
    6: if r3 > r2 goto +0x36
    7: w1 = *(u8 *)(r1 + 0x0)
    8: *(u8 *)(r10 - 0x8) = w1
    9: goto +0x2
   10: w0 = 0x2
   11: exit
   12: w1 = *(u8 *)(r10 - 0x8)
   13: *(u32 *)(r10 - 0x40) = w1
   14: r1 = map[routes] ll
   16: r2 = r10
   17: r2 += -0x40
   18: call 0x1
   19: r1 = r0
   20: if r1 == 0x0 goto +0x26
   21: *(u64 *)(r10 - 0x38) = 0x0
   22: *(u64 *)(r10 - 0x30) = 0x0
   23: *(u64 *)(r10 - 0x28) = 0x0
   24: *(u64 *)(r10 - 0x20) = 0x0
   25: *(u64 *)(r10 - 0x18) = 0x0
   26: *(u32 *)(r10 - 0x10) = 0x0
   27: w2 = *(u32 *)(r1 + 0x8)
   28: *(u32 *)(r10 - 0x38) = w2
   29: w2 = *(u32 *)(r1 + 0xc)
   30: *(u32 *)(r10 - 0x34) = w2
   31: w2 = *(u32 *)(r1 + 0x10)
   32: *(u32 *)(r10 - 0x30) = w2
   33: w2 = *(u32 *)(r1 + 0x14)
   34: *(u32 *)(r10 - 0x2c) = w2
   35: w2 = *(u32 *)(r1 + 0x18)
   36: *(u32 *)(r10 - 0x28) = w2
   37: w2 = *(u8 *)(r1 + 0x30)
   38: *(u8 *)(r10 - 0x24) = w2
   39: w2 = *(u8 *)(r1 + 0x31)
   40: *(u8 *)(r10 - 0x23) = w2
   41: w2 = *(u32 *)(r1 + 0x2c)
   42: *(u32 *)(r10 - 0x20) = w2
   43: r1 = *(u64 *)(r1 + 0x0)
   44: r4 = r1
   45: r1 = r6
   46: r2 = r10
   47: r2 += -0x38
   48: r3 = 0x1c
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
   59: w0 = 0x2
   60: exit
   61: *(u8 *)(r10 - 0x8) = 0x0
   62: goto -0x35
        ; insn 14: MapFd routes
        ; insn 53: Call TunnelKeys.Store

TunnelKeys.EncapsulateWhole:  ; 71 slots, stack 64 bytes (0 spilled)
    0: r6 = r1
    1: w1 = *(u32 *)(r6 + 0x4c)
    2: w2 = *(u32 *)(r6 + 0x50)
    3: r1 += 0x5
    4: r3 = r1
    5: r3 += 0x1
    6: if r3 > r2 goto +0x3e
    7: w1 = *(u8 *)(r1 + 0x0)
    8: *(u8 *)(r10 - 0x8) = w1
    9: goto +0x2
   10: w0 = 0x2
   11: exit
   12: w1 = *(u8 *)(r10 - 0x8)
   13: *(u32 *)(r10 - 0x40) = w1
   14: r1 = map[routes] ll
   16: r2 = r10
   17: r2 += -0x40
   18: call 0x1
   19: r1 = r0
   20: if r1 == 0x0 goto +0x2e
   21: *(u64 *)(r10 - 0x38) = 0x0
   22: *(u64 *)(r10 - 0x30) = 0x0
   23: *(u64 *)(r10 - 0x28) = 0x0
   24: *(u64 *)(r10 - 0x20) = 0x0
   25: *(u64 *)(r10 - 0x18) = 0x0
   26: *(u32 *)(r10 - 0x10) = 0x0
   27: w2 = *(u32 *)(r1 + 0x8)
   28: *(u32 *)(r10 - 0x38) = w2
   29: w2 = *(u32 *)(r1 + 0xc)
   30: *(u32 *)(r10 - 0x34) = w2
   31: w2 = *(u32 *)(r1 + 0x10)
   32: *(u32 *)(r10 - 0x30) = w2
   33: w2 = *(u32 *)(r1 + 0x14)
   34: *(u32 *)(r10 - 0x2c) = w2
   35: w2 = *(u32 *)(r1 + 0x18)
   36: *(u32 *)(r10 - 0x28) = w2
   37: w2 = *(u32 *)(r1 + 0x1c)
   38: *(u32 *)(r10 - 0x1c) = w2
   39: w2 = *(u32 *)(r1 + 0x20)
   40: *(u32 *)(r10 - 0x18) = w2
   41: w2 = *(u32 *)(r1 + 0x24)
   42: *(u32 *)(r10 - 0x14) = w2
   43: w2 = *(u32 *)(r1 + 0x28)
   44: *(u32 *)(r10 - 0x10) = w2
   45: w2 = *(u8 *)(r1 + 0x30)
   46: *(u8 *)(r10 - 0x24) = w2
   47: w2 = *(u8 *)(r1 + 0x31)
   48: *(u8 *)(r10 - 0x23) = w2
   49: w2 = *(u32 *)(r1 + 0x2c)
   50: *(u32 *)(r10 - 0x20) = w2
   51: r1 = *(u64 *)(r1 + 0x0)
   52: r4 = r1
   53: r1 = r6
   54: r2 = r10
   55: r2 += -0x38
   56: r3 = 0x2c
   57: call 0x15
   58: r6 = r0
   59: r2 = r6
   60: r1 = 0x0
   61: call TunnelKeys.Store
   62: if r6 != 0x0 goto +0x2
   63: w0 = 0x0
   64: exit
   65: w0 = 0x2
   66: exit
   67: w0 = 0x2
   68: exit
   69: *(u8 *)(r10 - 0x8) = 0x0
   70: goto -0x3d
        ; insn 14: MapFd routes
        ; insn 61: Call TunnelKeys.Store

TunnelKeys.Decapsulate:  ; 77 slots, stack 112 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x70) = 0x0
    2: r1 = map[readFlags] ll
    4: r2 = r10
    5: r2 += -0x70
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x42
    9: r7 = *(u64 *)(r1 + 0x0)
   10: *(u64 *)(r10 - 0x30) = 0x0
   11: *(u64 *)(r10 - 0x28) = 0x0
   12: *(u64 *)(r10 - 0x20) = 0x0
   13: *(u64 *)(r10 - 0x18) = 0x0
   14: *(u64 *)(r10 - 0x10) = 0x0
   15: *(u32 *)(r10 - 0x8) = 0x0
   16: *(u64 *)(r10 - 0x68) = 0x0
   17: *(u64 *)(r10 - 0x60) = 0x0
   18: *(u64 *)(r10 - 0x58) = 0x0
   19: *(u64 *)(r10 - 0x50) = 0x0
   20: *(u64 *)(r10 - 0x48) = 0x0
   21: *(u64 *)(r10 - 0x40) = 0x0
   22: *(u64 *)(r10 - 0x38) = 0x0
   23: r1 = r6
   24: r4 = r7
   25: r2 = r10
   26: r2 += -0x30
   27: r3 = 0x1c
   28: call 0x14
   29: r1 = r0
   30: *(u64 *)(r10 - 0x68) = r1
   31: r1 = *(u64 *)(r10 - 0x68)
   32: *(u64 *)(r10 - 0x60) = r1
   33: r1 = *(u64 *)(r10 - 0x60)
   34: if r1 == 0x0 goto +0xb
   35: r1 = 0x1
   36: r2 = r7
   37: r2 |= r1
   38: r1 = r6
   39: r4 = r2
   40: r2 = r10
   41: r2 += -0x30
   42: r3 = 0x1c
   43: call 0x14
   44: r1 = r0
   45: *(u64 *)(r10 - 0x60) = r1
   46: w1 = *(u32 *)(r10 - 0x30)
   47: *(u32 *)(r10 - 0x58) = w1
   48: w1 = *(u32 *)(r10 - 0x2c)
   49: *(u32 *)(r10 - 0x54) = w1
   50: w1 = *(u32 *)(r10 - 0x28)
   51: *(u32 *)(r10 - 0x50) = w1
   52: w1 = *(u32 *)(r10 - 0x24)
   53: *(u32 *)(r10 - 0x4c) = w1
   54: w1 = *(u32 *)(r10 - 0x20)
   55: *(u32 *)(r10 - 0x48) = w1
   56: w1 = *(u8 *)(r10 - 0x1c)
   57: *(u8 *)(r10 - 0x34) = w1
   58: w1 = *(u8 *)(r10 - 0x1b)
   59: *(u8 *)(r10 - 0x33) = w1
   60: w1 = *(u16 *)(r10 - 0x1a)
   61: w1 = w1
   62: r1 = be16 r1
   63: *(u16 *)(r10 - 0x32) = w1
   64: r1 = 0x0
   65: r4 = r1
   66: r1 = map[received] ll
   68: r2 = r10
   69: r2 += -0x30
   70: r3 = r10
   71: r3 += -0x68
   72: call 0x2
   73: w0 = 0x0
   74: exit
   75: w0 = 0x0
   76: exit
        ; insn 2: MapFd readFlags
        ; insn 66: MapFd received

TunnelKeys.DecapsulateWhole:  ; 69 slots, stack 104 bytes (0 spilled)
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
   14: r1 = 0x0
   15: r4 = r1
   16: r1 = r6
   17: r2 = r10
   18: r2 += -0x30
   19: r3 = 0x2c
   20: call 0x14
   21: r1 = r0
   22: *(u64 *)(r10 - 0x68) = r1
   23: r1 = *(u64 *)(r10 - 0x68)
   24: *(u64 *)(r10 - 0x60) = r1
   25: r1 = *(u64 *)(r10 - 0x60)
   26: if r1 == 0x0 goto +0x9
   27: r1 = 0x1
   28: r4 = r1
   29: r1 = r6
   30: r2 = r10
   31: r2 += -0x30
   32: r3 = 0x2c
   33: call 0x14
   34: r1 = r0
   35: *(u64 *)(r10 - 0x60) = r1
   36: w1 = *(u32 *)(r10 - 0x30)
   37: *(u32 *)(r10 - 0x58) = w1
   38: w1 = *(u32 *)(r10 - 0x2c)
   39: *(u32 *)(r10 - 0x54) = w1
   40: w1 = *(u32 *)(r10 - 0x28)
   41: *(u32 *)(r10 - 0x50) = w1
   42: w1 = *(u32 *)(r10 - 0x24)
   43: *(u32 *)(r10 - 0x4c) = w1
   44: w1 = *(u32 *)(r10 - 0x20)
   45: *(u32 *)(r10 - 0x48) = w1
   46: w1 = *(u32 *)(r10 - 0x14)
   47: *(u32 *)(r10 - 0x44) = w1
   48: w1 = *(u32 *)(r10 - 0x10)
   49: *(u32 *)(r10 - 0x40) = w1
   50: w1 = *(u32 *)(r10 - 0xc)
   51: *(u32 *)(r10 - 0x3c) = w1
   52: w1 = *(u32 *)(r10 - 0x8)
   53: *(u32 *)(r10 - 0x38) = w1
   54: w1 = *(u8 *)(r10 - 0x1c)
   55: *(u8 *)(r10 - 0x34) = w1
   56: w1 = *(u8 *)(r10 - 0x1b)
   57: *(u8 *)(r10 - 0x33) = w1
   58: r1 = 0x0
   59: r4 = r1
   60: r1 = map[received] ll
   62: r2 = r10
   63: r2 += -0x30
   64: r3 = r10
   65: r3 += -0x68
   66: call 0x2
   67: w0 = 0x0
   68: exit
        ; insn 60: MapFd received

TunnelKeys.SetSizes:  ; 124 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u32 *)(r10 - 0x30) = 0x1
    8: *(u32 *)(r10 - 0x2c) = 0xa000002
    9: r1 = 0x0
   10: r4 = r1
   11: r1 = r6
   12: r2 = r10
   13: r2 += -0x30
   14: r3 = 0x2c
   15: call 0x15
   16: r1 = r0
   17: r2 = r1
   18: r1 = 0x1
   19: call TunnelKeys.Store
   20: r1 = 0x0
   21: r4 = r1
   22: r1 = r6
   23: r2 = r10
   24: r2 += -0x30
   25: r3 = 0x1c
   26: call 0x15
   27: r1 = r0
   28: r2 = r1
   29: r1 = 0x2
   30: call TunnelKeys.Store
   31: r1 = 0x0
   32: r4 = r1
   33: r1 = r6
   34: r2 = r10
   35: r2 += -0x30
   36: r3 = 0x18
   37: call 0x15
   38: r1 = r0
   39: r2 = r1
   40: r1 = 0x3
   41: call TunnelKeys.Store
   42: r1 = 0x0
   43: r4 = r1
   44: r1 = r6
   45: r2 = r10
   46: r2 += -0x30
   47: r3 = 0x8
   48: call 0x15
   49: r1 = r0
   50: r2 = r1
   51: r1 = 0x4
   52: call TunnelKeys.Store
   53: r1 = 0x0
   54: r4 = r1
   55: r1 = r6
   56: r2 = r10
   57: r2 += -0x30
   58: r3 = 0xc
   59: call 0x15
   60: r1 = r0
   61: r2 = r1
   62: r1 = 0x5
   63: call TunnelKeys.Store
   64: r1 = 0x8000
   65: r4 = r1
   66: r1 = r6
   67: r2 = r10
   68: r2 += -0x30
   69: r3 = 0x1c
   70: call 0x15
   71: r1 = r0
   72: r2 = r1
   73: r1 = 0x6
   74: call TunnelKeys.Store
   75: r1 = 0x10
   76: r4 = r1
   77: r1 = r6
   78: r2 = r10
   79: r2 += -0x30
   80: r3 = 0x1c
   81: call 0x15
   82: r1 = r0
   83: r2 = r1
   84: r1 = 0x7
   85: call TunnelKeys.Store
   86: *(u16 *)(r10 - 0x1a) = 0x1
   87: r1 = 0x0
   88: r4 = r1
   89: r1 = r6
   90: r2 = r10
   91: r2 += -0x30
   92: r3 = 0x1c
   93: call 0x15
   94: r1 = r0
   95: r2 = r1
   96: r1 = 0x8
   97: call TunnelKeys.Store
   98: *(u16 *)(r10 - 0x1a) = 0x0
   99: *(u32 *)(r10 - 0x18) = 0x1
  100: r1 = 0x0
  101: r4 = r1
  102: r1 = r6
  103: r2 = r10
  104: r2 += -0x30
  105: r3 = 0x1c
  106: call 0x15
  107: r1 = r0
  108: r2 = r1
  109: r1 = 0x9
  110: call TunnelKeys.Store
  111: r1 = 0x1
  112: r4 = r1
  113: r1 = r6
  114: r2 = r10
  115: r2 += -0x30
  116: r3 = 0x1c
  117: call 0x15
  118: r1 = r0
  119: r2 = r1
  120: r1 = 0xa
  121: call TunnelKeys.Store
  122: w0 = 0x0
  123: exit
        ; insn 19: Call TunnelKeys.Store
        ; insn 30: Call TunnelKeys.Store
        ; insn 41: Call TunnelKeys.Store
        ; insn 52: Call TunnelKeys.Store
        ; insn 63: Call TunnelKeys.Store
        ; insn 74: Call TunnelKeys.Store
        ; insn 85: Call TunnelKeys.Store
        ; insn 97: Call TunnelKeys.Store
        ; insn 110: Call TunnelKeys.Store
        ; insn 121: Call TunnelKeys.Store

TunnelKeys.GetSizes:  ; 162 slots, stack 48 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x30) = 0x0
    2: *(u64 *)(r10 - 0x28) = 0x0
    3: *(u64 *)(r10 - 0x20) = 0x0
    4: *(u64 *)(r10 - 0x18) = 0x0
    5: *(u64 *)(r10 - 0x10) = 0x0
    6: *(u32 *)(r10 - 0x8) = 0x0
    7: *(u32 *)(r10 - 0x30) = 0xffff
    8: r1 = 0x0
    9: r4 = r1
   10: r1 = r6
   11: r2 = r10
   12: r2 += -0x30
   13: r3 = 0x1c
   14: call 0x14
   15: r1 = r0
   16: r2 = r1
   17: r1 = 0x10
   18: call TunnelKeys.Store
   19: w1 = *(u32 *)(r10 - 0x30)
   20: w1 = w1
   21: r2 = r1
   22: r1 = 0x11
   23: call TunnelKeys.Store
   24: *(u32 *)(r10 - 0x30) = 0xffff
   25: r1 = 0x1
   26: r4 = r1
   27: r1 = r6
   28: r2 = r10
   29: r2 += -0x30
   30: r3 = 0x1c
   31: call 0x14
   32: r1 = r0
   33: r2 = r1
   34: r1 = 0x12
   35: call TunnelKeys.Store
   36: w1 = *(u32 *)(r10 - 0x30)
   37: w1 = w1
   38: r2 = r1
   39: r1 = 0x13
   40: call TunnelKeys.Store
   41: r1 = 0x0
   42: r4 = r1
   43: r1 = r6
   44: r2 = r10
   45: r2 += -0x30
   46: r3 = 0x2c
   47: call 0x14
   48: r1 = r0
   49: r2 = r1
   50: r1 = 0x14
   51: call TunnelKeys.Store
   52: r1 = 0x0
   53: r4 = r1
   54: r1 = r6
   55: r2 = r10
   56: r2 += -0x30
   57: r3 = 0x18
   58: call 0x14
   59: r1 = r0
   60: r2 = r1
   61: r1 = 0x15
   62: call TunnelKeys.Store
   63: *(u64 *)(r10 - 0x30) = 0x0
   64: *(u64 *)(r10 - 0x28) = 0x0
   65: *(u64 *)(r10 - 0x20) = 0x0
   66: *(u64 *)(r10 - 0x18) = 0x0
   67: *(u64 *)(r10 - 0x10) = 0x0
   68: *(u32 *)(r10 - 0x8) = 0x0
   69: r1 = 0x0
   70: r4 = r1
   71: r1 = r6
   72: r2 = r10
   73: r2 += -0x30
   74: r3 = 0x8
   75: call 0x14
   76: r1 = r0
   77: r2 = r1
   78: r1 = 0x16
   79: call TunnelKeys.Store
   80: w1 = *(u32 *)(r10 - 0x30)
   81: w1 = w1
   82: r2 = r1
   83: r1 = 0x17
   84: call TunnelKeys.Store
   85: w1 = *(u32 *)(r10 - 0x2c)
   86: w1 = w1
   87: r2 = r1
   88: r1 = 0x18
   89: call TunnelKeys.Store
   90: r1 = 0x0
   91: r4 = r1
   92: r1 = r6
   93: r2 = r10
   94: r2 += -0x30
   95: r3 = 0xc
   96: call 0x14
   97: r1 = r0
   98: r2 = r1
   99: r1 = 0x19
  100: call TunnelKeys.Store
  101: r1 = 0x8000
  102: r4 = r1
  103: r1 = r6
  104: r2 = r10
  105: r2 += -0x30
  106: r3 = 0x1c
  107: call 0x14
  108: r1 = r0
  109: r2 = r1
  110: r1 = 0x1a
  111: call TunnelKeys.Store
  112: r1 = 0x10
  113: r4 = r1
  114: r1 = r6
  115: r2 = r10
  116: r2 += -0x30
  117: r3 = 0x1c
  118: call 0x14
  119: r1 = r0
  120: r2 = r1
  121: r1 = 0x1b
  122: call TunnelKeys.Store
  123: r1 = 0x1
  124: r4 = r1
  125: r1 = r6
  126: r2 = r10
  127: r2 += -0x30
  128: r3 = 0x8
  129: call 0x14
  130: r1 = r0
  131: r2 = r1
  132: r1 = 0x1c
  133: call TunnelKeys.Store
  134: r1 = 0x1
  135: r4 = r1
  136: r1 = r6
  137: r2 = r10
  138: r2 += -0x30
  139: r3 = 0x18
  140: call 0x14
  141: r1 = r0
  142: r2 = r1
  143: r1 = 0x1d
  144: call TunnelKeys.Store
  145: r1 = 0x1
  146: r4 = r1
  147: r1 = r6
  148: r2 = r10
  149: r2 += -0x30
  150: r3 = 0x2c
  151: call 0x14
  152: r1 = r0
  153: r2 = r1
  154: r1 = 0x1e
  155: call TunnelKeys.Store
  156: r1 = 0x1
  157: r2 = r1
  158: r1 = 0x1f
  159: call TunnelKeys.Store
  160: w0 = 0x0
  161: exit
        ; insn 18: Call TunnelKeys.Store
        ; insn 23: Call TunnelKeys.Store
        ; insn 35: Call TunnelKeys.Store
        ; insn 40: Call TunnelKeys.Store
        ; insn 51: Call TunnelKeys.Store
        ; insn 62: Call TunnelKeys.Store
        ; insn 79: Call TunnelKeys.Store
        ; insn 84: Call TunnelKeys.Store
        ; insn 89: Call TunnelKeys.Store
        ; insn 100: Call TunnelKeys.Store
        ; insn 111: Call TunnelKeys.Store
        ; insn 122: Call TunnelKeys.Store
        ; insn 133: Call TunnelKeys.Store
        ; insn 144: Call TunnelKeys.Store
        ; insn 155: Call TunnelKeys.Store
        ; insn 159: Call TunnelKeys.Store

TunnelKeys.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[results] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd results
