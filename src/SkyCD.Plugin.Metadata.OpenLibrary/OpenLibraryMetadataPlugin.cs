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

public sealed class OpenLibraryMetadataPlugin : IMetadataGatherer, IPluginConfigurationCapability,
    ILocalizationPluginCapability, ITranslationRegistryConsumer
{
    private const string Id = "openlibrary";
    private readonly IHttpClient http;

    public OpenLibraryMetadataPlugin(IHttpClient http) =>
        this.http = http ?? throw new ArgumentNullException(nameof(http));

    public string SourceId => Id;
    public string DisplayName => "Open Library";
    public IReadOnlyList<string> KnownHosts => ["openlibrary.org"];
    public IReadOnlyList<PluginConfigurationDescriptor> Configurations => [new(Id, DisplayName)];

    private static readonly EmbeddedTranslationCatalog Catalogs =
        new(typeof(OpenLibraryMetadataPlugin).Assembly, "SkyCD.Plugin.Metadata.OpenLibrary.Translations.");

    /// <inheritdoc />
    public void InitializeTranslationRegistry(ITranslationRegistry registry) =>
        registry.RegisterCatalog(Catalogs);

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> GetTranslations() => Catalogs.GetTranslations();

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

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target, IDictionary<string, string> properties,
        CancellationToken cancellationToken)
    {
        try
        {
            var query = TaggedMediaQuery.Parse(target.Kind == MetadataTargetKind.Text ? target.Value : null);
            if (query is null) return MetadataGatheringResult.Failure(SourceId, null, "Missing book metadata.");
            var isbn = TaggedMediaQuery.Isbn(query.Identifier);
            var authorsToMatch = query.Creator?.Split(';', StringSplitOptions.TrimEntries |
                StringSplitOptions.RemoveEmptyEntries) ?? [];
            if (isbn is null && (string.IsNullOrWhiteSpace(query.Title) || authorsToMatch.Length == 0))
                return MetadataGatheringResult.Failure(SourceId, null, "Missing ISBN or title and author.");

            var search = isbn is not null
                ? $"isbn={Uri.EscapeDataString(isbn)}"
                : $"title={Uri.EscapeDataString(query.Title!)}&author={Uri.EscapeDataString(authorsToMatch[0])}";
            var url = new Uri($"https://openlibrary.org/search.json?{search}&fields=key,title,author_name,isbn&limit=20");
            var json = await http.GetStringAsync(url, cancellationToken,
                TimeSpan.FromSeconds(1)).ConfigureAwait(false);
            var response = JsonSerializer.Deserialize<BookSearchResponse>(json);
            if (response?.Documents is not { } rows || response.TotalIsExact == false || response.Total != rows.Length)
                return MetadataGatheringResult.Failure(SourceId, null, "No unique book match.");

            var candidates = rows.OfType<BookDocument>()
                .Where(row => isbn is not null
                    ? (row.Isbns ?? []).OfType<string>().Any(value => TaggedMediaQuery.Isbn(value) == isbn)
                    : LookupText.Same(row.Title, query.Title) &&
                      SameAuthors((row.Authors ?? []).OfType<string>(), authorsToMatch))
                .Where(row => row.Key?.StartsWith("/works/OL", StringComparison.Ordinal) == true)
                .DistinctBy(row => row.Key).Take(2).ToArray();
            if (candidates.Length != 1 || candidates[0].Title is not { Length: > 0 } title)
                return MetadataGatheringResult.Failure(SourceId, null, "No unique book match.");

            var book = candidates[0];
            var facts = new Dictionary<string, string> { ["Title"] = title };
            var authors = string.Join("; ", (book.Authors ?? []).OfType<string>());
            if (authors.Length > 0) facts["Authors"] = authors;
            if (isbn is not null) facts["ISBN"] = isbn;
            return MetadataGatheringResult.Success(SourceId, "https://openlibrary.org" + book.Key, facts);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return MetadataGatheringResult.Failure(SourceId, null, exception.GetType().Name);
        }
    }

    private static bool SameAuthors(IEnumerable<string> returnedAuthors, IEnumerable<string> taggedAuthors)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        return returnedAuthors.Select(LookupText.Normalize).Order(comparer)
            .SequenceEqual(taggedAuthors.Select(LookupText.Normalize).Order(comparer), comparer);
    }
}
