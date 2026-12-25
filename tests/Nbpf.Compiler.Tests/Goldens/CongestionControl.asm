object Nbpf.Compiler.Fixtures.CongestionControl

Nbpf.Init:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x0
    1: call CongestionControl.Count
    2: r0 = 0x0
    3: exit
        ; insn 1: Call CongestionControl.Count

Nbpf.CongAvoid:  ; 4 slots, stack 0 bytes (0 spilled)
    0: r1 = 0x1
    1: call CongestionControl.Count
    2: r0 = 0x0
    3: exit
        ; insn 1: Call CongestionControl.Count

Nbpf.Ssthresh:  ; 12 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = 0x2
    2: call CongestionControl.Count
    3: r1 = r6
    4: r1 += 0x5d4
    5: w1 = *(u32 *)(r1 + 0x0)
    6: w1 >>= 0x1
    7: if w1 > 0x2 goto +0x2
    8: w0 = 0x2
    9: exit
   10: w0 = w1
   11: exit
        ; insn 2: Call CongestionControl.Count
        ; insn 4: CoreFieldOffset tcp_sock.snd_cwnd

Nbpf.Undo:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = 0x3
    2: call CongestionControl.Count
    3: r1 = r6
    4: r1 += 0x5d4
    5: w1 = *(u32 *)(r1 + 0x0)
    6: w0 = w1
    7: exit
        ; insn 2: Call CongestionControl.Count
        ; insn 4: CoreFieldOffset tcp_sock.snd_cwnd

CongestionControl.Count:  ; 12 slots, stack 8 bytes (0 spilled)
    0: *(u32 *)(r10 - 0x8) = w1
    1: r1 = map[calls] ll
    3: r2 = r10
    4: r2 += -0x8
    5: call 0x1
    6: r1 = r0
    7: if r1 == 0x0 goto +0x2
    8: r2 = 0x1
    9: lock *(u64 *)(r1 + 0x0) += r2
   10: r0 = 0x0
   11: exit
        ; insn 1: MapFd calls
