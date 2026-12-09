using System.Text.Json.Serialization;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Models;

internal sealed class BookSearchResponse
{
    [JsonPropertyName("numFound")]
    public int? Total { get; init; }

    [JsonPropertyName("numFoundExact")]
    public bool? TotalIsExact { get; init; }

    [JsonPropertyName("docs")]
    public BookDocument?[]? Documents { get; init; }
}
