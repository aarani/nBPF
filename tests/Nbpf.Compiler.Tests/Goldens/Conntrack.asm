object Nbpf.Compiler.Fixtures.Conntrack

Conntrack.Tc:  ; 102 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: w1 = 0xa000001
    5: w1 = w1
    6: r1 = be32 r1
    7: *(u32 *)(r10 - 0x10) = w1
    8: w1 = 0xa000002
    9: w1 = w1
   10: r1 = be32 r1
   11: *(u32 *)(r10 - 0xc) = w1
   12: w1 = 0x3e8
   13: w1 = w1
   14: r1 = be16 r1
   15: *(u16 *)(r10 - 0x8) = w1
   16: w1 = 0x35
   17: w1 = w1
   18: r1 = be16 r1
   19: *(u16 *)(r10 - 0x6) = w1
   20: *(u64 *)(r10 - 0x20) = 0x0
   21: *(u64 *)(r10 - 0x18) = 0x0
   22: *(u32 *)(r10 - 0x20) = -0x1
   23: *(u8 *)(r10 - 0x18) = 0x11
   24: r1 = r6
   25: r2 = r10
   26: r2 += -0x10
   27: r3 = 0xc
   28: r4 = r10
   29: r4 += -0x20
   30: r5 = 0x10
   31: call kfunc bpf_skb_ct_lookup
   32: r1 = r0
   33: if r1 == 0x0 goto +0x2
   34: r7 = r1
   35: goto +0x1d
   36: r1 = r6
   37: r2 = r10
   38: r2 += -0x10
   39: r3 = 0xc
   40: r4 = r10
   41: r4 += -0x20
   42: r5 = 0x10
   43: call kfunc bpf_skb_ct_alloc
   44: r8 = r0
   45: if r8 == 0x0 goto +0x2f
   46: r1 = r8
   47: r2 = 0x7530
   48: call kfunc bpf_ct_set_timeout
   49: r1 = r8
   50: call kfunc bpf_ct_insert_entry
   51: r1 = r0
   52: if r1 == 0x0 goto +0x1
   53: call kfunc bpf_ct_release
   54: r1 = r6
   55: r2 = r10
   56: r2 += -0x10
   57: r3 = 0xc
   58: r4 = r10
   59: r4 += -0x20
   60: r5 = 0x10
   61: call kfunc bpf_skb_ct_lookup
   62: r1 = r0
   63: if r1 == 0x0 goto +0x14
   64: r7 = r1
   65: r1 = 0x1
   66: r2 = r1
   67: r1 = 0x0
   68: call Conntrack.Store
   69: r1 = r7
   70: r1 += 0x80
   71: r3 = r1
   72: r1 = r10
   73: r1 += -0x28
   74: r2 = 0x8
   75: call 0x71
   76: r1 = *(u64 *)(r10 - 0x28)
   77: r2 = r1
   78: r1 = 0x1
   79: call Conntrack.Store
   80: r1 = r7
   81: call kfunc bpf_ct_release
   82: w0 = 0x0
   83: exit
   84: w1 = *(u32 *)(r10 - 0x1c)
   85: w1 = w1
   86: r1 <<= 0x20
   87: r1 s>>= 0x20
   88: r2 = r1
   89: r1 = 0x2
   90: call Conntrack.Store
   91: w0 = 0x0
   92: exit
   93: w1 = *(u32 *)(r10 - 0x1c)
   94: w1 = w1
   95: r1 <<= 0x20
   96: r1 s>>= 0x20
   97: r2 = r1
   98: r1 = 0x2
   99: call Conntrack.Store
  100: w0 = 0x0
  101: exit
        ; insn 31: Kfunc bpf_skb_ct_lookup
        ; insn 43: Kfunc bpf_skb_ct_alloc
        ; insn 48: Kfunc bpf_ct_set_timeout
        ; insn 50: Kfunc bpf_ct_insert_entry
        ; insn 53: Kfunc bpf_ct_release
        ; insn 61: Kfunc bpf_skb_ct_lookup
        ; insn 68: Call Conntrack.Store
        ; insn 70: CoreFieldOffset nf_conn.status
        ; insn 79: Call Conntrack.Store
        ; insn 81: Kfunc bpf_ct_release
        ; insn 90: Call Conntrack.Store
        ; insn 99: Call Conntrack.Store

