# Replacing an attached program

`attachment.Update(program)` (`BpfAttachment.Update`) puts another program where the attachment's is, and
`BpfLink.Update(program, expected)` does it for a link opened from a pin, optionally only if it still runs `expected`.

| Attachment | How it replaces | Since |
|---|---|---|
| A bpf_link (cgroup, XDP, TCX, netkit) | `BPF_LINK_UPDATE` | 5.7 |
| cgroup without a link | `BPF_F_REPLACE` | 5.6 |
| XDP over netlink | `XDP_FLAGS_REPLACE` with the old program's fd; before 5.7 a plain replace | 5.7 |
| tc over netlink | `NLM_F_REPLACE` on the `cls_bpf` filter's handle and priority | |

Where an older kernel has no atomic form, the new program is attached before the old one is detached, so both run for a
moment. For cgroup programs before 5.6, if the old one cannot be detached, the new one is taken off again and the update
fails.

Perf-event, tracing and probe attachments keep their program, and say so: attach the new one, then dispose the old.
