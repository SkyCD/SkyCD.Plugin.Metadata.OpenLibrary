[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Open Library Book Lookup

Gives the ebooks and comics in your SkyCD catalog proper book details by asking
[Open Library](https://openlibrary.org), the free book catalogue, for the matching work. A file that
was scanned with little more than a file name comes back with a clean title, the full list of authors
and a valid ISBN (the identifier number printed on the book), which makes searching, sorting and
grouping far more useful. Only the ISBN, or the title and the first author, leaves your computer, and
only as a search request to openlibrary.org.
When a work cannot be matched with confidence, or the site cannot be reached, the file is left exactly
as it was and you can still type the details yourself.

## What it needs

This plugin does not open ebook or comic files itself; it works on the details other plugins already
read from them:

- **eBook Metadata and Covers**: reads the ISBN, or the title and authors, out of EPUB, MOBI and
  similar ebooks.
- **eComic Metadata and Covers**: reads the series or title and the writer out of CBZ/CBR comics.

SkyCD keeps Open Library turned off while either of those plugins is missing or disabled, so the book
lookup always runs after the ebook and comic details have been read.

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Install **eBook Metadata and Covers** and **eComic Metadata and Covers** if they are not there yet.
3. Search for "Open Library Book Lookup" in the marketplace and choose **Install**.
4. Turn the plugin on. SkyCD offers to switch the two required plugins on together with it, so no
   restart is needed.

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.OpenLibrary.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the plugin files into a new folder under your
   SkyCD plugin folder (set under **Options → Plugins → Plugin folder**). Install the two metadata
   plugins the same way.
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

Published releases also feed the marketplace:
[plugins.json manifest](https://skycd.github.io/SkyCD.Plugin.Metadata.OpenLibrary/plugins.json) ·
[NuGet service index](https://skycd.github.io/SkyCD.Plugin.Metadata.OpenLibrary/index.json).

## Usage

1. Scan a folder that holds ebooks or comics. The two metadata plugins record what each file declares
   about itself; nothing is sent online during the scan.
2. Select the files in the catalog and choose **Fill missing data…**. The wizard opens and its first
   step, **Fill data automatically**, asks every installed metadata source for the fields that are
   still empty.
3. Open Library searches by ISBN when the ebook has a valid one, and by title plus author otherwise.
   For an EPUB carrying ISBN `9780140328721` it finds a single work and SkyCD writes the title
   *Fantastic Mr. Fox*, the authors *Roald Dahl* and the ISBN `9780140328721` onto the catalog entry.
   A comic matched by title and writer, for example *Sandman* by *Neil Gaiman*, is filled the same way.
   Once a single work is confirmed, the plugin reads that work's public JSON record and adds only the
   facts it carries, bounded to 2000 characters for the description, 20 entries and 1000 characters
   per list field: `Plot` (description), `Year` (first publish year), `Genre` (subjects separated by
   a vertical bar), `Publisher`, `Language`, `Series`, `PageCount` (the search result's median
   page count, as a number) and `Image` (the Open Library cover URL, for example
   `https://covers.openlibrary.org/b/id/6498519-L.jpg`). `Image` is URL-only: the plugin does not
   fetch arbitrary cover resources, and the same host retains only the URL as a property.
4. Step through the wizard: files that were filled no longer ask for those fields, and the rest are
   offered as empty inputs you can complete by hand. Closing the wizard saves what you entered.
5. Read the result back in the file's details. The title, authors and ISBN are ordinary catalog
   properties, so they can be shown as columns and searched like any other field.

### When nothing happens

- The file is not an ebook or comic type: it is skipped and no request is made.
- The file has neither a valid ISBN nor a title and author: it is skipped, nothing is sent.
- More than one work matches, or the authors do not match the tagged ones exactly: the lookup is
  declined as "no unique book match" so a wrong title is never written.
- openlibrary.org is unreachable, slow or offline: only that file's lookup fails, the remaining fields
  are still offered for manual entry, and the catalog keeps the details it already had. If the search
  itself succeeds but the work-record request fails or returns malformed data, the already matched
  title, authors and ISBN are still kept and no enrichment fields are written.

## Configuration

**Options → Plugins → Open Library** has no settings to change. The page is a summary of what the
plugin does with your data: which media it covers, which metadata it needs from the ebook and comic
plugins, exactly what is sent over the network and to whom (including the second work-record request
after a unique match, and that the cover is stored as a URL without fetching the image), and why the
two required plugins must stay enabled.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.OpenLibrary/issues).
- To add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; the plugin builds against the host-supplied `SkyCD.UI` assembly, so a
  [SkyCD](https://github.com/SkyCD/SkyCD) checkout at `main` is needed under `.host/SkyCD` (or point
  the MSBuild property `SkyCDHostRoot` at that checkout). Restore requires access to the SkyCD GitHub
  Packages feed with `read:packages` rights.
- Build and test:
  `dotnet build src/SkyCD.Plugin.Metadata.OpenLibrary -c Release` and
  `dotnet test tests/SkyCD.Plugin.Metadata.OpenLibrary.Tests -c Release --no-build`.
- Releases: bump `<Version>` in the project file, merge, then tag the commit as `v<version>`. GitHub
  Actions packs the plugin, publishes it to GitHub Packages and attaches the `.nupkg` to the release.