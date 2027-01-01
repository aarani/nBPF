object Nbpf.Compiler.Fixtures.KfuncCountedLoop

KfuncCountedLoop.OnTest:  ; 22 slots, stack 8 bytes (0 spilled)
    0: w6 = 0x0
    1: w7 = 0x0
    2: if w7 s< 0x14 goto +0xa
    3: *(u32 *)(r10 - 0x8) = 0x0
    4: r1 = map[seen] ll
    6: r2 = r10
    7: r2 += -0x8
    8: call 0x1
    9: if r0 == 0x0 goto +0x1
   10: *(u32 *)(r0 + 0x0) = w6
   11: w0 = 0x0
   12: exit
   13: call kfunc bpf_rcu_read_lock
   14: r1 = r7
   15: w1 &= 0x1f
   16: w2 = 0x1
   17: w2 <<= w1
   18: w6 |= w2
   19: call kfunc bpf_rcu_read_unlock
   20: w7 += 0x1
   21: goto -0x14
        ; insn 4: MapFd seen
        ; insn 13: Kfunc bpf_rcu_read_lock
        ; insn 19: Kfunc bpf_rcu_read_unlock
