#!/usr/bin/env bash
# Writes to stdout what tracefs says of every tracepoint of the kernel this runs on: one "### group/event" section each, with the fields of the event's record
# (events/<group>/<event>/format without the print format). eng/gen-tracepoints.cs reads it, gzipped, from eng/tracefs/. Run it as root on the kernel to describe:
#
#   sudo eng/dump-tracefs.sh | gzip -9n > eng/tracefs/<release>.formats.gz
#
# Events of modules that are not loaded are not there.
set -euo pipefail

events=/sys/kernel/tracing/events
[ -d "$events" ] || events=/sys/kernel/debug/tracing/events
[ -d "$events" ] || { echo "error: tracefs is not mounted" >&2; exit 1; }

# The C locale, so that the order does not depend on whose machine wrote it.
export LC_ALL=C
for format in "$events"/*/*/format; do
    event=${format#"$events"/}
    echo "### ${event%/format}"
    sed -n '/^\tfield:/p' "$format"
done
