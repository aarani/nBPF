using Nbpf.Core.Native;

namespace Playground.Host;

/// <summary>Loading a skeleton and saying why it could not be, instead of stopping the whole program.</summary>
static class Skeletons
{
    /// <summary>
    /// Loads one object (<c>LoopsSkeleton.Load</c> and so on), or says why it could not be and returns null. An object can fail to load
    /// on a kernel for reasons that have nothing to do with the program: tracing programs need a kernel built with tracing, for one.
    /// </summary>
    public static T? TryLoad<T>(string name, Func<T> load) where T : class, IDisposable
    {
        try
        {
            return load();
        }
        catch (BpfVerifierException e)
        {
            // The one failure that is the program's own. The loader names the program and keeps the kernel's log.
            Console.WriteLine($"  {name}: the verifier refused {e.ProgramName}:\n{e.VerifierLog}");
        }
        catch (Exception e) when (e is BpfException or IOException)
        {
            Console.WriteLine($"  {name}: not loaded ({e.Message.Split('\n')[0]})");
        }

        return null;
    }
}
