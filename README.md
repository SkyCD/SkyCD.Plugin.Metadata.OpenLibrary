# Open Library Book Lookup for SkyCD

Matches ebook metadata captured by the EBook plugin and comic metadata captured by the
EComic plugin against Open Library works. Both plugins must be installed and enabled. SkyCD keeps
this plugin disabled while either plugin is missing or disabled, so Open Library always runs after
ebook and comic metadata has been scanned. Only the ISBN, or the title and author, leaves this
computer, and only to openlibrary.org. Requests are limited to one per second.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Open Library Book Lookup**, and install the plugin. Restart SkyCD, then run a description pass or open Options to review the plugin page.

## Requirements

- Ebooks with metadata captured by the EBook plugin: a checksum-valid ISBN, or a title and authors.
- Comics with metadata captured by the EComic plugin: a series or title and writer.

## Build and test

The plugin uses the host-supplied `SkyCD.UI` assembly, so a SkyCD checkout must be available at
`.host/SkyCD` or through the `SkyCDHostRoot` MSBuild property. Install the .NET 10 SDK and configure
the SkyCD GitHub Packages source with a credential that has `read:packages` access.

```sh
git clone https://github.com/SkyCD/SkyCD.git .host/SkyCD
git -C .host/SkyCD checkout b8e92122404564e48815665b9cdfed6bea298d2d
dotnet restore src/SkyCD.Plugin.Metadata.OpenLibrary/SkyCD.Plugin.Metadata.OpenLibrary.csproj --locked-mode
dotnet test tests/SkyCD.Plugin.Metadata.OpenLibrary.Tests/SkyCD.Plugin.Metadata.OpenLibrary.Tests.csproj --configuration Release
dotnet pack src/SkyCD.Plugin.Metadata.OpenLibrary/SkyCD.Plugin.Metadata.OpenLibrary.csproj -c Release --no-restore
```

## Host integration tests

The **SkyCD host integration** workflow runs on pull requests and can also be started from the Actions tab. To run locally, check out SkyCD beside this repository at the revision pinned in `.github/workflows/host-integration.yml` and run:

```sh
pwsh -File ../SkyCD/tools/scripts/ci/test-standalone-plugin.ps1 -PluginProject src/SkyCD.Plugin.Metadata.OpenLibrary/SkyCD.Plugin.Metadata.OpenLibrary.csproj
```

## Releases

After a version bump merges, tag the commit with the package version prefixed by `v`. GitHub Actions builds the package, publishes it to GitHub Packages, and attaches it to the GitHub Release. The Pages workflow regenerates the marketplace manifest and the NuGet registration feed from published releases.

[Marketplace manifest](https://skycd.github.io/SkyCD.Plugin.Metadata.OpenLibrary/plugins.json) · [NuGet service index](https://skycd.github.io/SkyCD.Plugin.Metadata.OpenLibrary/index.json)

## License

[ISC](LICENSE).
