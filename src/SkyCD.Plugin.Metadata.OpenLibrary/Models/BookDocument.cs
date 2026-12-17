using System.Text.Json.Serialization;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Models;

internal sealed class BookDocument
{
    [JsonPropertyName("key")]
    public string? Key { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("author_name")]
    public string?[]? Authors { get; init; }

    [JsonPropertyName("isbn")]
    public string?[]? Isbns { get; init; }

    [JsonPropertyName("first_publish_year")]
    public int? FirstPublishYear { get; init; }

    [JsonPropertyName("subject")]
    public string?[]? Subjects { get; init; }

    [JsonPropertyName("publisher")]
    public string?[]? Publishers { get; init; }

    [JsonPropertyName("language")]
    public string?[]? Languages { get; init; }

    [JsonPropertyName("number_of_pages_median")]
    public int? PageCount { get; init; }

    [JsonPropertyName("cover_i")]
    public long? CoverId { get; init; }

    [JsonPropertyName("series")]
    public string?[]? Series { get; init; }
}
