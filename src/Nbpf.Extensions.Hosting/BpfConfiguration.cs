using System.Globalization;
using Microsoft.Extensions.Configuration;
using Nbpf.Core;
using Nbpf.Core.ObjectFile;

namespace Nbpf.Extensions.Hosting;

/// <summary>
/// Binds a configuration section to <see cref="BpfOptions"/>, key by key: no reflection, so that it works trimmed and under NativeAOT. A key that means
/// nothing is refused rather than ignored: a misspelt one would otherwise leave a program unattached without a word.
/// </summary>
internal static class BpfConfiguration
{
    internal static void Bind(IConfiguration section, BpfOptions options)
    {
        foreach (var child in section.GetChildren())
        {
            switch (child.Key.ToUpperInvariant())
            {
                case "GLOBALS":
                    foreach (var global in Entries(child))
                        options.Globals[global.Key] = Text(global);
                    break;
                case "PROGRAMS":
                    foreach (var program in Entries(child))
                    {
                        if (!options.Programs.TryGetValue(program.Key, out var bound))
                            options.Programs[program.Key] = bound = new BpfProgramOptions();
                        Bind(program, bound);
                    }
                    break;
                case "MAPS":
                    foreach (var map in Entries(child))
                    {
                        if (!options.Maps.TryGetValue(map.Key, out var bound))
                            options.Maps[map.Key] = bound = new BpfMapOptions();
                        Bind(map, bound);
                    }
                    break;
                case "PINROOTPATH":
                    options.PinRootPath = Text(child);
                    break;
                case "KEEPPINS":
                    options.KeepPins = Boolean(child);
                    break;
                default:
                    throw Unknown(child, "Globals, Programs, Maps, PinRootPath, KeepPins");
            }
        }
    }

    private static void Bind(IConfigurationSection section, BpfProgramOptions options)
    {
        foreach (var child in Entries(section))
        {
            switch (child.Key.ToUpperInvariant())
            {
                case "ATTACH": options.Attach = Boolean(child); break;
                case "INTERFACE": options.Interface = Text(child); break;
                case "CGROUP": options.Cgroup = Text(child); break;
                case "NETWORKNAMESPACE": options.NetworkNamespace = Text(child); break;
                case "MODE": options.Mode = Named<XdpAttachMode>(child.Path, Text(child)); break;
                case "MECHANISM": options.Mechanism = Text(child); break;
                case "DIRECTION": options.Direction = Text(child); break;
                case "ATTACHTYPE": options.AttachType = Named<CgroupAttachType>(child.Path, Text(child)); break;
                case "PINPATH": options.PinPath = Text(child); break;
                case "LINKPINPATH": options.LinkPinPath = Text(child); break;
                default:
                    throw Unknown(child, "Attach, Interface, Cgroup, NetworkNamespace, Mode, Mechanism, Direction, AttachType, PinPath, LinkPinPath");
            }
        }
    }

    private static void Bind(IConfigurationSection section, BpfMapOptions options)
    {
        foreach (var child in Entries(section))
        {
            if (!child.Key.Equals("PinPath", StringComparison.OrdinalIgnoreCase))
                throw Unknown(child, "PinPath");
            options.PinPath = Text(child);
        }
    }

    /// <summary>The keys of a section that holds keys, and not a value.</summary>
    private static IEnumerable<IConfigurationSection> Entries(IConfigurationSection section) =>
        section.Value is { Length: > 0 }
            ? throw new BpfStartException(section.Path, $"'{section.Value}' is a value where a section with keys of its own is expected.")
            : section.GetChildren();

    private static string Text(IConfigurationSection section) =>
        section.Value ?? throw new BpfStartException(section.Path, "a value is expected here, not a section.");

    private static bool Boolean(IConfigurationSection section) =>
        bool.TryParse(Text(section), out var value)
            ? value
            : throw new BpfStartException(section.Path, $"'{section.Value}' is not true or false.");

    /// <summary>A member of an enum by its name.</summary>
    internal static T Named<T>(string key, string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, CultureInfo.InvariantCulture, out _)
            ? parsed
            : throw new BpfStartException(key, $"'{value}' is not one of {string.Join(", ", Enum.GetNames<T>())}.");

    private static BpfStartException Unknown(IConfigurationSection section, string known) =>
        new(section.Path, $"there is no such option; the options here are {known}.");

    /// <summary>The value of a read-only global as the loader takes it, checked against its type.</summary>
    internal static long Constant(string key, string value, TypeCode type)
    {
        var text = value.Trim();
        if (type == TypeCode.Boolean)
        {
            return bool.TryParse(text, out var flag) ? (flag ? 1 : 0) : throw new BpfStartException(key, $"'{value}' is not true or false.");
        }

        var (minimum, maximum, name) = type switch
        {
            TypeCode.Byte => ((Int128)byte.MinValue, (Int128)byte.MaxValue, "byte"),
            TypeCode.SByte => (sbyte.MinValue, sbyte.MaxValue, "sbyte"),
            TypeCode.Int16 => (short.MinValue, short.MaxValue, "short"),
            TypeCode.UInt16 => (ushort.MinValue, ushort.MaxValue, "ushort"),
            TypeCode.Int32 => (int.MinValue, int.MaxValue, "int"),
            TypeCode.UInt32 => (uint.MinValue, uint.MaxValue, "uint"),
            TypeCode.Int64 => (long.MinValue, long.MaxValue, "long"),
            TypeCode.UInt64 => (ulong.MinValue, ulong.MaxValue, "ulong"),
            _ => throw new BpfStartException(key, $"a global of type {type} cannot be set."),
        };

        bool parsed;
        Int128 number;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            parsed = ulong.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex);
            number = hex;
        }
        else
        {
            parsed = Int128.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
        }

        if (!parsed || number < minimum || number > maximum)
            throw new BpfStartException(key, $"'{value}' is not a {name}, which is a whole number from {minimum} to {maximum}.");
        // A ulong above long.MaxValue goes to the loader as the long of the same bits.
        return number > long.MaxValue ? unchecked((long)(ulong)number) : (long)number;
    }

    /// <summary>
    /// The configuration key of the pin a load failed over, or null when no key asked for it: the key that names the map, else the one with that path,
    /// else the pin root's when the path is in it. By what the loader says the pin is, not by what its message says.
    /// </summary>
    public static string? PinKey(BpfPinFailure failed, IReadOnlyList<(string? Map, string Path, string Key)> pins, string? root, string rootKey) =>
        pins.FirstOrDefault(p => failed.Map is not null && p.Map == failed.Map).Key
        ?? pins.FirstOrDefault(p => p.Path == failed.Path).Key
        ?? (root is not null && failed.Path?.StartsWith(root.TrimEnd('/') + "/", StringComparison.Ordinal) == true ? rootKey : null);
}