Conntrack.Xdp:  ; 102 slots, stack 40 bytes (0 spilled)
    0: r6 = r1
    1: *(u64 *)(r10 - 0x28) = 0x0
    2: *(u64 *)(r10 - 0x10) = 0x0
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: w1 = 0xa000001
    5: w1 = w1
    6: r1 = be32 r1
    7: *(u32 *)(r10 - 0x10) = w1
    8: w1 = 0xa000002
    9: w1 = w1
   10: r1 = be32 r1
   11: *(u32 *)(r10 - 0xc) = w1
   12: w1 = 0x7d0
   13: w1 = w1
   14: r1 = be16 r1
   15: *(u16 *)(r10 - 0x8) = w1
   16: w1 = 0x35
   17: w1 = w1
   18: r1 = be16 r1
   19: *(u16 *)(r10 - 0x6) = w1
   20: *(u64 *)(r10 - 0x20) = 0x0
   21: *(u64 *)(r10 - 0x18) = 0x0
   22: *(u32 *)(r10 - 0x20) = -0x1
   23: *(u8 *)(r10 - 0x18) = 0x11
   24: r1 = r6
   25: r2 = r10
   26: r2 += -0x10
   27: r3 = 0xc
   28: r4 = r10
   29: r4 += -0x20
   30: r5 = 0x10
   31: call kfunc bpf_xdp_ct_lookup
   32: r1 = r0
   33: if r1 == 0x0 goto +0x2
   34: r7 = r1
   35: goto +0x1d
   36: r1 = r6
   37: r2 = r10
   38: r2 += -0x10
   39: r3 = 0xc
   40: r4 = r10
   41: r4 += -0x20
   42: r5 = 0x10
   43: call kfunc bpf_xdp_ct_alloc
   44: r8 = r0
   45: if r8 == 0x0 goto +0x2f
   46: r1 = r8
   47: r2 = 0x7530
   48: call kfunc bpf_ct_set_timeout
   49: r1 = r8
   50: call kfunc bpf_ct_insert_entry
   51: r1 = r0
   52: if r1 == 0x0 goto +0x1
   53: call kfunc bpf_ct_release
   54: r1 = r6
   55: r2 = r10
   56: r2 += -0x10
   57: r3 = 0xc
   58: r4 = r10
   59: r4 += -0x20
   60: r5 = 0x10
   61: call kfunc bpf_xdp_ct_lookup
   62: r1 = r0
   63: if r1 == 0x0 goto +0x14
   64: r7 = r1
   65: r1 = 0x1
   66: r2 = r1
   67: r1 = 0x0
   68: call Conntrack.Store
   69: r1 = r7
   70: r1 += 0x80
   71: r3 = r1
   72: r1 = r10
   73: r1 += -0x28
   74: r2 = 0x8
   75: call 0x71
   76: r1 = *(u64 *)(r10 - 0x28)
   77: r2 = r1
   78: r1 = 0x1
   79: call Conntrack.Store
   80: r1 = r7
   81: call kfunc bpf_ct_release
   82: w0 = 0x2
   83: exit
   84: w1 = *(u32 *)(r10 - 0x1c)
   85: w1 = w1
   86: r1 <<= 0x20
   87: r1 s>>= 0x20
   88: r2 = r1
   89: r1 = 0x2
   90: call Conntrack.Store
   91: w0 = 0x2
   92: exit
   93: w1 = *(u32 *)(r10 - 0x1c)
   94: w1 = w1
   95: r1 <<= 0x20
   96: r1 s>>= 0x20
   97: r2 = r1
   98: r1 = 0x2
   99: call Conntrack.Store
  100: w0 = 0x2
  101: exit
        ; insn 31: Kfunc bpf_xdp_ct_lookup
        ; insn 43: Kfunc bpf_xdp_ct_alloc
        ; insn 48: Kfunc bpf_ct_set_timeout
        ; insn 50: Kfunc bpf_ct_insert_entry
        ; insn 53: Kfunc bpf_ct_release
        ; insn 61: Kfunc bpf_xdp_ct_lookup
        ; insn 68: Call Conntrack.Store
        ; insn 70: CoreFieldOffset nf_conn.status
        ; insn 79: Call Conntrack.Store
        ; insn 81: Kfunc bpf_ct_release
        ; insn 90: Call Conntrack.Store
        ; insn 99: Call Conntrack.Store

Conntrack.Store:  ; 12 slots, stack 8 bytes (0 spilled)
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
