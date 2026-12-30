object Nbpf.Compiler.Fixtures.RouteAndRedirect

RouteAndRedirect.Lookup:  ; 75 slots, stack 72 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x4c)
   10: w2 = *(u32 *)(r6 + 0x50)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: r1 = r0
   15: if w1 != 0x0 goto +0x2
   16: w0 = 0x0
   17: exit
   18: *(u32 *)(r10 - 0x48) = 0x0
   19: r1 = map[request] ll
   21: r2 = r10
   22: r2 += -0x48
   23: call 0x1
   24: r7 = r0
   25: *(u32 *)(r10 - 0x48) = 0x0
   26: r1 = map[report] ll
   28: r2 = r10
   29: r2 += -0x48
   30: call 0x1
   31: r8 = r0
   32: if r7 == 0x0 goto +0x28
   33: if r8 == 0x0 goto +0x27
   34: w1 = *(u32 *)(r7 + 0x0)
   35: if w1 != 0x0 goto +0x2
   36: w1 = *(u32 *)(r6 + 0x24)
   37: goto +0x2
   38: w2 = *(u32 *)(r7 + 0x0)
   39: r1 = r2
   40: *(u32 *)(r10 - 0x38) = w1
   41: w1 = *(u32 *)(r7 + 0x4)
   42: w1 &= 0x8
   43: if w1 == 0x0 goto +0x2
   44: w1 = *(u32 *)(r7 + 0x8)
   45: *(u32 *)(r10 - 0x10) = w1
   46: w1 = *(u32 *)(r7 + 0x4)
   47: w1 &= 0x20
   48: if w1 == 0x0 goto +0x2
   49: w1 = *(u32 *)(r7 + 0xc)
   50: *(u32 *)(r10 - 0xc) = w1
   51: w1 = *(u32 *)(r7 + 0x10)
   52: if w1 == 0x0 goto +0x1
   53: *(u16 *)(r10 - 0x3a) = 0x0
   54: w1 = *(u32 *)(r7 + 0x4)
   55: r4 = r1
   56: r1 = r6
   57: r2 = r10
   58: r2 += -0x40
   59: r3 = 0x40
   60: call 0x45
   61: r1 = r0
   62: *(u64 *)(r8 + 0x0) = r1
   63: r2 = r8
   64: r1 = r10
   65: r1 += -0x40
   66: call RouteAndRedirect.Record
   67: r1 = *(u64 *)(r8 + 0x10)
   68: r2 = 0x1
   69: r1 += r2
   70: *(u64 *)(r8 + 0x10) = r1
   71: w0 = 0x2
   72: exit
   73: w0 = 0x2
   74: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 19: MapFd request
        ; insn 26: MapFd report
        ; insn 66: Call RouteAndRedirect.Record

RouteAndRedirect.LookupXdp:  ; 75 slots, stack 72 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x0)
   10: w2 = *(u32 *)(r6 + 0x4)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: r1 = r0
   15: if w1 != 0x0 goto +0x2
   16: w0 = 0x2
   17: exit
   18: *(u32 *)(r10 - 0x48) = 0x0
   19: r1 = map[request] ll
   21: r2 = r10
   22: r2 += -0x48
   23: call 0x1
   24: r7 = r0
   25: *(u32 *)(r10 - 0x48) = 0x0
   26: r1 = map[report] ll
   28: r2 = r10
   29: r2 += -0x48
   30: call 0x1
   31: r8 = r0
   32: if r7 == 0x0 goto +0x28
   33: if r8 == 0x0 goto +0x27
   34: w1 = *(u32 *)(r7 + 0x0)
   35: if w1 != 0x0 goto +0x2
   36: w1 = *(u32 *)(r6 + 0xc)
   37: goto +0x2
   38: w2 = *(u32 *)(r7 + 0x0)
   39: r1 = r2
   40: *(u32 *)(r10 - 0x38) = w1
   41: w1 = *(u32 *)(r7 + 0x4)
   42: w1 &= 0x8
   43: if w1 == 0x0 goto +0x2
   44: w1 = *(u32 *)(r7 + 0x8)
   45: *(u32 *)(r10 - 0x10) = w1
   46: w1 = *(u32 *)(r7 + 0x4)
   47: w1 &= 0x20
   48: if w1 == 0x0 goto +0x2
   49: w1 = *(u32 *)(r7 + 0xc)
   50: *(u32 *)(r10 - 0xc) = w1
   51: w1 = *(u32 *)(r7 + 0x10)
   52: if w1 == 0x0 goto +0x1
   53: *(u16 *)(r10 - 0x3a) = 0x0
   54: w1 = *(u32 *)(r7 + 0x4)
   55: r4 = r1
   56: r1 = r6
   57: r2 = r10
   58: r2 += -0x40
   59: r3 = 0x40
   60: call 0x45
   61: r1 = r0
   62: *(u64 *)(r8 + 0x0) = r1
   63: r2 = r8
   64: r1 = r10
   65: r1 += -0x40
   66: call RouteAndRedirect.Record
   67: r1 = *(u64 *)(r8 + 0x10)
   68: r2 = 0x1
   69: r1 += r2
   70: *(u64 *)(r8 + 0x10) = r1
   71: w0 = 0x1
   72: exit
   73: w0 = 0x1
   74: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 19: MapFd request
        ; insn 26: MapFd report
        ; insn 66: Call RouteAndRedirect.Record

