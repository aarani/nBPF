object Nbpf.Compiler.Fixtures.SecureExec

SecureExec.Mark:  ; 37 slots, stack 24 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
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
   17: *(u32 *)(r10 - 0x18) = 0x0
   18: r1 = map[answers] ll
   20: r2 = r10
   21: r2 += -0x18
   22: call 0x1
   23: r7 = r0
   24: if r7 == 0x0 goto +0x8
   25: r1 = 0x1
   26: r2 = r1
   27: r1 = r6
   28: call 0x9f
   29: r1 = r0
   30: r2 = 0x1
   31: r1 += r2
   32: *(u64 *)(r7 + 0x0) = r1
   33: w0 = 0x0
   34: exit
   35: w0 = 0x0
   36: exit
        ; insn 8: GlobalData ExpectedLow
        ; insn 13: GlobalData ExpectedHigh
        ; insn 18: MapFd answers
