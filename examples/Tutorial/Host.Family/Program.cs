using System.Text;
using Host;

using var family = FamilySkeleton.Load();
using var attachment = family.OnExec.Attach();

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Cancel(); };
Console.WriteLine("Watching new programs and who started them. Press Ctrl-C to stop.");

family.Execs.Consume(
    (scoped ref readonly FamilyEvent e) =>
        Console.WriteLine($"{Text(e.Command)} ({e.Pid}) <- {NameOf(e.Parent)} ({e.Parent}) <- {NameOf(e.Grandparent)} ({e.Grandparent})"),
    stop.Token);

static string Text(in Name16 name) => Encoding.UTF8.GetString(name).TrimEnd('\0');

// The name of a process that is still running, from /proc.
static string NameOf(uint pid)
{
    try { return File.ReadAllText($"/proc/{pid}/comm").Trim(); }
    catch (IOException) { return "?"; }
}