RouteAndRedirect.Neighbour:  ; 69 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r1 + 0x4c)
    9: w1 = *(u32 *)(r1 + 0x50)
   10: r0 = r1
   11: r1 = r2
   12: r2 = r0
   13: r3 = r10
   14: r3 += -0x40
   15: call RouteAndRedirect.Read
   16: r1 = r0
   17: if w1 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: *(u32 *)(r10 - 0x48) = 0x0
   21: r1 = map[request] ll
   23: r2 = r10
   24: r2 += -0x48
   25: call 0x1
   26: r6 = r0
   27: *(u32 *)(r10 - 0x48) = 0x0
   28: r1 = map[report] ll
   30: r2 = r10
   31: r2 += -0x48
   32: call 0x1
   33: r7 = r0
   34: if r6 == 0x0 goto +0x20
   35: if r7 == 0x0 goto +0x1f
   36: w1 = *(u32 *)(r6 + 0x18)
   37: if w1 != 0x0 goto +0xb
   38: w1 = *(u32 *)(r6 + 0x14)
   39: r2 = r6
   40: r2 += 0x1c
   41: w3 = *(u32 *)(r6 + 0x30)
   42: w3 = w3
   43: r4 = r3
   44: r3 = 0x0
   45: call 0x98
   46: r1 = r0
   47: r8 = r1
   48: goto +0xa
   49: w1 = *(u32 *)(r6 + 0x14)
   50: r2 = r6
   51: r2 += 0x1c
   52: w3 = *(u32 *)(r6 + 0x30)
   53: w3 = w3
   54: r4 = r3
   55: r3 = 0x14
   56: call 0x98
   57: r1 = r0
   58: r8 = r1
   59: *(u64 *)(r7 + 0x8) = r8
   60: r1 = *(u64 *)(r7 + 0x10)
   61: r2 = 0x1
   62: r1 += r2
   63: *(u64 *)(r7 + 0x10) = r1
   64: w1 = w8
   65: w0 = w1
   66: exit
   67: w0 = 0x2
   68: exit
        ; insn 15: Call RouteAndRedirect.Read
        ; insn 21: MapFd request
        ; insn 28: MapFd report

