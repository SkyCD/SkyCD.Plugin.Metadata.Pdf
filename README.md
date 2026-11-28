# PDF Document Metadata and First-Page Previews for SkyCD

Read page counts, document properties, and a text excerpt, and render a thumbnail of the first page.

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **PDF Document Metadata and First-Page Previews**, and install the plugin. Restart SkyCD to load it.

## Supported formats

[Portable Document Format (.pdf)](https://pdfa.org/resource/iso-32000-pdf/).

## Run the tests

Use the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source.

    dotnet test tests/SkyCD.Plugin.Metadata.Pdf.Tests/SkyCD.Plugin.Metadata.Pdf.Tests.csproj -c Release

## License

[MIT](LICENSE). The [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) accompanies the extracted code.

The bundled PDF libraries have their own licenses. [Third-party notices](third-party).
