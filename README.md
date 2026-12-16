[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.Pdf?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.Pdf?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Pdf/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.Pdf/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Pdf/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.Pdf/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Pdf/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# PDF Document Metadata and First-Page Previews

When SkyCD indexes your PDF files, this plugin reads the details each document carries about
itself: page count, the PDF format version, document properties such as title, author, subject
and keywords, creation and modification dates, the size of the first page, and a short text
excerpt from the leading pages. It also renders a small picture of the first page, so your
catalog can show what a document looks like instead of a bare file name. PDF (Portable
Document Format) is the document format that keeps its layout on every device, and the files
you receive as reports or manuals are usually PDFs. Everything is read locally from the
file you already have: there is no online lookup, no account, and a document can never make
this plugin run code or fetch anything from a link it contains.

Supported format: [Portable Document Format (.pdf)](https://pdfa.org/resource/iso-32000-pdf/).

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "PDF Document Metadata and First-Page Previews" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

Releases also feed the marketplace:
[plugins.json manifest](https://skycd.github.io/SkyCD.Plugin.Metadata.Pdf/plugins.json)
and [NuGet service index](https://skycd.github.io/SkyCD.Plugin.Metadata.Pdf/index.json).

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.Pdf.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Pdf/releases).
2. A `.nupkg` file is a ZIP archive: extract it and copy the contents of its `lib/` folder into a
   new folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Usage

The plugin adds no window of its own. It answers SkyCD's metadata collection, which runs while
you scan a folder, and the **Fill missing data…** wizard for files you select afterwards.

1. Scan or rescan the folder that holds your documents, for example a folder containing
   `Quarterly Report.pdf`.
2. After the scan, each PDF's catalog entry carries the values the document provides:
   `Container` (`pdf`), `PageCount`, `PdfVersion`, `IsEncrypted`, `Title`, `Author`, `Subject`,
   `Keywords`, `Creator`, `Producer`, `CreatedAt`, `ModifiedAt`, `PageWidth`, `PageHeight`,
   `TextExcerpt` and `TextExcerptTruncated`. Only the fields the document actually contains are
   filled, so an empty field stays empty rather than being guessed. A thumbnail of the first
   page is stored with the entry.
3. To fill an entry that was scanned before the plugin was installed, select the file and choose
   **Fill missing data…**. The wizard asks this plugin the same questions and writes the answers
   as ordinary catalog properties.

How the plugin treats unusual files:

- A password-protected document is reported as needing a password. The plugin never requests,
  guesses or stores a password, and none is passed to the renderer.
- A scanned document with no text layer simply has no excerpt.
- If the first page cannot be drawn, the entry still gets its metadata, and the missing picture
  is reported as "no image" rather than a failure.
- The excerpt is capped at the leading pages and a character limit, and truncation is marked, so
  you know a search miss may fall outside the excerpt. The thumbnail is scaled down to a small
  size, and documents above the plugin's size limit are refused before any byte is read.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Pdf/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK. This plugin builds entirely from the published
  `SkyCD.SDK` NuGet package, so no SkyCD source checkout is required; restore needs read access to
  the SkyCD GitHub Packages feed.
- Build and test:
  `dotnet build src/SkyCD.Plugin.Metadata.Pdf/SkyCD.Plugin.Metadata.Pdf.csproj -c Release`
  and
  `dotnet test tests/SkyCD.Plugin.Metadata.Pdf.Tests/SkyCD.Plugin.Metadata.Pdf.Tests.csproj -c Release`.

## License

[MIT](LICENSE). The bundled PDF libraries have their own licenses.
[Third-party notices](third-party).