RouteAndRedirect.Forward:  ; 88 slots, stack 96 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x40) = 0x0
    2: *(u64 *)(r10 - 0x38) = 0x0
    3: *(u64 *)(r10 - 0x30) = 0x0
    4: *(u64 *)(r10 - 0x28) = 0x0
    5: *(u64 *)(r10 - 0x20) = 0x0
    6: *(u64 *)(r10 - 0x18) = 0x0
    7: *(u64 *)(r10 - 0x10) = 0x0
    8: *(u64 *)(r10 - 0x8) = 0x0
    9: w1 = *(u32 *)(r6 + 0x4c)
   10: w2 = *(u32 *)(r6 + 0x50)
   11: r3 = r10
   12: r3 += -0x40
   13: call RouteAndRedirect.Read
   14: r1 = r0
   15: if w1 != 0x0 goto +0x2
   16: w0 = 0x0
   17: exit
   18: *(u32 *)(r10 - 0x60) = 0x0
   19: r1 = map[report] ll
   21: r2 = r10
   22: r2 += -0x60
   23: call 0x1
   24: r7 = r0
   25: if r7 == 0x0 goto +0x3c
   26: w1 = *(u32 *)(r6 + 0x24)
   27: *(u32 *)(r10 - 0x38) = w1
   28: r1 = r6
   29: r2 = r10
   30: r2 += -0x40
   31: r3 = 0x40
   32: r4 = 0x0
   33: call 0x45
   34: r1 = r0
   35: w6 = w1
   36: w1 = w6
   37: r1 <<= 0x20
   38: r1 s>>= 0x20
   39: *(u64 *)(r7 + 0x0) = r1
   40: r2 = r7
   41: r1 = r10
   42: r1 += -0x40
   43: call RouteAndRedirect.Record
   44: r1 = *(u64 *)(r7 + 0x10)
   45: r2 = 0x1
   46: r1 += r2
   47: *(u64 *)(r7 + 0x10) = r1
   48: if w6 == 0x0 goto +0x3
   49: if w6 == 0x7 goto +0x2
   50: w0 = 0x2
   51: exit
   52: *(u64 *)(r10 - 0x58) = 0x0
   53: *(u64 *)(r10 - 0x50) = 0x0
   54: *(u32 *)(r10 - 0x48) = 0x0
   55: w1 = *(u8 *)(r10 - 0x40)
   56: *(u32 *)(r10 - 0x58) = w1
   57: w1 = *(u8 *)(r10 - 0x40)
   58: if w1 != 0x2 goto +0x7
   59: w1 = *(u32 *)(r10 - 0x20)
   60: w1 = w1
   61: r1 = be32 r1
   62: w1 = w1
   63: r1 = be32 r1
   64: *(u32 *)(r10 - 0x54) = w1
   65: goto +0x8
   66: w1 = *(u32 *)(r10 - 0x20)
   67: *(u32 *)(r10 - 0x54) = w1
   68: w1 = *(u32 *)(r10 - 0x1c)
   69: *(u32 *)(r10 - 0x50) = w1
   70: w1 = *(u32 *)(r10 - 0x18)
   71: *(u32 *)(r10 - 0x4c) = w1
   72: w1 = *(u32 *)(r10 - 0x14)
   73: *(u32 *)(r10 - 0x48) = w1
   74: w1 = *(u32 *)(r10 - 0x38)
   75: r2 = 0x0
   76: r4 = r2
   77: r2 = r10
   78: r2 += -0x58
   79: r3 = 0x14
   80: call 0x98
   81: r1 = r0
   82: *(u64 *)(r7 + 0x8) = r1
   83: w1 = w1
   84: w0 = w1
   85: exit
   86: w0 = 0x2
   87: exit
        ; insn 13: Call RouteAndRedirect.Read
        ; insn 19: MapFd report
        ; insn 43: Call RouteAndRedirect.Record

RouteAndRedirect.Peer:  ; 51 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r1 + 0x4c)
    9: w1 = *(u32 *)(r1 + 0x50)
   10: r0 = r1
   11: r1 = r2
   12: r2 = r0
   13: r3 = r10
   14: r3 += -0x40
   15: call RouteAndRedirect.Read
   16: r1 = r0
   17: if w1 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: *(u32 *)(r10 - 0x48) = 0x0
   21: r1 = map[request] ll
   23: r2 = r10
   24: r2 += -0x48
   25: call 0x1
   26: r6 = r0
   27: *(u32 *)(r10 - 0x48) = 0x0
   28: r1 = map[report] ll
   30: r2 = r10
   31: r2 += -0x48
   32: call 0x1
   33: r7 = r0
   34: if r6 == 0x0 goto +0xe
   35: if r7 == 0x0 goto +0xd
   36: w1 = *(u32 *)(r6 + 0x14)
   37: w2 = *(u32 *)(r6 + 0x30)
   38: w2 = w2
   39: call 0x9b
   40: r1 = r0
   41: *(u64 *)(r7 + 0x8) = r1
   42: r2 = *(u64 *)(r7 + 0x10)
   43: r3 = 0x1
   44: r2 += r3
   45: *(u64 *)(r7 + 0x10) = r2
   46: w1 = w1
   47: w0 = w1
   48: exit
   49: w0 = 0x2
   50: exit
        ; insn 15: Call RouteAndRedirect.Read
        ; insn 21: MapFd request
        ; insn 28: MapFd report

