using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.OpenLibrary.Views;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Configuration;

internal sealed class OpenLibraryOptionsPage(IUserInterfaceService? userInterface) : IPluginConfigurationPage
{
    public string Title => "Open Library";
    public Task OpenAsync(CancellationToken cancellationToken = default) =>
        userInterface?.AvailableConfigurationPages.TryGetValue("plugin:skycd.metadata-openlibrary/openlibrary", out var page) == true
            ? page.OpenAsync(cancellationToken) : Task.CompletedTask;

    public Task<IPluginConfigurationPageInstance> CreatePageAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IPluginConfigurationPageInstance>(new Instance());
    }

    private sealed class Instance : IPluginConfigurationPageInstance
    {
        private OpenLibrarySettingsView? view;
        public object Content => view ??= new OpenLibrarySettingsView();
        public bool IsChanged => false;
        public Task<bool> ValidateAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
