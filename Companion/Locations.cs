using Sc.Game.Telemetry.V1;
using System.Text.RegularExpressions;

namespace Cinematic;

internal enum Motion { Static, Eclipse, Fade, Glitch }

internal record Place(string Name, string Context, Motion Style)
{
    public static readonly Place Orbituary = new("Orbituary", "Bloom  ·  Pyro", Motion.Glitch);
    public static readonly Place Supervisor = new("SUPERVISOR STATION 3-4", "PYROTECHNIC AMALGAMATED · PYRO", Motion.Glitch);
    public static readonly Place[] Samples = [
        new("Levski", "Delamar  ·  Nyx", Motion.Eclipse),
        new("Orison", "Crusader  ·  Stanton", Motion.Fade),
        new("Ruin Station", "Terminus  ·  Pyro", Motion.Glitch),
        Orbituary, Supervisor
    ];

    public string Subtitle => Context.ToUpper(System.Globalization.CultureInfo.CurrentCulture);
}

internal static partial class PyroStations
{
    const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
    [GeneratedRegex(@"(?<![a-z0-9])orbitur?ary(?![a-z0-9])", Options)]
    private static partial Regex Orbit();

    // Bound the station number so 3-40, 3-41 and adjacent PYAM locations stay distinct.
    [GeneratedRegex(@"(?<![a-z0-9])(?:pyam[\W_]*sup(?:visr|ervisor)|supervisor[\W_]+station)[\W_]*0?3[\W_]*0?4(?![a-z0-9])", Options)]
    private static partial Regex Supervisor();

    internal static Place? Match(LocationName entry)
    {
        if (Supervisor().IsMatch(entry.DisplayName) || Supervisor().IsMatch(entry.Id) ||
            entry.Id.Equals("72c33c95-4420-4f8a-9811-f42c47f5b152",StringComparison.OrdinalIgnoreCase))
            return Place.Supervisor;
        if (Orbit().IsMatch(entry.DisplayName) || Orbit().IsMatch(entry.Id) ||
            entry.Id.Equals("28e220ba-ba74-42eb-bae5-382475eba65d",StringComparison.OrdinalIgnoreCase))
            return Place.Orbituary;
        return null;
    }
}

internal sealed class ArrivalTracker
{
    internal Target? LastArrival { get; private set; }
    ulong? sequence;
    string? last;
    readonly Dictionary<string,TimeSpan> recent = new(StringComparer.OrdinalIgnoreCase);

    internal Place? Read(TelemetryStreamResponse frame, TimeSpan now)
    {
        if (frame.Header is { } header)
        {
            if (sequence >= header.Sequence) return null;
            sequence = header.Sequence;
        }
        var path = frame.Actor?.State?.Location?.Hierarchy;
        // ActorLocation is outermost first. The system is context, never an
        // arrival. Leave the last arrival intact when only the root remains.
        if (path is not { Count: > 1 }) return null;
        var systemNode = path[0];
        int i = -1;
        Place? station = null;
        // A first frame inside a station may already include a clinic or a hangar.
        // Use the station's own record, never the display alias, for repeat filtering.
        for (int p=1; p<path.Count; p++)
        {
            if (RepeatsSystem(path[p],systemNode)) continue;
            station = PyroStations.Match(path[p]);
            if (station != null) { i=p; break; }
            if (!string.IsNullOrWhiteSpace(path[p].DisplayName)) i=p;
        }
        if (i < 0) return null;

        var leaf = path[i];
        string name = leaf.DisplayName.Trim(), id = leaf.Id.Trim();
        if (id.Length == 0) id = "name:" + (station?.Name ?? name);
        if (StringComparer.OrdinalIgnoreCase.Equals(last, id)) return null;

        // Reject a brief jump back to an already displayed ID at a boundary.
        // Keep last unchanged so a stable return can still be reported.
        if (recent.TryGetValue(id, out var shown) && now - shown < TimeSpan.FromSeconds(6))
            return null;
        if (recent.Count > 32) recent.Clear();
        recent[id] = now;
        last = id;
        Place Track(Place place)
        {
            LastArrival=Target.Live(place,systemNode,leaf);
            return place;
        }
        if (station != null) return Track(station);

        string system = systemNode.DisplayName.Trim();
        var context = new List<string>();
        for (int p = i-1; p > 0; p--)
        {
            var label = path[p].DisplayName.Trim();
            if (label.Length == 0 || Same(label,name) || RepeatsSystem(path[p],systemNode)) continue;
            context.Add(label);
            break;
        }
        if (system.Length > 0) context.Add(system);
        string root = systemNode.Id + " " + system;
        Motion motion = root.Contains("pyro", StringComparison.OrdinalIgnoreCase) ? Motion.Glitch :
            root.Contains("nyx", StringComparison.OrdinalIgnoreCase) ? Motion.Eclipse : Motion.Fade;
        return Track(new(name, string.Join("  ·  ",context), motion));
    }

    static bool RepeatsSystem(LocationName node, LocationName root)
    {
        // Some paths repeat the root as a child, with or without " System".
        // Match whole names or identical nonempty IDs, so "Pyro I" stays eligible.
        if (!string.IsNullOrWhiteSpace(root.Id) && Same(node.Id.Trim(),root.Id.Trim())) return true;
        string name=TitleKey.SystemName(node.DisplayName);
        return name.Length>0 && Same(name,TitleKey.SystemName(root.DisplayName));
    }

    static bool Same(string a,string b) => string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
}
