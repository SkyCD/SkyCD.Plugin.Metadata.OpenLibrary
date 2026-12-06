using SkyCD.SDK.Localization;
using SkyCD.UI.Localization;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Configuration;

internal static class OpenLibrarySettingsText
{
    /// <summary>Translation namespace for this plugin, derived like the host registry derives it.</summary>
    internal static readonly string Namespace = TranslationNamespace.FromAssemblyName(
        typeof(OpenLibrarySettingsText).Assembly.GetName().Name, PluginId);

    /// <summary>Short-key lookups in <see cref="Namespace"/>.</summary>
    internal static readonly ILocalizationScope Text = LocalizationService.Current.ForNamespace(Namespace);

    // Plugin id from AssemblyInfo.cs; used only when the assembly falls outside the SkyCD.Plugin.* convention.
    private const string PluginId = "skycd.metadata-openlibrary";

    public const string Heading = "ui.Heading";
    public const string ApplicableMedia = "ui.ApplicableMedia";
    public const string RequiredMetadata = "ui.RequiredMetadata";
    public const string NetworkUse = "ui.NetworkUse";
    public const string Dependency = "ui.Dependency";
}
