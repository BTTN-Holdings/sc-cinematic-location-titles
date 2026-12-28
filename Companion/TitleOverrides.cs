using System.IO;
using System.Text.Json;
using Sc.Game.Telemetry.V1;

namespace Cinematic;

internal record TitleKey(string System, bool ById, string Value)
{
    internal static string SystemName(string label)
    {
        label=label.Trim();
        const string suffix=" System";
        return label.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)
            ? label[..^suffix.Length].TrimEnd() : label;
    }

    internal static TitleKey Create(string system,bool byId,string value)
    {
        system=SystemName(system);
        value=value.Trim();
        if (!byId && system.Equals("Pyro",StringComparison.OrdinalIgnoreCase))
        {
            // Normalize exact user-facing station aliases without matching arbitrary substrings.
            if (value.Equals("Orbiturary",StringComparison.OrdinalIgnoreCase)) value="Orbituary";
            if (value.Equals(Place.Supervisor.Name,StringComparison.OrdinalIgnoreCase)) value=Target.Pyam;
        }
        return new(system.ToUpperInvariant(),byId,value.ToUpperInvariant());
    }
}

internal record Target(Place Default, string System, string Name, string Id="",string ObservedName="")
{
    internal const string Pyam="PYAM-SUPVISR-3-4";
    internal static readonly Target[] Samples=[
        new(Place.Samples[0],"Nyx","Levski"), new(Place.Samples[1],"Stanton","Orison"),
        new(Place.Samples[2],"Pyro","Ruin Station"), new(Place.Orbituary,"Pyro","Orbituary"),
        new(Place.Pyam,"Pyro",Pyam)
    ];
    internal TitleKey NameKey => TitleKey.Create(System,false,Name);
    internal TitleKey IdKey => TitleKey.Create(System,true,Id);
    internal TitleKey Preferred => Id.Length>0 && !Samples.Any(s=>s.NameKey==NameKey) ? IdKey : NameKey;

    internal static string Scope(LocationName root)
    {
        string system=TitleKey.SystemName(root.DisplayName);
        return system.Length==0 ? root.Id.Trim() : system;
    }

    internal static Target Live(Place place,LocationName root,LocationName leaf,Place? station)
    {
        return new(place,station!=null?"Pyro":Scope(root),station?.Name ?? place.Name,
            leaf.Id.Trim(),station!=null?leaf.DisplayName.Trim():"");
    }

    internal static Target FromKey(TitleKey key)
    {
        var known=Samples.FirstOrDefault(s=>s.NameKey==key);
        if (known!=null) return known;
        Motion style=key.System switch { "NYX"=>Motion.Eclipse,"PYRO"=>Motion.Glitch,_=>Motion.Fade };
        var station=key.System=="PYRO" && key.ById ? PyroStations.Match(new LocationName{Id=key.Value}) : null;
        return new(station ?? new Place(key.Value,key.System,style),key.System,
            key.ById?station?.Name ?? "":key.Value,key.ById?key.Value:"");
    }
}

internal record TitleRule(TitleKey Key,string Title,string Subtitle)
{
    internal static readonly TitleRule Supervisor=new(TitleKey.Create("Pyro",false,Target.Pyam),
        Place.Supervisor.Name,Place.Supervisor.Subtitle);
    [System.Text.Json.Serialization.JsonIgnore]
    public string Selector => $"{Key.System}   ·   {(Key.ById?"Record ID":"Name")}   ·   {Key.Value}";
}

internal sealed class TitleOverrides
{
    readonly string file;
    // The old array contained user edits only. The new document contains the
    // complete active set, so even an intentional empty list survives restart.
    record Document(TitleRule[] Overrides);
    Dictionary<TitleKey,TitleRule> rules=new() { [TitleRule.Supervisor.Key]=TitleRule.Supervisor };
    internal IEnumerable<TitleKey> Keys => rules.Keys;
    internal IEnumerable<TitleRule> Rules => rules.Values;
    internal TitleOverrides Reload() => new(file);
    internal bool Unreadable { get; }
    internal TitleOverrides(string path)
    {
        file=path;
        try
        {
            if (!File.Exists(file)) return;
            using var data=JsonDocument.Parse(File.ReadAllText(file));
            bool legacy=data.RootElement.ValueKind==JsonValueKind.Array;
            var entries=(legacy ? data.RootElement.Deserialize<TitleRule[]>() :
                data.RootElement.Deserialize<Document>()?.Overrides) ?? throw new JsonException();
            if (!legacy) rules.Clear();
            foreach (var item in entries)
            {
                if (item?.Key==null || string.IsNullOrWhiteSpace(item.Key.System) ||
                    string.IsNullOrWhiteSpace(item.Key.Value) || string.IsNullOrWhiteSpace(item.Title) ||
                    item.Subtitle==null) throw new JsonException();
                var key=TitleKey.Create(item.Key.System,item.Key.ById,item.Key.Value);
                rules[key]=item with {Key=key};
            }
        }
        catch(Exception e) when(e is JsonException or IOException or UnauthorizedAccessException)
        { rules.Clear(); rules[TitleRule.Supervisor.Key]=TitleRule.Supervisor; Unreadable=true; }
    }

    internal TitleRule? Find(Target target,TitleKey? exclude=null)
    {
        TitleRule? Lookup(TitleKey key) => key==exclude ? null : rules.GetValueOrDefault(key);
        return Lookup(target.IdKey) ?? Lookup(TitleKey.Create(target.System,false,target.ObservedName)) ??
            Lookup(target.NameKey);
    }
    internal Place Apply(Target target) => Find(target) is { } rule
        ? target.Default with {Name=rule.Title,Context=rule.Subtitle} : target.Default;

    internal void Save(TitleKey key,string title,string subtitle,bool reset=false)
    {
        if (Unreadable) throw new IOException();
        if (key.Value.Length==0 || key.System.Length==0 || (!reset && string.IsNullOrWhiteSpace(title)))
            throw new ArgumentException("Missing location or title.");
        // A previous build may still be open. Keep its other saved edits.
        var current=new TitleOverrides(file);
        if (current.Unreadable) throw new IOException();
        var next=current.rules;
        if (reset) next.Remove(key);
        else next[key]=new(key,title.Trim().ToUpperInvariant(),subtitle.Trim().ToUpperInvariant());
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllText(temp,JsonSerializer.Serialize(new Document(next.Values.ToArray()),
                new JsonSerializerOptions{WriteIndented=true}));
            File.Move(temp,file,true);
            rules=next;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
