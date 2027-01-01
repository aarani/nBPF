object Nbpf.Compiler.Fixtures.RedirectMaps

RedirectMaps.ToPort:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r1 = map[ports] ll
    2: r2 = 0x1
    3: r3 = 0x2
    4: call 0x33
    5: w0 = w0
    6: exit
        ; insn 0: MapFd ports

RedirectMaps.ToRoute:  ; 19 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x3e8
    1: r1 = map[routes] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x5
    7: w2 = *(u32 *)(r0 + 0x4)
    8: r2 <<= 0x20
    9: r2 s>>= 0x20
   10: r1 = 0x0
   11: call RedirectMaps.Store
   12: r1 = map[routes] ll
   14: r2 = 0x3e8
   15: r3 = 0x0
   16: call 0x33
   17: w0 = w0
   18: exit
        ; insn 1: MapFd routes
        ; insn 11: Call RedirectMaps.Store
        ; insn 12: MapFd routes

RedirectMaps.ToCpu:  ; 7 slots, stack 0 bytes (0 spilled)
    0: r1 = map[cpus] ll
    2: r2 = 0x0
    3: r3 = 0x0
    4: call 0x33
    5: w0 = w0
    6: exit
        ; insn 0: MapFd cpus

RedirectMaps.ToSocket:  ; 20 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x0
    1: r1 = map[sockets] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0xb
    7: w2 = *(u32 *)(r0 + 0x0)
    8: w2 += 0x1
    9: r1 = 0x1
   10: call RedirectMaps.Store
   11: r1 = map[sockets] ll
   13: r2 = 0x0
   14: r3 = 0x0
   15: call 0x33
   16: w0 = w0
   17: exit
   18: w0 = 0x2
   19: exit
        ; insn 1: MapFd sockets
        ; insn 10: Call RedirectMaps.Store
        ; insn 11: MapFd sockets

RedirectMaps.OnTheWayOut:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x2
    1: r1 = map[results] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: w0 = 0x2
   10: exit
        ; insn 1: MapFd results

RedirectMaps.OnTheCpu:  ; 11 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = 0x3
    1: r1 = map[results] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: if r0 == 0x0 goto +0x2
    7: r1 = 0x1
    8: lock *(u64 *)(r0 + 0x0) += r1
    9: w0 = 0x1
   10: exit
        ; insn 1: MapFd results

RedirectMaps.Emit:  ; 38 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x8) = 0x0
    1: *(u32 *)(r10 - 0x8) = 0x6e627066
    2: r2 = global[sequence] ll
    4: w2 = *(u32 *)(r2 + 0x0)
    5: r3 = r2
    6: w3 += 0x1
    7: r4 = global[sequence] ll
    9: *(u32 *)(r4 + 0x0) = w3
   10: *(u32 *)(r10 - 0x4) = w2
   11: r3 = 0xffffffff ll
   13: r2 = map[events] ll
   15: r4 = r10
   16: r4 += -0x8
   17: r5 = 0x8
   18: call 0x19
   19: r1 = map[ring] ll
   21: r2 = r10
   22: r2 += -0x8
   23: r3 = 0x8
   24: r4 = 0x0
   25: call 0x82
   26: if r0 == 0x0 goto +0x9
   27: *(u32 *)(r10 - 0x10) = 0x4
   28: r1 = map[results] ll
   30: r2 = r10
   31: r2 += -0x10
   32: call 0x1
   33: if r0 == 0x0 goto +0x2
   34: r1 = 0x1
   35: lock *(u64 *)(r0 + 0x0) += r1
   36: w0 = 0x2
   37: exit
        ; insn 2: GlobalData sequence
        ; insn 7: GlobalData sequence
        ; insn 13: MapFd events
        ; insn 19: MapFd ring
        ; insn 28: MapFd results

