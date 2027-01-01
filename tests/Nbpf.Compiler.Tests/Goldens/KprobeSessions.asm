object Nbpf.Compiler.Fixtures.KprobeSessions

KprobeSessions.Kernel:  ; 37 slots, stack 16 bytes (0 spilled)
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
   11: if r1 != r2 goto +0x17
   12: r1 = *(u64 *)(r10 - 0x8)
   13: r2 = global[ExpectedHigh] ll
   15: r2 = *(u64 *)(r2 + 0x0)
   16: if r1 != r2 goto +0x12
   17: r1 = r6
   18: call kfunc bpf_session_cookie
   19: r7 = r0
   20: if r7 == 0x0 goto +0xe
   21: r1 = r6
   22: call kfunc bpf_session_is_return
   23: if w0 != 0x0 goto +0x5
   24: r1 = 0x0
   25: r2 = 0x1
   26: call KprobeSessions.Add
   27: *(u64 *)(r7 + 0x0) = 0x5
   28: goto +0x6
   29: r1 = 0x1
   30: r2 = 0x1
   31: call KprobeSessions.Add
   32: r2 = *(u64 *)(r7 + 0x0)
   33: r1 = 0x2
   34: call KprobeSessions.Add
   35: w0 = 0x0
   36: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: Kfunc bpf_session_cookie
        ; insn 22: Kfunc bpf_session_is_return
        ; insn 26: Call KprobeSessions.Add
        ; insn 31: Call KprobeSessions.Add
        ; insn 34: Call KprobeSessions.Add

KprobeSessions.Add:  ; 11 slots, stack 8 bytes (0 spilled)
    0: r6 = r2
    1: *(u32 *)(r10 - 0x8) = w1
    2: r1 = map[counts] ll
    4: r2 = r10
    5: r2 += -0x8
    6: call 0x1
    7: if r0 == 0x0 goto +0x1
    8: lock *(u64 *)(r0 + 0x0) += r6
    9: r0 = 0x0
   10: exit
        ; insn 2: MapFd counts
