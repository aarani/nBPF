object Nbpf.Compiler.Fixtures.DroppingQueue

Dropping.Enqueue:  ; 8 slots, stack 0 bytes (0 spilled)
    0: r2 = *(u64 *)(r1 + 0x0)
    1: r1 = *(u64 *)(r1 + 0x10)
    2: r0 = r1
    3: r1 = r2
    4: r2 = r0
    5: call kfunc bpf_qdisc_skb_drop
    6: w0 = 0x1
    7: exit
        ; insn 5: Kfunc bpf_qdisc_skb_drop

Dropping.Dequeue:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit

Dropping.Init:  ; 2 slots, stack 0 bytes (0 spilled)
    0: w0 = 0x0
    1: exit

Dropping.Reset:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit

Dropping.Destroy:  ; 2 slots, stack 0 bytes (0 spilled)
    0: r0 = 0x0
    1: exit
