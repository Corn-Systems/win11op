using System.Text.Json.Serialization;

namespace CornSystems.CornClean
{
    public sealed class heldFile
    {
        [JsonPropertyName("TargetId")] public string targetId { get; set; }
        [JsonPropertyName("Original")] public string original { get; set; }
        [JsonPropertyName("Held")]     public string held     { get; set; }   // relative to the run's files\ folder
        [JsonPropertyName("Size")]     public long   size     { get; set; }
    }
}
