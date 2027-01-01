# Replacing an attached program

Replacing an attached program:

- `attachment.Update(program)` puts another program where the attachment's is,
  and `BpfLink.Update(program, expected)` does it for a link opened from a pin
  (optionally only if it still runs `expected`).
- A bpf_link uses `BPF_LINK_UPDATE` (5.7): cgroup, XDP, TCX and netkit links take it.
  An attachment that is no link replaces in its own way: cgroup with
  `BPF_F_REPLACE` (5.6; before it the new program is attached before the old
  one is detached, so both run for a moment, and if the old one cannot be
  detached the new one is taken off again and the update fails), XDP over
  netlink with
  `XDP_FLAGS_REPLACE` naming the old program (5.7; before it a plain replace),
  and tc by replacing the `cls_bpf` filter.
- Perf-event, tracing and probe attachments keep their program, and say so:
  attach the new one, then dispose the old.

## How it works

- `BpfAttachment.Update` and `BpfLink.Update`. A link uses `BPF_LINK_UPDATE` (5.7);
  cgroup without a link `BPF_F_REPLACE` (5.6), XDP netlink `XDP_FLAGS_REPLACE` with the
  expected fd (5.7), tc netlink `NLM_F_REPLACE` on the filter's handle and priority.
  Where the older kernel has no atomic form, the new program is in before the old one
  is out. Perf-event, tracing and probe attachments refuse.
