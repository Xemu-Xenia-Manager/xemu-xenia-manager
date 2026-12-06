using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace XeniaManager.Xemu;

public sealed class XboxGameCatalogEntry
{
    [JsonPropertyName("titleid")] public string? TitleId { get; set; }

    [JsonPropertyName("tag")] public string? Tag { get; set; }

    [JsonPropertyName("name")] public string? Name { get; set; }

    [JsonPropertyName("summary")] public string? Summary { get; set; }

    [JsonPropertyName("game_modes")] public string? GameModes { get; set; }

    [JsonPropertyName("genres")] public string? Genres { get; set; }

    [JsonPropertyName("themes")] public string? Themes { get; set; }

    [JsonPropertyName("player_perspectives")]
    public string? PlayerPerspectives { get; set; }

    [JsonPropertyName("multiplayer_modes")]
    public string? MultiplayerModes { get; set; }

    [JsonPropertyName("involved_companies")]
    public string? InvolvedCompanies { get; set; }

    [JsonPropertyName("franchises")] public string? Franchises { get; set; }

    [JsonPropertyName("slug")] public string? Slug { get; set; }

    [JsonPropertyName("age_ratings")] public string? AgeRatings { get; set; }

    [JsonPropertyName("collections")] public string? Collections { get; set; }

    [JsonPropertyName("aliases")] public List<string>? Aliases { get; set; }
}