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
}
