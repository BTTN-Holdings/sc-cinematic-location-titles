using Sc.Game.Telemetry.V1;

namespace Cinematic;

internal record Suggestion(string System, string Value, bool ById, string Source, string Related="")
{
    public string TypeLabel => ById ? "Record ID" : "Name";
    public string Description => Related.Length>0 ? $"{Value}  ·  {Related}" : Value;
    internal TitleKey Key => TitleKey.Create(System,ById,Value);
}

// Only a set of distinct, unmodified values from actor.location. No frames,
// timestamps, credentials or travel log. This object lives for one app session.
internal sealed class LocationSearch
{
    readonly Dictionary<TitleKey,Suggestion> observed=[];

    internal void Observe(string system, LocationName entry)
    {
        string name=entry.DisplayName.Trim(), id=entry.Id.Trim();
        if (system.Length==0 || (name.Length==0 && id.Length==0)) return;
        void Add(string value,bool byId,string related)
        {
            if (value.Length==0) return;
            var key=TitleKey.Create(system,byId,value);
            if (observed.TryGetValue(key,out var previous) && previous.Value==value &&
                (related.Length==0 || previous.Related==related)) return;
            observed[key]=new(system,value,byId,"Telemetry",related);
        }
        lock(observed)
        {
            Add(name,false,id);
            Add(id,true,name);
        }
    }

    internal Suggestion[] Find(string query,string system,bool byId,IEnumerable<TitleKey> saved)
    {
        query=query.Trim();
        system=TitleKey.SystemName(system);
        Suggestion[] live;
        lock(observed) live=observed.Values.ToArray();
        var previews=Target.Samples.Select(t=>new Suggestion(t.System,t.Name,false,"Preview"));
        var rules=saved.Select(k=>new Suggestion(k.System,k.Value,k.ById,"Saved"));
        return live.Concat(previews).Concat(rules).DistinctBy(s=>s.Key)
            .Where(s=>s.Value.Contains(query,StringComparison.OrdinalIgnoreCase) ||
                s.Related.Contains(query,StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(s=>s.Value.Equals(query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s=>s.Value.Contains(query,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s=>s.System.Equals(system,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(s=>s.ById==byId)
            .ThenByDescending(s=>s.Source=="Telemetry")
            .ThenBy(s=>s.Value,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
