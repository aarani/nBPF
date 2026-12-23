using System.Text;
using Host;

using var events = EventsSkeleton.Load();
using var attachment = events.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Watching new programs. Press Ctrl-C to stop.");

// Blocks, and calls the handler for every event, until Ctrl-C.
events.Execs.Consume(
    (scoped ref readonly ExecEvent e) => Console.WriteLine($"pid {e.Pid,-8} user {e.Uid,-6} {Text(e.Command)}"),
    stop.Token);

static string Text(in Name16 name) => Encoding.UTF8.GetString(name).TrimEnd('\0');
