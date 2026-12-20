using SkyCD.SDK.Services;
using SkyCD.Plugin.Metadata.OpenLibrary.Exceptions;
using System.Collections.Generic;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Attributes;
using SkyCD.SDK.Localization;
using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Tests;

public sealed class OpenLibraryMetadataPluginTests
{
    [Theory]
    [InlineData("9780140328721", "9780140328721", 1, true)]
    [InlineData("9780140328721", "9780140328721", 2, false)]
    [InlineData("0140328726", "9780140328721", 1, true)]
    [InlineData("9780140328721", "0140328726", 1, true)]
    [InlineData("0-8044-2957-x", "9780804429573", 1, true)]
    [InlineData("0140328725", "9780140328721", 1, false)]
    [InlineData("0140328726", "9790140328720", 1, false)]
    [InlineData("9790140328720", "9790140328720", 1, true)]
    public async Task OpenLibraryAcceptsUniquelyIdentifiedBook(string queryIsbn, string listedIsbn, int hits,
        bool accepted)
    {
        var first = $$"""
            {"key":"/works/OL1W","title":"Fantastic Mr. Fox","author_name":["Roald Dahl"],"isbn":["{{listedIsbn}}"]}
            """;
        var second = first.Replace("/works/OL1W", "/works/OL2W", System.StringComparison.Ordinal);
        var rows = hits == 1 ? first : first + "," + second;
        var provider = new OpenLibraryMetadataPlugin(new StubFetcher($$"""{"numFound":{{hits}},"docs":[{{rows}}]}"""));

        var properties = BookProperties(identifier: queryIsbn);
        Task<MetadataGatheringResult> LookupAsync() =>
            provider.GatherAsync(new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);
        if (queryIsbn == "0140328725")
        {
            Assert.True((await LookupAsync()).Skipped);
        }
        else if (accepted)
        {
            Assert.False((await LookupAsync()).Skipped);
            Assert.Equal(13, Assert.IsType<string>(properties["ISBN"]).Length);
        }
        else
        {
            await Assert.ThrowsAnyAsync<MetadataLookupException>(LookupAsync);
        }
    }

    [Theory]
    [InlineData("Alice", """["Alice","Bob"]""", false)]
    [InlineData("Alice", """["Alice"]""", true)]
    [InlineData("Alice; Bob", """["Bob"," alice "]""", true)]
    [InlineData("Alice; Alice; Bob", """["Alice","Bob","Bob"]""", false)]
    public async Task OpenLibraryRequiresTheCompleteAuthorshipForTitleSearch(
        string taggedAuthors, string returnedAuthorsJson, bool accepted)
    {
        var provider = new OpenLibraryMetadataPlugin(new StubFetcher($$"""
            {"numFound":1,"docs":[{"key":"/works/OL2W","title":"Example","author_name":{{returnedAuthorsJson}}}]}
            """));
        Task<MetadataGatheringResult> LookupAsync() =>
            provider.GatherAsync(new MetadataGatheringInput { Query = "fixture" }, BookProperties("Example", taggedAuthors), CancellationToken.None);
        if (accepted)
            Assert.False((await LookupAsync()).Skipped);
        else
            await Assert.ThrowsAnyAsync<MetadataLookupException>(LookupAsync);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task OpenLibraryRequiresAnExactSearchHitCount(bool numFoundExact, bool accepted)
    {
        var provider = new OpenLibraryMetadataPlugin(new StubFetcher($$"""
            {"numFound":1,"numFoundExact":{{numFoundExact.ToString().ToLowerInvariant()}},"start":0,"docs":[
              {"key":"/works/OL1W","title":"Example","author_name":["Alice"]}
            ]}
            """));

        Task<MetadataGatheringResult> lookup() =>
            provider.GatherAsync(new MetadataGatheringInput { Query = "fixture" }, BookProperties("Example", "Alice"), CancellationToken.None);

        if (accepted)
            Assert.False((await lookup()).Skipped);
        else
            await Assert.ThrowsAsync<NoUniqueBookMatchException>(lookup);
    }

    [Fact]
    public async Task SkipsWithoutScannerMetadataAndMakesNoRequest()
    {
        var fetcher = new StubFetcher("""{"numFound":0,"docs":[]}""");

        var result = await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, BookProperties("A Comic"), CancellationToken.None);
        Assert.True(result.Skipped);
        Assert.Empty(fetcher.Requested);
    }

