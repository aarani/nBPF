namespace Nbpf.SourceGen;

/// <summary>The name of the class written for the object in the additional file <paramref name="Path"/>, and <paramref name="Hint"/>, the name of the source it is in.</summary>
internal sealed record SkeletonName(string Path, string Class, string Hint);

/// <summary>
/// What each object's class is called, which takes all of the objects: <c>XdpDrop</c> is <c>XdpDropSkeleton</c>, but when more than one object would be called that
/// (two referenced projects that each have a <c>Counter</c>), each of those gets its project's name first, <c>FirewallCounterSkeleton</c> and
/// <c>MonitorCounterSkeleton</c>, and a number when that is still taken. The names follow from which objects there are, whatever the order they are given in.
/// </summary>
internal static class SkeletonNames
{
    /// <summary>The names for these objects. An object of one project given from two files is one object, and has one name, on one of the paths.</summary>
    internal static EquatableArray<SkeletonName> For(IEnumerable<(string Path, string Assembly, string Object)> objects)
    {
        var distinct = objects.OrderBy(o => o.Assembly, StringComparer.Ordinal).ThenBy(o => o.Object, StringComparer.Ordinal).ThenBy(o => o.Path, StringComparer.Ordinal)
            .GroupBy(o => (o.Assembly, o.Object)).Select(same => same.First()).ToList();
        var byClass = distinct.GroupBy(o => Names.Pascal(o.Object) + "Skeleton", StringComparer.Ordinal).ToList();

        // A name only one object has is that object's; then the ones that are shared are told apart.
        var taken = new HashSet<string>(StringComparer.Ordinal);
        var hints = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // Roslyn compares the names of sources without case
        var names = new List<SkeletonName>();
        foreach (var group in byClass.Where(g => g.Count() == 1))
            Add(group.First(), group.Key);
        foreach (var group in byClass.Where(g => g.Count() > 1).OrderBy(g => g.Key, StringComparer.Ordinal))
            foreach (var o in group)
                Add(o, Names.Pascal(o.Assembly) + group.Key);

        return names.ToEquatableArray();

        void Add((string Path, string Assembly, string Object) o, string wanted) =>
            names.Add(new SkeletonName(o.Path, Names.Numbered(wanted, taken), Names.Numbered(Hint(o.Assembly + "." + o.Object), hints) + ".Skeleton.g.cs"));
    }

    // A project's name can have what Roslyn does not allow in the name of a source (an ampersand, a quote): letters, digits, dots, dashes and underscores it does.
    private static string Hint(string name) => new(name.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_').ToArray());
}
