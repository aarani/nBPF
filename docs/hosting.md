# Hosting: programs as services of a .NET host

`Nbpf.Extensions.Hosting` makes an object part of a `Microsoft.Extensions.Hosting` host. It is a package of its own, so
that `Nbpf.Core` goes on depending on nothing, and it is in neither meta package, as it brings `Microsoft.Extensions.*`
(MIT) with it. The name follows .NET's `<library>.Extensions.Hosting`.

`services.AddBpf<TSkeleton>(configuration, options)` takes a [generated class](compiler/skeleton-classes.md) and returns
a builder for events (`AddRingBuffer`, `AddPerfBuffer`), counters (`AddCounter`), a health check (`AddHealthCheck`) and
attachments made in code (`Attach`). A class is added to a host once.

The how-to page *Run it as a service* (`website/docs/learn/how-to/run-as-a-service.md`) is the tutorial's firewall hosted
this way (`examples/Tutorial/Host.Service`).

## Lifetime

One hosted service loads and attaches every added object in `StartingAsync`, in the order added, and detaches and unloads
them in `StoppedAsync`, in the reverse order: the application's hosted services all start with the programs in place, and
can read their maps until they have stopped. The skeleton is a singleton of the container, loaded on first request, as a
hosted service's constructor asks for it before anything has started.

A start that fails undoes what it did, for every object, pins included, and so does disposing a host that was never
stopped. Reads the host makes (metrics, health) and unloading exclude each other, since unloading unmaps the globals'
memory.

## Options

`BpfOptions` has `Globals` (parsed and range-checked against the types the generated class declares), `Programs`
(interface, cgroup or network namespace, mode, mechanism, direction, hook, program pin, link pin), `Maps` (pin path),
`PinRootPath` and `KeepPins`. The attachment is chosen by the program's type and section; a program not listed is not
attached.

Configuration is bound key by key, without reflection, and a key that means nothing is refused like a wrong value:
`BpfStartException`, whose `ConfigurationKey` begins its message. A pin the loader would not make or take names its key
too, from the path and map or program name the loader puts on the exception (`BpfPinFailure.Of`).

## Pins

What the host pins it removes when it stops, unless `KeepPins`: then a pinned map keeps its entries, and a pinned link
its program attached, which the next start takes over with `BPF_LINK_UPDATE` where the link is on the target the options
name. Otherwise the new attachment is made first and the old pin removed after. It refuses to take over a link that runs
a program of another name (where it may open programs by id).

A start that fails removes what it pinned and puts back what it had replaced: a taken-over link gets its earlier program,
and an earlier link on another target, or an earlier program pin, is held until every object has started and pinned again
if one does not. So the host pins programs itself, once they are attached, and does not hand `ProgramPinPaths` to the
loader, which would need the earlier pin gone before it knows that the load succeeds.

## Events

One `BackgroundService` per buffer, after the programs are attached. Events come to the handler one at a time; an event
is taken from the buffer only when it will be handled, so stopping takes no more and finishes the one in hand. A
handler's exception is logged (at most once a second) and counted, and by policy the next event is handled or the host
stopped.

Lost events: the kernel counts a perf buffer's dropped records; it counts nothing for a ring buffer, where the failed
reserve or output is seen by the program alone, so the program counts it and the application names that count (`lost:`).
Without one, no number is reported.

## Logging and metrics

`ILogger` in the category `Nbpf.Extensions.Hosting`, with fixed event ids (the how-to page lists them). A verifier
refusal is logged with the program's name and the exception's message whole. What the loader reports as a fallback is
logged ([fallbacks](loader/kernel-feature-probes.md#telling-the-application)).

The meter `Nbpf.Extensions.Hosting`, made by `IMeterFactory`, has `nbpf.events.read`, `nbpf.events.lost`,
`nbpf.events.handler.errors`, and an observable counter for each `AddCounter`, a per-CPU map's entry summed over the
CPUs.

## Health

The check asks [`QueryState`](attach/listing-and-querying.md#whether-an-attachment-is-still-there) of every attachment,
and one that is detached, or cannot be asked for an error, makes it unhealthy, with the program named.
