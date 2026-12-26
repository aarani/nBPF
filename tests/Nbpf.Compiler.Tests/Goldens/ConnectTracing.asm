object Nbpf.Compiler.Fixtures.ConnectTracing

ConnectTracing.Enter:  ; 22 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r8 = *(u64 *)(r6 + 0x8)
    3: r1 = *(u64 *)(r6 + 0x10)
    4: w9 = w1
    5: call ConnectTracing.IsTheTest
    6: r1 = r0
    7: if w1 != 0x0 goto +0x2
    8: w0 = 0x0
    9: exit
   10: r1 = 0x0
   11: call ConnectTracing.Count
   12: if w9 != 0x10 goto +0x7
   13: r1 = *(u64 *)(r6 + 0x10)
   14: w1 = w1
   15: if w1 != 0x10 goto +0x4
   16: if r7 == 0x0 goto +0x3
   17: if r8 == 0x0 goto +0x2
   18: r1 = 0x1
   19: call ConnectTracing.Count
   20: w0 = 0x0
   21: exit
        ; insn 5: Call ConnectTracing.IsTheTest
        ; insn 11: Call ConnectTracing.Count
        ; insn 19: Call ConnectTracing.Count

ConnectTracing.Exit:  ; 52 slots, stack 0 bytes (0 spilled)
    0: r6 = r1
    1: r7 = *(u64 *)(r6 + 0x0)
    2: r1 = *(u64 *)(r6 + 0x10)
    3: w8 = w1
    4: r1 = *(u64 *)(r6 + 0x18)
    5: w9 = w1
    6: call ConnectTracing.IsTheTest
    7: r1 = r0
    8: if w1 != 0x0 goto +0x2
    9: w0 = 0x0
   10: exit
   11: r1 = 0x2
   12: call ConnectTracing.Count
   13: if w9 != 0x0 goto +0x5
   14: r1 = *(u64 *)(r6 + 0x18)
   15: w1 = w1
   16: if w1 != 0x0 goto +0x2
   17: r1 = 0x3
   18: call ConnectTracing.Count
   19: r1 = r7
   20: r1 += 0x0
   21: r1 += 0xc
   22: w1 = *(u16 *)(r1 + 0x0)
   23: w1 = w1
   24: r2 = r1
   25: r1 = 0x4
   26: call ConnectTracing.Store
   27: r1 = r7
   28: r1 += 0x120
   29: r1 = *(u64 *)(r1 + 0x0)
   30: r1 += 0x18
   31: r6 = *(u64 *)(r1 + 0x0)
   32: r1 = r6
   33: call ConnectTracing.Port
   34: r1 = r0
   35: w1 = w1
   36: r2 = r1
   37: r1 = 0x5
   38: call ConnectTracing.Store
   39: if w8 == 0x10 goto +0x2
   40: r1 = r7
   41: goto +0x1
   42: r1 = r6
   43: r1 += 0x0
   44: r1 += 0xc
   45: w1 = *(u16 *)(r1 + 0x0)
   46: w1 = w1
   47: r2 = r1
   48: r1 = 0x6
   49: call ConnectTracing.Store
   50: w0 = 0x0
   51: exit
        ; insn 6: Call ConnectTracing.IsTheTest
        ; insn 12: Call ConnectTracing.Count
        ; insn 18: Call ConnectTracing.Count
        ; insn 20: CoreFieldOffset sock.__sk_common
        ; insn 21: CoreFieldOffset sock_common.skc_dport
        ; insn 26: Call ConnectTracing.Store
        ; insn 28: CoreFieldOffset sock.sk_socket
        ; insn 30: CoreFieldOffset socket.sk
        ; insn 33: Call ConnectTracing.Port
        ; insn 38: Call ConnectTracing.Store
        ; insn 43: CoreFieldOffset sock.__sk_common
        ; insn 44: CoreFieldOffset sock_common.skc_dport
        ; insn 49: Call ConnectTracing.Store

ConnectTracing.IsTheTest:  ; 22 slots, stack 16 bytes (0 spilled)
    0: *(u64 *)(r10 - 0x10) = 0x0
    1: *(u64 *)(r10 - 0x8) = 0x0
    2: r1 = r10
    3: r1 += -0x10
    4: r2 = 0x10
    5: call 0x10
    6: r1 = *(u64 *)(r10 - 0x10)
    7: r2 = global[ExpectedLow] ll
    9: r2 = *(u64 *)(r2 + 0x0)
   10: if r1 != r2 goto +0x9
   11: r1 = *(u64 *)(r10 - 0x8)
   12: r2 = global[ExpectedHigh] ll
   14: r2 = *(u64 *)(r2 + 0x0)
   15: w3 = 0x1
   16: if r1 == r2 goto +0x1
   17: w3 = 0x0
   18: w0 = w3
   19: exit
   20: w0 = 0x0
   21: exit
        ; insn 7: GlobalData ExpectedLow
        ; insn 12: GlobalData ExpectedHigh

ConnectTracing.Count:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[seen] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd seen

ConnectTracing.Store:  ; 12 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[seen] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x1
    9: *(u64 *)(r1 + 0x0) = r6
   10: r0 = 0x0
   11: exit
        ; insn 2: MapFd seen

ConnectTracing.Port:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 += 0x0
    1: r1 += 0xc
    2: w1 = *(u16 *)(r1 + 0x0)
    3: w0 = w1
    4: exit
        ; insn 0: CoreFieldOffset sock.__sk_common
        ; insn 1: CoreFieldOffset sock_common.skc_dport
