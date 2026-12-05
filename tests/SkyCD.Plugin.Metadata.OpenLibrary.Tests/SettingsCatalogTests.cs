using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SkyCD.Plugin.Metadata.OpenLibrary.Configuration;
using Xunit;
using YamlDotNet.Serialization;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Tests;

public sealed class SettingsCatalogTests
{
    [Fact]
    public void SupportedCulturesAreEnglishAndLithuanian()
    {
        Assert.Equivalent(new[] { "en", "lt" }, new OpenLibraryMetadataPlugin().GetSupportedCultures());
    }

    [Fact]
    public void CatalogServesOnlyTheRequestedLanguage()
    {
        var plugin = new OpenLibraryMetadataPlugin();

        Assert.Contains("Open Library book lookups", plugin.GetCatalog("en"));
        Assert.DoesNotContain("knygų paieška", plugin.GetCatalog("en"));
        Assert.Contains("knygų paieška", plugin.GetCatalog("lt"));
    }

    [Fact]
    public void UnknownCultureReturnsNullSoTheHostFallsBackToEnglish()
    {
        Assert.Null(new OpenLibraryMetadataPlugin().GetCatalog("fr"));
    }

    [Fact]
    public void BlankCultureIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new OpenLibraryMetadataPlugin().GetCatalog(" "));
    }

    [Fact]
    public void CatalogsMatchTheEmbeddedDocuments()
    {
        var plugin = new OpenLibraryMetadataPlugin();
        var catalogs = plugin.GetTranslations();

        Assert.Equivalent(new[] { "en", "lt" }, catalogs.Keys);
        Assert.Equal(plugin.GetCatalog("en"), catalogs["en"]);
        Assert.Equal(plugin.GetCatalog("lt"), catalogs["lt"]);
    }

    [Fact]
    public void CatalogsParseToIdenticalFlatKeySets()
    {
        var plugin = new OpenLibraryMetadataPlugin();
        var english = Parse(plugin.GetCatalog("en")!);
        var lithuanian = Parse(plugin.GetCatalog("lt")!);

        Assert.Equivalent(english.Keys, lithuanian.Keys);
        Assert.All(english.Values, value => Assert.NotNull(value));
    }

    [Fact]
    public void EnglishCatalogCoversEverySettingsKey()
    {
        var english = Parse(new OpenLibraryMetadataPlugin().GetCatalog("en")!);
        const string scope = "plugins.skycd.metadata-openlibrary.";
        var fields = typeof(OpenLibrarySettingsText).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!);

        Assert.NotEmpty(fields);
        foreach (var key in fields)
        {
            Assert.StartsWith(scope, key);
            Assert.True(english.ContainsKey(key[scope.Length..]), $"Missing key: {key}");
        }
    }

    private static Dictionary<string, string?> Parse(string yaml) =>
        new DeserializerBuilder().WithDuplicateKeyChecking().Build()
            .Deserialize<Dictionary<string, string?>>(yaml);
}
