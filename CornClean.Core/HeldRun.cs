using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace CornSystems.CornClean
{
    // Saved as manifest.json: the JSON names are fixed, so runs held by 1.6.1 can still be restored
    public sealed class heldRun
    {
        [JsonPropertyName("Id")]            public string   id            { get; set; }
        [JsonPropertyName("CreatedUtc")]    public DateTime createdUtc    { get; set; }
        [JsonPropertyName("PurgeAfterUtc")] public DateTime purgeAfterUtc { get; set; }
        [JsonPropertyName("Files")]         public List<heldFile> files   { get; set; } = new();

        [JsonIgnore] public long   bytes     => files.Sum(f => f.size);
        [JsonIgnore] public bool   orphan    { get; internal set; }
        [JsonIgnore] internal string directory { get; set; }
    }
}
