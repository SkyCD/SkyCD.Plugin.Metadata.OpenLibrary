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
using SkyCD.SDK.Capabilities.Networking;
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

        var properties = new Dictionary<string, object>();
        Task<MetadataGatheringResult> LookupAsync() =>
            provider.GatherAsync(MetadataTarget.Text($$"""{"Identifier":"{{queryIsbn}}"}"""), properties, CancellationToken.None);
        if (accepted)
            Assert.False((await LookupAsync()).Skipped);
        else
            await Assert.ThrowsAnyAsync<MetadataLookupException>(LookupAsync);
        if (accepted)
        {
            Assert.Equal(13, Assert.IsType<string>(properties["ISBN"]).Length);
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
            provider.GatherAsync(MetadataTarget.Text($$"""{"Title":"Example","Creator":"{{taggedAuthors}}"}"""), new Dictionary<string, object>(), CancellationToken.None);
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
            provider.GatherAsync(MetadataTarget.Text("{\"Title\":\"Example\",\"Creator\":\"Alice\"}"), new Dictionary<string, object>(), CancellationToken.None);

        if (accepted)
            Assert.False((await lookup()).Skipped);
        else
            await Assert.ThrowsAsync<NoUniqueBookMatchException>(lookup);
    }

    [Fact]
    public async Task SkipsWithoutScannerMetadataAndMakesNoRequest()
    {
        var fetcher = new StubFetcher("""{"numFound":0,"docs":[]}""");

        var result = await Assert.ThrowsAsync<MissingBookIdentityException>(() =>
            new OpenLibraryMetadataPlugin(fetcher).GatherAsync(
            MetadataTarget.Text("""{"Title":"A Comic"}"""), new Dictionary<string, object>(), CancellationToken.None));
        Assert.Empty(fetcher.Requested);
    }

    [Fact]
    public async Task RequestsOneSecondBetweenLookups()
    {
        var factory = new StubFetcher("""{"numFound":0,"docs":[]}""");
        var provider = new OpenLibraryMetadataPlugin(factory);
        var request = MetadataTarget.Text("""{"Identifier":"9780140328721"}""");

        Assert.Null(factory.MinimumRequestInterval);

        await Assert.ThrowsAsync<NoUniqueBookMatchException>(() =>
            provider.GatherAsync(request, new Dictionary<string, object>(), CancellationToken.None));
        await Assert.ThrowsAsync<NoUniqueBookMatchException>(() =>
            provider.GatherAsync(request, new Dictionary<string, object>(), CancellationToken.None));

        Assert.Equal(TimeSpan.FromSeconds(1), factory.MinimumRequestInterval);
        Assert.Equal(2, factory.Requested.Count);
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
        Assert.Equal([typeof(IHttpClient), typeof(ITranslationService)],
            constructor.GetParameters().Select(parameter => parameter.ParameterType));
        var capability = new OpenLibraryMetadataPlugin(new StubFetcher(""));
        Assert.Equal("openlibrary", capability.SourceId);
        Assert.Contains("openlibrary.org", capability.KnownHosts);
    }

    [Fact]
    public void ExplainsItsMediaMetadataAndNetworkUseInBothLanguages()
    {
        var plugin = new OpenLibraryMetadataPlugin(new StubFetcher(""));

        Assert.Equal(["openlibrary"], plugin.Configurations.Select(static page => page.ConfigurationId));
        var catalog = SettingsCatalogTests.RegisteredCatalog();
        Assert.Contains("network_use:", catalog.GetCatalog("en"));
        Assert.Contains("network_use:", catalog.GetCatalog("lt"));

    }

    private static string? Metadata(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(attribute => attribute.Key == key).Value;

    private static string[] ReplacedPluginIds(Assembly assembly) =>
        Metadata(assembly, "SkyCD.Plugin.Replaces")?.Split([',', ';'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
}
