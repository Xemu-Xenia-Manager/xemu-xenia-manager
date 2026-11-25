using System.Text.Json;
using System.Text.Json.Serialization;

namespace XeniaManager.Database.Models.Xbox;

public sealed class XboxDescription
{
    [JsonPropertyName("id")] public int Id { get; set; }

    [JsonPropertyName("name")] public string? Name { get; set; }

    [JsonPropertyName("titleId")] public string? TitleId { get; set; }

    [JsonPropertyName("summary")] public string? Summary { get; set; }

    [JsonPropertyName("game_modes")] public List<XboxDescriptionReference>? GameModes { get; set; }

    [JsonPropertyName("genres")] public List<XboxDescriptionReference>? Genres { get; set; }

    [JsonPropertyName("themes")] public List<XboxDescriptionReference>? Themes { get; set; }

    [JsonPropertyName("player_perspectives")]
    public List<XboxDescriptionReference>? PlayerPerspectives { get; set; }

    [JsonPropertyName("multiplayer_modes")]
    public List<JsonElement>? MultiplayerModes { get; set; }

    [JsonPropertyName("release_dates")] public List<XboxDescriptionReleaseDate>? ReleaseDates { get; set; }

    [JsonPropertyName("involved_companies")]
    public List<XboxDescriptionInvolvedCompany>? InvolvedCompanies { get; set; }

    [JsonPropertyName("franchises")] public List<XboxDescriptionReference>? Franchises { get; set; }

    [JsonPropertyName("slug")] public string? Slug { get; set; }

    [JsonPropertyName("url")] public string? Url { get; set; }

    [JsonPropertyName("videos")] public List<XboxDescriptionVideo>? Videos { get; set; }

    [JsonPropertyName("age_ratings")] public List<XboxDescriptionAgeRating>? AgeRatings { get; set; }

    [JsonPropertyName("aggregated_rating")]
    public double? AggregatedRating { get; set; }

    [JsonPropertyName("rating")] public double? Rating { get; set; }

    [JsonPropertyName("collections")] public List<XboxDescriptionReference>? Collections { get; set; }

    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalProperties { get; set; }
}

public sealed class XboxDescriptionReference
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("name")] public string? Name { get; set; }
}

public sealed class XboxDescriptionReleaseDate
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("date")] public long? Date { get; set; }

    [JsonPropertyName("platform")] public int? Platform { get; set; }

    [JsonPropertyName("y")] public int? Year { get; set; }

    [JsonPropertyName("release_region")] public XboxDescriptionReleaseRegion? ReleaseRegion { get; set; }
}

public sealed class XboxDescriptionReleaseRegion
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("region")] public string? Region { get; set; }
}

public sealed class XboxDescriptionInvolvedCompany
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("company")] public XboxDescriptionReference? Company { get; set; }

    [JsonPropertyName("developer")] public bool? Developer { get; set; }

    [JsonPropertyName("publisher")] public bool? Publisher { get; set; }
}

public sealed class XboxDescriptionVideo
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("name")] public string? Name { get; set; }

    [JsonPropertyName("video_id")] public string? VideoId { get; set; }

    [JsonPropertyName("url")] public string? Url { get; set; }

    [JsonPropertyName("title")] public string? Title { get; set; }

    [JsonPropertyName("thumb")] public string? Thumbnail { get; set; }
}

public sealed class XboxDescriptionAgeRating
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("organization")] public XboxDescriptionReference? Organization { get; set; }

    [JsonPropertyName("rating_category")] public XboxDescriptionRatingCategory? RatingCategory { get; set; }
}

public sealed class XboxDescriptionRatingCategory
{
    [JsonPropertyName("id")] public int? Id { get; set; }

    [JsonPropertyName("rating")] public string? Rating { get; set; }
}