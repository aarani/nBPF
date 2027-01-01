# How the attach tests count exactly

What a test of attaching has to work around. Each of these was found the hard way.

## Containers and process ids

Tests cannot filter on the caller's thread id: `bpf_get_current_pid_tgid()` reports root-namespace ids, a test in a
container sees its own, and the namespace-aware helper is 5.7+. They filter on a syscall argument instead. Each test
class that counts system-wide calls uses its own magic value, because xunit runs the classes in parallel.

## fentry

The kernel's `bpf_fentry_test1` exists for exactly this: `BPF_PROG_TEST_RUN` of a tracing program calls it, so tests
trigger the traced function on demand and count exactly, and the name is the same on every architecture. It arrived with
fentry, so on 5.4 it is missing from BTF as well.

## tc

Grafting a `clsact` qdisc deactivates the device for an RCU grace period: `qdisc_graft()` swaps its transmit queue for
`noop_qdisc`, which drops everything. On `lo` that loses any datagram another test sends right then (CI caught it once,
as a cgroup sendmsg4 redirect that never arrived). So the tc attach tests run in their own xunit collection with
parallelization disabled.

## cgroup

A socket belongs to the cgroup of the process that created it, for life. So tests create a throwaway child cgroup, move
the test process in just long enough to create one socket, and move it back; sockets created elsewhere are the control.
Moving the process moves all its threads, so every test that does it runs in one xunit collection, one test at a time.
Programs attached in tests act only on things nothing else in the suite does (their own ports, `/dev/full`,
`kernel.domainname`), because tests in other collections can still create sockets while the process is inside a test
cgroup.