RouteAndRedirect.Out:  ; 37 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r1 + 0x4c)
    9: w1 = *(u32 *)(r1 + 0x50)
   10: r0 = r1
   11: r1 = r2
   12: r2 = r0
   13: r3 = r10
   14: r3 += -0x40
   15: call RouteAndRedirect.Read
   16: r1 = r0
   17: if w1 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: *(u32 *)(r10 - 0x48) = 0x0
   21: r1 = map[request] ll
   23: r2 = r10
   24: r2 += -0x48
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0x7
   28: w1 = *(u32 *)(r1 + 0x14)
   29: r2 = 0x0
   30: call 0x17
   31: r1 = r0
   32: w1 = w1
   33: w0 = w1
   34: exit
   35: w0 = 0x2
   36: exit
        ; insn 15: Call RouteAndRedirect.Read
        ; insn 21: MapFd request

RouteAndRedirect.Leaving:  ; 34 slots, stack 72 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x40) = 0x0
    1: *(u64 *)(r10 - 0x38) = 0x0
    2: *(u64 *)(r10 - 0x30) = 0x0
    3: *(u64 *)(r10 - 0x28) = 0x0
    4: *(u64 *)(r10 - 0x20) = 0x0
    5: *(u64 *)(r10 - 0x18) = 0x0
    6: *(u64 *)(r10 - 0x10) = 0x0
    7: *(u64 *)(r10 - 0x8) = 0x0
    8: w2 = *(u32 *)(r1 + 0x4c)
    9: w1 = *(u32 *)(r1 + 0x50)
   10: r0 = r1
   11: r1 = r2
   12: r2 = r0
   13: r3 = r10
   14: r3 += -0x40
   15: call RouteAndRedirect.Read
   16: r1 = r0
   17: if w1 != 0x0 goto +0x2
   18: w0 = 0x0
   19: exit
   20: *(u32 *)(r10 - 0x48) = 0x0
   21: r1 = map[left] ll
   23: r2 = r10
   24: r2 += -0x48
   25: call 0x1
   26: r1 = r0
   27: if r1 == 0x0 goto +0x4
   28: r2 = *(u64 *)(r1 + 0x0)
   29: r3 = 0x1
   30: r2 += r3
   31: *(u64 *)(r1 + 0x0) = r2
   32: w0 = 0x0
   33: exit
        ; insn 15: Call RouteAndRedirect.Read
        ; insn 21: MapFd left

