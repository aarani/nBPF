object Nbpf.Compiler.Fixtures.AckingCongestionControl

Acker.CongAvoid:  ; 50 slots, stack 8 bytes (0 spilled)
    0: r6 = *(u64 *)(r1 + 0x0)
    1: r1 = r6
    2: r1 += 0x640
    3: w7 = *(u32 *)(r1 + 0x0)
    4: r1 = r6
    5: r1 += 0x6c0
    6: w1 = *(u32 *)(r1 + 0x0)
    7: r2 = r1
    8: r1 = r6
    9: call 0x74
   10: r8 = r0
   11: r1 = r6
   12: r1 += 0x640
   13: w1 = *(u32 *)(r1 + 0x0)
   14: r6 = r1
   15: w6 -= w7
   16: *(u32 *)(r10 - 0x8) = 0x0
   17: r1 = map[seen] ll
   19: r2 = r10
   20: r2 += -0x8
   21: call 0x1
   22: r1 = r0
   23: if r1 == 0x0 goto +0x2
   24: r2 = 0x1
   25: lock *(u64 *)(r1 + 0x0) += r2
   26: *(u32 *)(r10 - 0x8) = 0x1
   27: r1 = map[seen] ll
   29: r2 = r10
   30: r2 += -0x8
   31: call 0x1
   32: r1 = r0
   33: if r1 == 0x0 goto +0x4
   34: r2 = 0x1
   35: r3 = r8
   36: r3 += r2
   37: *(u64 *)(r1 + 0x0) = r3
   38: *(u32 *)(r10 - 0x8) = 0x2
   39: r1 = map[seen] ll
   41: r2 = r10
   42: r2 += -0x8
   43: call 0x1
   44: r1 = r0
   45: if r1 == 0x0 goto +0x2
   46: w2 = w6
   47: lock *(u64 *)(r1 + 0x0) += r2
   48: r0 = 0x0
   49: exit
        ; insn 2: CoreFieldOffset tcp_sock.segs_out
        ; insn 5: CoreFieldOffset tcp_sock.rcv_nxt
        ; insn 12: CoreFieldOffset tcp_sock.segs_out
        ; insn 17: MapFd seen
        ; insn 27: MapFd seen
        ; insn 39: MapFd seen

Acker.Ssthresh:  ; 11 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r2 = r1
    2: r2 += 0x5d4
    3: w2 = *(u32 *)(r2 + 0x0)
    4: if w2 > 0x2 goto +0x2
    5: w0 = 0x2
    6: exit
    7: r1 += 0x5d4
    8: w1 = *(u32 *)(r1 + 0x0)
    9: w0 = w1
   10: exit
        ; insn 2: CoreFieldOffset tcp_sock.snd_cwnd
        ; insn 7: CoreFieldOffset tcp_sock.snd_cwnd

Acker.UndoCwnd:  ; 5 slots, stack 0 bytes (0 spilled)
    0: r1 = *(u64 *)(r1 + 0x0)
    1: r1 += 0x5d4
    2: w1 = *(u32 *)(r1 + 0x0)
    3: w0 = w1
    4: exit
        ; insn 1: CoreFieldOffset tcp_sock.snd_cwnd
