using SkyCD.SDK.Properties;
using SkyCD.SDK.Services;
using SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.OpenLibrary.Configuration;
using SkyCD.Plugin.Metadata.OpenLibrary.Models;
using SkyCD.Plugin.Metadata.OpenLibrary.Parsing;
using SkyCD.Plugin.Metadata.OpenLibrary.Views;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.Metadata.OpenLibrary;

public sealed class OpenLibraryMetadataPlugin : IMetadataGatherer, IPluginConfigurationCapability
{
    private const string Id = "openlibrary";
    private readonly IHttpClient http;

    public OpenLibraryMetadataPlugin(IHttpClient http, ITranslationService? registry = null)
    {
        this.http = http ?? throw new ArgumentNullException(nameof(http));
        registry?.RegisterCatalog(Catalogs);
    }

    public string SourceId => Id;
    public string DisplayName => "Open Library";
    public IReadOnlyList<string> KnownHosts => ["openlibrary.org"];
    public IReadOnlyList<PluginConfigurationDescriptor> Configurations => [new(Id, DisplayName)];

    private static readonly EmbeddedTranslationCatalog Catalogs =
        new(typeof(OpenLibraryMetadataPlugin).Assembly, "SkyCD.Plugin.Metadata.OpenLibrary.Translations.");

    public Task<PluginConfigurationPage> CreatePageAsync(PluginConfigurationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(request.ConfigurationId, Id, StringComparison.Ordinal))
        {
            throw new ArgumentException("Unknown Open Library configuration page.", nameof(request));
        }

        return Task.FromResult(new PluginConfigurationPage(
            () => new OpenLibrarySettingsView(),
            token =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(new PluginConfigurationResult
                {
                    Success = true,
                    Settings = request.CurrentSettings
                });
            }));
    }

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target, IDictionary<string, object> properties,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string? ReadProperty(string key) =>
            properties.TryGetValue(key, out var value) && value is string text && !string.IsNullOrWhiteSpace(text)
                ? text.Trim()
                : null;

        string? sourceUrl = null;
        try
        {
            var mimeType = ReadProperty(KnownPropertyKeys.MimeType)?.ToLowerInvariant();
            var isBook = mimeType is "application/epub+zip" or "application/x-mobipocket-ebook"
                or "application/vnd.amazon.ebook" or "application/x-fictionbook+xml";
            var isComic = mimeType is "application/vnd.comicbook+zip" or "application/vnd.comicbook-rar"
                or "application/vnd.comicbook" or "application/x-cbz" or "application/x-cbr" or "application/x-cb7";
            if (!isBook && !isComic) return MetadataGatheringResult.Skip(SourceId);
            var query = isBook
                ? new TaggedMediaQuery(TaggedMediaQuery.Isbn(ReadProperty("ISBN")) ?? ReadProperty("Identifier"),
                    ReadProperty(KnownPropertyKeys.Title), ReadProperty("Authors"))
                : new TaggedMediaQuery(null, ReadProperty(KnownPropertyKeys.Title) ?? ReadProperty("Series"),
                    ReadComicWriters(ReadProperty("Writer")));
            var isbn = TaggedMediaQuery.Isbn(query.Identifier);
            var authorsToMatch = query.Creator?.Split(';', StringSplitOptions.TrimEntries |
                StringSplitOptions.RemoveEmptyEntries) ?? [];
            if (isbn is null && (query.Title is not { Length: > 0 and <= 512 } ||
                query.Creator is not { Length: <= 512 } || authorsToMatch.Length == 0))
                return MetadataGatheringResult.Skip(SourceId);

            var search = isbn is not null
                ? $"isbn={Uri.EscapeDataString(isbn)}"
                : $"title={Uri.EscapeDataString(query.Title!)}&author={Uri.EscapeDataString(authorsToMatch[0])}";
            var url = new Uri($"https://openlibrary.org/search.json?{search}&fields=key,title,author_name,isbn&limit=20");
            sourceUrl = url.AbsoluteUri;
            var json = await http.GetStringAsync(url, cancellationToken,
                TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            var response = JsonSerializer.Deserialize<BookSearchResponse>(json);
            if (response?.Documents is not { } rows || response.TotalIsExact == false || response.Total != rows.Length)
                throw new NoUniqueBookMatchException(sourceUrl);

            var candidates = rows.OfType<BookDocument>()
                .Where(row => isbn is not null
                    ? (row.Isbns ?? []).OfType<string>().Any(value => TaggedMediaQuery.Isbn(value) == isbn)
                    : LookupText.Same(row.Title, query.Title) &&
                      SameAuthors((row.Authors ?? []).OfType<string>(), authorsToMatch))
                .Where(row => row.Key?.StartsWith("/works/OL", StringComparison.Ordinal) == true)
                .DistinctBy(row => row.Key).Take(2).ToArray();
            if (candidates.Length != 1 || candidates[0].Title is not { Length: > 0 } title)
                throw new NoUniqueBookMatchException(sourceUrl);

            var book = candidates[0];
            properties["Title"] = title;
            var authors = string.Join("; ", (book.Authors ?? []).OfType<string>());
            if (authors.Length > 0) properties["Authors"] = authors;
            if (isbn is not null) properties["ISBN"] = isbn;
            return MetadataGatheringResult.Success(SourceId, "https://openlibrary.org" + book.Key);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is not MetadataLookupException)
        {
            throw new LookupRequestFailedException(sourceUrl, exception);
        }
    }

    private static string? ReadComicWriters(string? writers) => writers is null ? null :
        string.Join("; ", writers.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase));

    private static bool SameAuthors(IEnumerable<string> returnedAuthors, IEnumerable<string> taggedAuthors)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        return returnedAuthors.Select(LookupText.Normalize).Order(comparer)
            .SequenceEqual(taggedAuthors.Select(LookupText.Normalize).Order(comparer), comparer);
    }
}