RouteAndRedirect.Read:  ; 251 slots, stack 160 bytes (0 spilled)
    0: r4 = r1
    1: r6 = r4
    2: r6 += 0xe
    3: if r6 > r2 goto +0xd5
    4: r6 = *(u64 *)(r4 + 0x0)
    5: *(u64 *)(r10 - 0x10) = r6
    6: w6 = *(u32 *)(r4 + 0x8)
    7: *(u32 *)(r10 - 0x8) = w6
    8: w4 = *(u16 *)(r4 + 0xc)
    9: *(u16 *)(r10 - 0x4) = w4
   10: goto +0x2
   11: w0 = 0x0
   12: exit
   13: w4 = *(u16 *)(r10 - 0x4)
   14: w4 = w4
   15: r4 = be16 r4
   16: if w4 != 0x800 goto +0x42
   17: r4 = r1
   18: r4 += 0xe
   19: r6 = r4
   20: r6 += 0x14
   21: if r6 > r2 goto +0xc7
   22: r6 = *(u64 *)(r4 + 0x0)
   23: *(u64 *)(r10 - 0x28) = r6
   24: r6 = *(u64 *)(r4 + 0x8)
   25: *(u64 *)(r10 - 0x20) = r6
   26: w4 = *(u32 *)(r4 + 0x10)
   27: *(u32 *)(r10 - 0x18) = w4
   28: w4 = *(u8 *)(r10 - 0x28)
   29: w4 &= 0xf
   30: w4 = w4
   31: w4 &= 0xff
   32: if w4 != 0x5 goto +0x30
   33: w4 = *(u8 *)(r10 - 0x1f)
   34: if w4 != 0x11 goto +0x2e
   35: r4 = r1
   36: r4 += 0x22
   37: r6 = r4
   38: r6 += 0x8
   39: if r6 > r2 goto +0xb9
   40: r4 = *(u64 *)(r4 + 0x0)
   41: *(u64 *)(r10 - 0x30) = r4
   42: w4 = *(u16 *)(r10 - 0x2e)
   43: w4 = w4
   44: r4 = be16 r4
   45: if w4 != 0x138d goto +0x23
   46: *(u8 *)(r3 + 0x0) = 0x2
   47: w4 = *(u8 *)(r10 - 0x27)
   48: *(u8 *)(r3 + 0xc) = w4
   49: w4 = *(u8 *)(r10 - 0x1f)
   50: *(u8 *)(r3 + 0x1) = w4
   51: w4 = *(u16 *)(r10 - 0x30)
   52: w4 = w4
   53: r4 = be16 r4
   54: w4 = w4
   55: r4 = be16 r4
   56: *(u16 *)(r3 + 0x2) = w4
   57: w4 = *(u16 *)(r10 - 0x2e)
   58: w4 = w4
   59: r4 = be16 r4
   60: w4 = w4
   61: r4 = be16 r4
   62: *(u16 *)(r3 + 0x4) = w4
   63: w4 = *(u16 *)(r10 - 0x26)
   64: w4 = w4
   65: r4 = be16 r4
   66: *(u16 *)(r3 + 0x6) = w4
   67: w4 = *(u32 *)(r10 - 0x1c)
   68: w4 = w4
   69: r4 = be32 r4
   70: w4 = w4
   71: r4 = be32 r4
   72: *(u32 *)(r3 + 0x10) = w4
   73: w4 = *(u32 *)(r10 - 0x18)
   74: w4 = w4
   75: r4 = be32 r4
   76: w4 = w4
   77: r4 = be32 r4
   78: *(u32 *)(r3 + 0x20) = w4
   79: w0 = 0x1
   80: exit
   81: w0 = 0x0
   82: exit
   83: w4 = *(u16 *)(r10 - 0x4)
   84: w4 = w4
   85: r4 = be16 r4
   86: if w4 != 0x86dd goto +0x80
   87: r4 = r1
   88: r4 += 0xe
   89: r6 = r4
   90: r6 += 0x28
   91: if r6 > r2 goto +0x87
   92: r6 = *(u64 *)(r4 + 0x0)
   93: *(u64 *)(r10 - 0x58) = r6
   94: r6 = *(u64 *)(r4 + 0x8)
   95: *(u64 *)(r10 - 0x50) = r6
   96: r6 = *(u64 *)(r4 + 0x10)
   97: *(u64 *)(r10 - 0x48) = r6
   98: r6 = *(u64 *)(r4 + 0x18)
   99: *(u64 *)(r10 - 0x40) = r6
  100: r4 = *(u64 *)(r4 + 0x20)
  101: *(u64 *)(r10 - 0x38) = r4
  102: w4 = *(u8 *)(r10 - 0x52)
  103: if w4 != 0x11 goto +0x6d
  104: r4 = r1
  105: r4 += 0x36
  106: r6 = r4
  107: r6 += 0x8
  108: if r6 > r2 goto +0x7c
  109: r4 = *(u64 *)(r4 + 0x0)
  110: *(u64 *)(r10 - 0x60) = r4
  111: w4 = *(u16 *)(r10 - 0x5e)
  112: w4 = w4
  113: r4 = be16 r4
  114: if w4 != 0x138d goto +0x62
  115: r4 = r1
  116: r4 += 0x16
  117: r6 = r4
  118: r6 += 0x4
  119: if r6 > r2 goto +0x73
  120: w4 = *(u32 *)(r4 + 0x0)
  121: *(u32 *)(r10 - 0x68) = w4
  122: r4 = r1
  123: r4 += 0x1a
  124: r6 = r4
  125: r6 += 0x4
  126: if r6 > r2 goto +0x6e
  127: w4 = *(u32 *)(r4 + 0x0)
  128: *(u32 *)(r10 - 0x70) = w4
  129: r4 = r1
  130: r4 += 0x1e
  131: r6 = r4
  132: r6 += 0x4
  133: if r6 > r2 goto +0x69
  134: w4 = *(u32 *)(r4 + 0x0)
  135: *(u32 *)(r10 - 0x78) = w4
  136: r4 = r1
  137: r4 += 0x22
  138: r6 = r4
  139: r6 += 0x4
  140: if r6 > r2 goto +0x64
  141: w4 = *(u32 *)(r4 + 0x0)
  142: *(u32 *)(r10 - 0x80) = w4
  143: r4 = r1
  144: r4 += 0x26
  145: r6 = r4
  146: r6 += 0x4
  147: if r6 > r2 goto +0x5f
  148: w4 = *(u32 *)(r4 + 0x0)
  149: *(u32 *)(r10 - 0x88) = w4
  150: r4 = r1
  151: r4 += 0x2a
  152: r6 = r4
  153: r6 += 0x4
  154: if r6 > r2 goto +0x5a
  155: w4 = *(u32 *)(r4 + 0x0)
  156: *(u32 *)(r10 - 0x90) = w4
  157: r4 = r1
  158: r4 += 0x2e
  159: r6 = r4
  160: r6 += 0x4
  161: if r6 > r2 goto +0x55
  162: w4 = *(u32 *)(r4 + 0x0)
  163: *(u32 *)(r10 - 0x98) = w4
  164: r1 += 0x32
  165: r4 = r1
  166: r4 += 0x4
  167: if r4 > r2 goto +0x51
  168: w1 = *(u32 *)(r1 + 0x0)
  169: *(u32 *)(r10 - 0xa0) = w1
  170: goto +0x2
  171: w0 = 0x0
  172: exit
  173: *(u8 *)(r3 + 0x0) = 0xa
  174: w1 = *(u8 *)(r10 - 0x52)
  175: *(u8 *)(r3 + 0x1) = w1
  176: w1 = *(u16 *)(r10 - 0x60)
  177: w1 = w1
  178: r1 = be16 r1
  179: w1 = w1
  180: r1 = be16 r1
  181: *(u16 *)(r3 + 0x2) = w1
  182: w1 = *(u16 *)(r10 - 0x5e)
  183: w1 = w1
  184: r1 = be16 r1
  185: w1 = w1
  186: r1 = be16 r1
  187: *(u16 *)(r3 + 0x4) = w1
  188: w1 = *(u16 *)(r10 - 0x54)
  189: w1 = w1
  190: r1 = be16 r1
  191: w1 += 0x28
  192: w1 = w1
  193: w1 &= 0xffff
  194: *(u16 *)(r3 + 0x6) = w1
  195: w1 = *(u32 *)(r10 - 0x68)
  196: *(u32 *)(r3 + 0x10) = w1
  197: w1 = *(u32 *)(r10 - 0x70)
  198: *(u32 *)(r3 + 0x14) = w1
  199: w1 = *(u32 *)(r10 - 0x78)
  200: *(u32 *)(r3 + 0x18) = w1
  201: w1 = *(u32 *)(r10 - 0x80)
  202: *(u32 *)(r3 + 0x1c) = w1
  203: w1 = *(u32 *)(r10 - 0x88)
  204: *(u32 *)(r3 + 0x20) = w1
  205: w1 = *(u32 *)(r10 - 0x90)
  206: *(u32 *)(r3 + 0x24) = w1
  207: w1 = *(u32 *)(r10 - 0x98)
  208: *(u32 *)(r3 + 0x28) = w1
  209: w1 = *(u32 *)(r10 - 0xa0)
  210: *(u32 *)(r3 + 0x2c) = w1
  211: w0 = 0x1
  212: exit
  213: w0 = 0x0
  214: exit
  215: w0 = 0x0
  216: exit
  217: *(u64 *)(r10 - 0x10) = 0x0
  218: *(u32 *)(r10 - 0x8) = 0x0
  219: *(u16 *)(r10 - 0x4) = 0x0
  220: goto -0xd2
  221: *(u64 *)(r10 - 0x28) = 0x0
  222: *(u64 *)(r10 - 0x20) = 0x0
  223: *(u32 *)(r10 - 0x18) = 0x0
  224: goto -0x90
  225: *(u64 *)(r10 - 0x30) = 0x0
  226: goto -0x92
  227: *(u64 *)(r10 - 0x58) = 0x0
  228: *(u64 *)(r10 - 0x50) = 0x0
  229: *(u64 *)(r10 - 0x48) = 0x0
  230: *(u64 *)(r10 - 0x40) = 0x0
  231: *(u64 *)(r10 - 0x38) = 0x0
  232: goto -0x14
  233: *(u64 *)(r10 - 0x60) = 0x0
  234: goto -0x16
  235: *(u32 *)(r10 - 0x68) = 0x0
  236: goto -0x42
  237: *(u32 *)(r10 - 0x70) = 0x0
  238: goto -0x44
  239: *(u32 *)(r10 - 0x78) = 0x0
  240: goto -0x46
  241: *(u32 *)(r10 - 0x80) = 0x0
  242: goto -0x48
  243: *(u32 *)(r10 - 0x88) = 0x0
  244: goto -0x4a
  245: *(u32 *)(r10 - 0x90) = 0x0
  246: goto -0x4c
  247: *(u32 *)(r10 - 0x98) = 0x0
  248: goto -0x4e
  249: *(u32 *)(r10 - 0xa0) = 0x0
  250: goto -0x50