RedirectMaps.Inner:  ; 63 slots, stack 32 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x20) = 0x0
    1: r1 = map[arrays] ll
    3: r2 = r10
    4: r2 += -0x20
    5: call 0x1
    6: if r0 == 0x0 goto +0x36
    7: *(u32 *)(r10 - 0x20) = 0x1
    8: r1 = r0
    9: r2 = r10
   10: r2 += -0x20
   11: call 0x1
   12: if r0 == 0x0 goto +0x3
   13: r1 = *(u64 *)(r0 + 0x0)
   14: r1 += 0x1
   15: *(u64 *)(r0 + 0x0) = r1
   16: *(u32 *)(r10 - 0x8) = 0x7
   17: r1 = map[tenants] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x1
   22: r6 = r0
   23: if r6 == 0x0 goto +0x12
   24: *(u32 *)(r10 - 0x10) = 0x3
   25: *(u64 *)(r10 - 0x18) = 0x1
   26: r1 = r6
   27: r2 = r10
   28: r2 += -0x10
   29: call 0x1
   30: if r0 == 0x0 goto +0x4
   31: r1 = *(u64 *)(r0 + 0x0)
   32: r1 += 0x1
   33: *(u64 *)(r0 + 0x0) = r1
   34: goto +0x7
   35: r1 = r6
   36: r2 = r10
   37: r2 += -0x10
   38: r3 = r10
   39: r3 += -0x18
   40: r4 = 0x0
   41: call 0x2
   42: *(u32 *)(r10 - 0x20) = 0x1
   43: r1 = map[rings] ll
   45: r2 = r10
   46: r2 += -0x20
   47: call 0x1
   48: if r0 == 0x0 goto +0xa
   49: r1 = r0
   50: r2 = 0x8
   51: r3 = 0x0
   52: call 0x83
   53: if r0 == 0x0 goto +0x5
   54: *(u32 *)(r0 + 0x0) = 0x72696e67
   55: *(u32 *)(r0 + 0x4) = 0x1
   56: r1 = r0
   57: r2 = 0x0
   58: call 0x84
   59: w0 = 0x1
   60: exit
   61: w0 = 0x0
   62: exit
        ; insn 1: MapFd arrays
        ; insn 17: MapFd tenants
        ; insn 43: MapFd rings

RedirectMaps.Socket:  ; 76 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u32 *)(r10 - 0x10) = 0x0
    2: r1 = map[socks] ll
    4: r2 = r10
    5: r2 += -0x10
    6: call 0x1
    7: r7 = r0
    8: if r7 == 0x0 goto +0x20
    9: w2 = *(u32 *)(r7 + 0x2c)
   10: r1 = 0x5
   11: call RedirectMaps.Store
   12: r2 = r7
   13: r1 = map[seenSockets] ll
   15: r3 = 0x0
   16: r4 = 0x1
   17: call 0x6b
   18: if r0 == 0x0 goto +0x3
   19: r1 = *(u64 *)(r0 + 0x0)
   20: r1 += 0x1
   21: *(u64 *)(r0 + 0x0) = r1
   22: r2 = r7
   23: r1 = map[seenSockets] ll
   25: call 0x6c
   26: if r0 != 0x0 goto +0x9
   27: r2 = r7
   28: r1 = map[seenSockets] ll
   30: r3 = 0x0
   31: r4 = 0x0
   32: call 0x6b
   33: if r0 != 0x0 goto +0x2
   34: r2 = 0x1
   35: goto +0x1
   36: r2 = 0x0
   37: r1 = 0x7
   38: call RedirectMaps.Store
   39: r1 = r7
   40: call 0x56
   41: *(u64 *)(r10 - 0x8) = 0x2a
   42: r1 = map[namedSocks] ll
   44: r2 = r10
   45: r2 += -0x8
   46: call 0x1
   47: r7 = r0
   48: if r7 == 0x0 goto +0x14
   49: *(u32 *)(r10 - 0x10) = 0x6
   50: r1 = map[results] ll
   52: r2 = r10
   53: r2 += -0x10
   54: call 0x1
   55: if r0 == 0x0 goto +0x2
   56: r1 = 0x1
   57: lock *(u64 *)(r0 + 0x0) += r1
   58: r1 = r7
   59: call 0x56
   60: r1 = global[TakeFromSocketHash] ll
   62: r1 = *(u64 *)(r1 + 0x0)
   63: if r1 == 0x0 goto +0x5
   64: r1 = map[namedSocks] ll
   66: r2 = r10
   67: r2 += -0x8
   68: call 0x3
   69: r1 = r6
   70: r2 = map[cgroups] ll
   72: r3 = 0x0
   73: call 0x21
   74: w0 = w0
   75: exit
        ; insn 2: MapFd socks
        ; insn 11: Call RedirectMaps.Store
        ; insn 13: MapFd seenSockets
        ; insn 23: MapFd seenSockets
        ; insn 28: MapFd seenSockets
        ; insn 38: Call RedirectMaps.Store
        ; insn 42: MapFd namedSocks
        ; insn 50: MapFd results
        ; insn 60: GlobalData TakeFromSocketHash
        ; insn 64: MapFd namedSocks
        ; insn 70: MapFd cgroups

RedirectMaps.Store:  ; 11 slots, stack 8 bytes (0 spilled)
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
