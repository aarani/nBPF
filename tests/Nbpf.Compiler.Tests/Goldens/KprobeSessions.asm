object Nbpf.Compiler.Fixtures.KprobeSessions

KprobeSessions.Kernel:  ; 46 slots, stack 16 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x10) = 0x0
    2: *(u64 *)(r10 - 0x8) = 0x0
    3: r1 = r10
    4: r1 += -0x10
    5: r2 = 0x10
    6: call 0x10
    7: r1 = *(u64 *)(r10 - 0x10)
    8: r2 = global[ExpectedLow] ll
   10: r2 = *(u64 *)(r2 + 0x0)
   11: if r1 != r2 goto +0x20
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x1b
   17: r1 = r6
   18: call kfunc bpf_session_cookie
   19: r7 = r0
   20: if r7 == 0x0 goto +0x15
   21: r1 = r6
   22: call kfunc bpf_session_is_return
   23: r1 = r0
   24: if w1 != 0x0 goto +0x7
   25: r1 = 0x1
   26: r2 = r1
   27: r1 = 0x0
   28: call KprobeSessions.Add
   29: r1 = 0x5
   30: *(u64 *)(r7 + 0x0) = r1
   31: goto +0x8
   32: r1 = 0x1
   33: r2 = r1
   34: r1 = 0x1
   35: call KprobeSessions.Add
   36: r1 = *(u64 *)(r7 + 0x0)
   37: r2 = r1
   38: r1 = 0x2
   39: call KprobeSessions.Add
   40: w0 = 0x0
   41: exit
   42: w0 = 0x0
   43: exit
   44: w0 = 0x0
   45: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: Kfunc bpf_session_cookie
        ; insn 22: Kfunc bpf_session_is_return
        ; insn 28: Call KprobeSessions.Add
        ; insn 35: Call KprobeSessions.Add
        ; insn 39: Call KprobeSessions.Add

KprobeSessions.Add:  ; 13 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[counts] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: r1 = r0
    8: if r1 == 0x0 goto +0x2
    9: r2 = r6
   10: lock *(u64 *)(r1 + 0x0) += r2
   11: r0 = 0x0
   12: exit
        ; insn 2: MapFd counts
