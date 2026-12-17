using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Models;

/// <summary>Optional work-level facts returned by the Open Library works endpoint.</summary>
internal sealed class BookWorkDocument
{
    public string? Description { get; init; }
    public string? FirstPublishDate { get; init; }
    public IReadOnlyList<string> Subjects { get; init; } = [];
    public IReadOnlyList<string> Publishers { get; init; } = [];
    public IReadOnlyList<string> Languages { get; init; } = [];
    public IReadOnlyList<string> Series { get; init; } = [];
    public IReadOnlyList<long> Covers { get; init; } = [];

    public static BookWorkDocument Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new BookWorkDocument();
        }

        return new BookWorkDocument
        {
            Description = ReadDescription(root),
            FirstPublishDate = ReadString(root, "first_publish_date"),
            Subjects = ReadStrings(root, "subjects"),
            Publishers = ReadStrings(root, "publishers"),
            Languages = ReadLanguages(root),
            Series = ReadStrings(root, "series"),
            Covers = ReadNumbers(root, "covers")
        };
    }

    private static string? ReadDescription(JsonElement root)
    {
        if (!root.TryGetProperty("description", out var description))
        {
            return null;
        }

        return description.ValueKind switch
        {
            JsonValueKind.String => description.GetString(),
            JsonValueKind.Object when description.TryGetProperty("value", out var value) &&
                value.ValueKind == JsonValueKind.String => value.GetString(),
            _ => null
        };
    }

    private static string? ReadString(JsonElement root, string property) =>
        root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> ReadStrings(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString())
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Select(text => text!.Trim())
            .ToArray();
    }

    private static IReadOnlyList<string> ReadLanguages(JsonElement root)
    {
        if (!root.TryGetProperty("languages", out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var languages = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            var language = item.ValueKind switch
            {
                JsonValueKind.String => item.GetString(),
                JsonValueKind.Object when item.TryGetProperty("key", out var key) &&
                    key.ValueKind == JsonValueKind.String => key.GetString()?.Split('/').LastOrDefault(),
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(language))
            {
                languages.Add(language.Trim());
            }
        }

        return languages;
    }

    private static IReadOnlyList<long> ReadNumbers(JsonElement root, string property)
    {
        if (!root.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return value.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.Number && item.TryGetInt64(out _))
            .Select(item => item.GetInt64())
            .Where(number => number > 0)
            .ToArray();
    }

    public static string? YearFrom(string? date)
    {
        if (string.IsNullOrWhiteSpace(date))
        {
            return null;
        }

        for (var index = 0; index <= date.Length - 4; index++)
        {
            if (!char.IsAsciiDigit(date[index]) || !char.IsAsciiDigit(date[index + 1]) ||
                !char.IsAsciiDigit(date[index + 2]) || !char.IsAsciiDigit(date[index + 3]))
            {
                continue;
            }

            var year = int.Parse(date.AsSpan(index, 4), NumberStyles.None, CultureInfo.InvariantCulture);
            if (year is >= 1000 and <= 2999)
            {
                return year.ToString(CultureInfo.InvariantCulture);
            }
        }

        return null;
    }
}