    [Fact]
    public async Task RequestsOneSecondBetweenLookups()
    {
        var factory = new StubFetcher("""{"numFound":0,"docs":[]}""");
        var provider = new OpenLibraryMetadataPlugin(factory);
        var request = new MetadataGatheringInput { Query = "fixture" };

        Assert.Null(factory.MinimumRequestInterval);

        await Assert.ThrowsAsync<NoUniqueBookMatchException>(() =>
            provider.GatherAsync(request, BookProperties(identifier: "9780140328721"), CancellationToken.None));
        await Assert.ThrowsAsync<NoUniqueBookMatchException>(() =>
            provider.GatherAsync(request, BookProperties(identifier: "9780140328721"), CancellationToken.None));

        Assert.Equal(TimeSpan.FromSeconds(1), factory.MinimumRequestInterval);
        Assert.Equal(2, factory.Requested.Count);
    }

    [Theory]
    [InlineData("application/epub+zip", true)]
    [InlineData("application/pdf", false)]
    public async Task CatalogLookupUsesTheIdentifierOnlyForSupportedBooks(string mimeType, bool shouldMatch)
    {
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal)
            ? """{"key":"/works/OL1W"}"""
            : """{"numFound":1,"docs":[{"key":"/works/OL1W","title":"Book","isbn":["9780140328721"]}]}""");
        var plugin = new OpenLibraryMetadataPlugin(fetcher);
        var properties = new Dictionary<string, object>
        {
            ["mimetype"] = mimeType,
            ["Identifier"] = "9780140328721"
        };

        var result = await plugin.GatherAsync(new MetadataGatheringInput { Query = "Unused filename" }, properties, CancellationToken.None);

        Assert.Equal(!shouldMatch, result.Skipped);
        Assert.Equal(shouldMatch ? 2 : 0, fetcher.Requested.Count);
    }

    [Fact]
    public void IsDiscoveredAsAReplacementThatWaitsForBothBookScanners()
    {
        var assembly = typeof(OpenLibraryMetadataPlugin).Assembly;
        var pluginId = assembly.GetCustomAttribute<PluginIdAttribute>();

        Assert.Equal("skycd.metadata-openlibrary", pluginId?.Id);
        Assert.Equal(["SkyCD.Plugin.EBook", "SkyCD.Plugin.EComic"],
            assembly.GetCustomAttributes<RequiredPluginAttribute>().Select(attribute => attribute.PluginId).Order());
        Assert.Equal(["skycd.metadata-media-lookup"], ReplacedPluginIds(assembly));
        Assert.Equal("50", Metadata(assembly, "SkyCD.Metadata.Priority"));
        var constructor = Assert.Single(typeof(OpenLibraryMetadataPlugin).GetConstructors());
        Assert.Equal([typeof(IHttpClientService), typeof(ITranslationService), typeof(IUserInterfaceService)],
            constructor.GetParameters().Select(parameter => parameter.ParameterType));
        var capability = new OpenLibraryMetadataPlugin(new StubFetcher(""));
        Assert.Equal("openlibrary", capability.SourceId);
        Assert.Contains("openlibrary.org", capability.KnownHosts);
    }

    [Fact]
    public void ExplainsItsMediaMetadataAndNetworkUseInBothLanguages()
    {
        var plugin = new OpenLibraryMetadataPlugin(new StubFetcher(""));

        Assert.Equal(["openlibrary"], plugin.ConfigurationPages.Keys);
        var catalog = SettingsCatalogTests.RegisteredCatalog();
        Assert.Contains("network_use:", catalog.GetCatalog("en"));
        Assert.Contains("network_use:", catalog.GetCatalog("lt"));

    }

    [Fact]
    public async Task EnrichesTheSelectedWorkWithBoundedFieldsAndCoverUrl()
    {
        const string search = """
            {"numFound":1,"numFoundExact":true,"docs":[{
              "key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"],
              "first_publish_year":1970,"subject":["Search Subject"],"publisher":["Search Press"],
              "language":["eng"],"number_of_pages_median":88,"cover_i":777,"series":["Search Series"]
            }]}
            """;
        const string work = """
            {
              "description":{"type":"/type/text","value":"A rich description."},
              "first_publish_date":"May 1960",
              "subjects":["Fiction","Adventure"],
              "publishers":["Work Press"],
              "languages":[{"key":"/languages/eng"}],
              "covers":[-1,6498519],
              "series":["Work Series"]
            }
            """;
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal) ? work : search);
        var properties = BookProperties(identifier: "9780140328721");

        var result = await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);

        Assert.False(result.Skipped);
        Assert.Equal("Example", properties["Title"]);
        Assert.Equal("Alice", properties["Authors"]);
        Assert.Equal("9780140328721", properties["ISBN"]);
        Assert.Equal("A rich description.", properties["Plot"]);
        Assert.Equal("1960", properties["Year"]);
        Assert.Equal("Fiction|Adventure", properties["Genre"]);
        Assert.Equal("Work Press", properties["Publisher"]);
        Assert.Equal("eng", properties["Language"]);
        Assert.Equal("Work Series", properties["Series"]);
        Assert.Equal(88L, properties["PageCount"]);
        Assert.Equal("https://covers.openlibrary.org/b/id/6498519-L.jpg", properties["Image"]);
        Assert.Equal(2, fetcher.Requested.Count);
        Assert.EndsWith("/works/OL1W.json", fetcher.Requested[1]);
        Assert.Equal(TimeSpan.FromSeconds(1), fetcher.MinimumRequestInterval);
    }

    [Fact]
    public async Task MissingOptionalWorkFieldsLeaveBaseFactsOnly()
    {
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal)
            ? """{"key":"/works/OL1W"}"""
            : """{"numFound":1,"numFoundExact":true,"docs":[{"key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]}]}""");
        var properties = BookProperties(identifier: "9780140328721");

        var result = await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);

        Assert.False(result.Skipped);
        Assert.Equal("Example", properties["Title"]);
        Assert.Equal("Alice", properties["Authors"]);
        Assert.Equal("9780140328721", properties["ISBN"]);
        Assert.DoesNotContain("Plot", properties.Keys);
        Assert.DoesNotContain("Year", properties.Keys);
        Assert.DoesNotContain("Genre", properties.Keys);
        Assert.DoesNotContain("Image", properties.Keys);
    }

    [Fact]
    public async Task AmbiguousMatchMakesNoWorkRequest()
    {
        const string body = """
            {"numFound":2,"numFoundExact":true,"docs":[
              {"key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]},
              {"key":"/works/OL2W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]}
            ]}
            """;
        var fetcher = new StubFetcher(body);

        await Assert.ThrowsAsync<NoUniqueBookMatchException>(() =>
            new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
                new MetadataGatheringInput { Query = "fixture" }, BookProperties(identifier: "9780140328721"), CancellationToken.None));

        Assert.Single(fetcher.Requested);
        Assert.Contains("search.json", fetcher.Requested[0]);
    }

    [Fact]
    public async Task WorkLookupFailureKeepsBaseFacts()
    {
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal)
            ? null
            : """{"numFound":1,"numFoundExact":true,"docs":[{"key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]}]}""");
        var properties = BookProperties(identifier: "9780140328721");

        var result = await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);

        Assert.False(result.Skipped);
        Assert.Equal("Example", properties["Title"]);
        Assert.Equal("9780140328721", properties["ISBN"]);
        Assert.DoesNotContain("Plot", properties.Keys);
    }

    [Fact]
    public async Task MalformedWorkPayloadKeepsBaseFacts()
    {
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal)
            ? "<html>not json</html>"
            : """{"numFound":1,"numFoundExact":true,"docs":[{"key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]}]}""");
        var properties = BookProperties(identifier: "9780140328721");

        var result = await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);

        Assert.False(result.Skipped);
        Assert.Equal("Example", properties["Title"]);
        Assert.DoesNotContain("Plot", properties.Keys);
    }

    [Fact]
    public async Task EnrichmentCapsDescriptionAndListFields()
    {
        var description = new string('d', 2500);
        var subjects = string.Join(",", Enumerable.Range(1, 25).Select(index => $"\"Subject {index}\""));
        var search = $$"""
            {"numFound":1,"numFoundExact":true,"docs":[{"key":"/works/OL1W","title":"Example","author_name":["Alice"],"isbn":["9780140328721"]}]}
            """;
        var work = $$"""
            {"description":"{{description}}","subjects":[{{subjects}}]}
            """;
        var fetcher = new StubFetcher(url => url.Contains("/works/", StringComparison.Ordinal) ? work : search);
        var properties = BookProperties(identifier: "9780140328721");

        await new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            new MetadataGatheringInput { Query = "fixture" }, properties, CancellationToken.None);

        Assert.Equal(2000, Assert.IsType<string>(properties["Plot"]).Length);
        var genre = Assert.IsType<string>(properties["Genre"]);
        Assert.Equal(20, genre.Split('|').Length);
        Assert.DoesNotContain("Subject 21", genre);
    }

    private static Dictionary<string, object> BookProperties(string? title = null, string? authors = null,
        string? identifier = null)
    {
        var properties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase) { ["mimetype"] = "application/epub+zip" };
        if (title is not null) properties["Title"] = title;
        if (authors is not null) properties["Authors"] = authors;
        if (identifier is not null) properties["Identifier"] = identifier;
        return properties;
    }

    private static string? Metadata(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value;

    private static string[] ReplacedPluginIds(Assembly assembly) =>
        Metadata(assembly, "SkyCD.Plugin.Replaces")?.Split([',', ';'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
}
