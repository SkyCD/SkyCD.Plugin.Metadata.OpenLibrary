using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SkyCD.Plugin.Metadata.OpenLibrary;
using SkyCD.Plugin.Metadata.OpenLibrary.Configuration;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Localization;
using SkyCD.UI.Localization;
using Xunit;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Tests;

public sealed class LookupOptionsTests
{
    [AvaloniaFact]
    public async Task OpenLibraryPageExplainsMediaMetadataNetworkAndDependency()
    {
        var capability = new OpenLibraryMetadataPlugin(new StubFetcher(""));

        await AssertPageAsync(capability, "plugins.metadata.openlibrary");
    }

    private static async Task AssertPageAsync(IPluginConfigurationCapability capability, string localizationNamespace)
    {
        LocalizationService.Current.Register(localizationNamespace, SettingsCatalogTests.RegisteredCatalog().GetCatalog);
        var descriptor = Assert.Single(capability.Configurations);
        using var page = await capability.CreatePageAsync(new PluginConfigurationRequest
        {
            ConfigurationId = descriptor.ConfigurationId
        });
        var window = new Window { Content = page.Content, Width = 560, Height = 420 };
        window.Show();
        window.UpdateLayout();
        try
        {
            AssertPageTexts(window, localizationNamespace, SettingsCatalogTests.RegisteredCatalog().GetCatalog("en")!);
        }
        finally
        {
            window.Close();
        }
    }

    private static void AssertPageTexts(Window window, string localizationNamespace,
        string englishCatalog)
    {
        var localization = LocalizationService.Current;
        var keys = LeafKeys(englishCatalog)
            .Where(key => key.StartsWith("window.options.", System.StringComparison.Ordinal)).ToArray();
        Assert.Equal(5, keys.Length);
        foreach (var key in keys)
        {
            var text = Assert.Single(window.GetVisualDescendants().OfType<TextBlock>(),
                candidate => candidate.Text == localization.Get(localizationNamespace + "." + key));
            Assert.True(text.IsEffectivelyVisible);
            Assert.True(text.TextWrapping == Avalonia.Media.TextWrapping.Wrap);
        }
    }

    private static string[] LeafKeys(string yaml)
    {
        var keys = new List<string>();
        var stack = new List<(int Indent, string Name)>();
        foreach (var raw in yaml.Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var indent = raw.TakeWhile(character => character == ' ').Count();
            var trim = raw.Trim();
            var colon = trim.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            var name = trim[..colon];
            var value = trim[(colon + 1)..].Trim();
            while (stack.Count > 0 && indent <= stack[^1].Indent)
            {
                stack.RemoveAt(stack.Count - 1);
            }

            if (value.Length == 0)
            {
                stack.Add((indent, name));
            }
            else
            {
                keys.Add(string.Join('.', stack.Select(item => item.Name).Append(name)));
            }
        }

        return [.. keys];
    }

}