RouteAndRedirect.Record:  ; 58 slots, stack 0 bytes (0 spilled)
    0: w3 = *(u8 *)(r1 + 0x0)
    1: *(u32 *)(r2 + 0x18) = w3
    2: w3 = *(u32 *)(r1 + 0x8)
    3: *(u32 *)(r2 + 0x1c) = w3
    4: w3 = *(u16 *)(r1 + 0x6)
    5: *(u32 *)(r2 + 0x20) = w3
    6: w3 = *(u32 *)(r1 + 0xc)
    7: *(u32 *)(r2 + 0x24) = w3
    8: w3 = *(u32 *)(r1 + 0x10)
    9: *(u32 *)(r2 + 0x28) = w3
   10: w3 = *(u32 *)(r1 + 0x14)
   11: *(u32 *)(r2 + 0x2c) = w3
   12: w3 = *(u32 *)(r1 + 0x18)
   13: *(u32 *)(r2 + 0x30) = w3
   14: w3 = *(u32 *)(r1 + 0x1c)
   15: *(u32 *)(r2 + 0x34) = w3
   16: w3 = *(u32 *)(r1 + 0x20)
   17: *(u32 *)(r2 + 0x38) = w3
   18: w3 = *(u32 *)(r1 + 0x24)
   19: *(u32 *)(r2 + 0x3c) = w3
   20: w3 = *(u32 *)(r1 + 0x28)
   21: *(u32 *)(r2 + 0x40) = w3
   22: w3 = *(u32 *)(r1 + 0x2c)
   23: *(u32 *)(r2 + 0x44) = w3
   24: w3 = *(u8 *)(r1 + 0x34)
   25: *(u8 *)(r2 + 0x48) = w3
   26: w3 = *(u8 *)(r1 + 0x35)
   27: *(u8 *)(r2 + 0x49) = w3
   28: w3 = *(u8 *)(r1 + 0x36)
   29: *(u8 *)(r2 + 0x4a) = w3
   30: w3 = *(u8 *)(r1 + 0x37)
   31: *(u8 *)(r2 + 0x4b) = w3
   32: w3 = *(u8 *)(r1 + 0x38)
   33: *(u8 *)(r2 + 0x4c) = w3
   34: w3 = *(u8 *)(r1 + 0x39)
   35: *(u8 *)(r2 + 0x4d) = w3
   36: w3 = *(u8 *)(r1 + 0x3a)
   37: *(u8 *)(r2 + 0x4e) = w3
   38: w3 = *(u8 *)(r1 + 0x3b)
   39: *(u8 *)(r2 + 0x4f) = w3
   40: w3 = *(u8 *)(r1 + 0x3c)
   41: *(u8 *)(r2 + 0x50) = w3
   42: w3 = *(u8 *)(r1 + 0x3d)
   43: *(u8 *)(r2 + 0x51) = w3
   44: w3 = *(u8 *)(r1 + 0x3e)
   45: *(u8 *)(r2 + 0x52) = w3
   46: w3 = *(u8 *)(r1 + 0x3f)
   47: *(u8 *)(r2 + 0x53) = w3
   48: w3 = *(u16 *)(r1 + 0x30)
   49: w3 = w3
   50: r3 = be16 r3
   51: *(u16 *)(r2 + 0x54) = w3
   52: w1 = *(u16 *)(r1 + 0x32)
   53: w1 = w1
   54: r1 = be16 r1
   55: *(u16 *)(r2 + 0x56) = w1
   56: r0 = 0x0
   57: exit
