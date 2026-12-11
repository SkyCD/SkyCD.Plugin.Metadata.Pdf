using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Pdf.Exceptions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using SkyCD.Plugin.Metadata.Pdf.Models;
using SkyCD.Plugin.Metadata.Pdf.Parsing;

namespace SkyCD.Plugin.Metadata.Pdf;

/// <summary>
/// Extracts document metadata and a bounded text excerpt from a PDF without altering it.
/// </summary>
/// <remarks>
/// No script is executed and no external reference is followed: the plugin holds bytes rather than a path, so
/// a document that points at another file or a URL has no way to make this plugin fetch it, and the parser
/// reads structure and text operators only. Fields the document does not carry are omitted rather than
/// published as empty strings, so "unknown" stays distinguishable from "none".
/// </remarks>
public sealed class PdfMetadataPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Pdf Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly PdfPluginOptions options;

    public PdfMetadataPlugin()
        : this(PdfPluginOptions.Default)
    {
    }

    public PdfMetadataPlugin(PdfPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => PdfSchema.MetadataSchemaId;
    public int OutputSchemaVersion => PdfSchema.MetadataSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => PdfSchema.MetadataPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => PdfSchema.MetadataUnits;
    public IReadOnlyList<string> SupportedExtensions => PdfSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => PdfSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        var data = await PdfSourceReader.ReadAllAsync(input, properties, options.MaxSourceBytes, cancellationToken)
            .ConfigureAwait(false);

        PdfDocument document;
        try
        {
            // Lenient parsing plus skipped missing fonts: a damaged or font-incomplete document should still
            // yield the metadata that is readable, rather than failing the whole extraction.
            document = PdfDocument.Open(data, new ParsingOptions
            {
                UseLenientParsing = true,
                SkipMissingFonts = true
            });
        }
        catch (PdfDocumentEncryptedException exception)
        {
            // Reported distinctly from corruption: the file is intact, it just needs a credential that this
            // plugin will neither request, guess nor store.
            throw new PdfAuthenticationRequiredException("the document is password protected", exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Different parsers surface a credential problem differently, so the encryption dictionary is the
            // tie-breaker: a document that declares one and will not open is auth-required, not corrupt.
            if (DeclaresEncryption(data))
            {
                throw new PdfAuthenticationRequiredException("the document is password protected", exception);
            }

            throw new PdfDocumentParseException(exception);
        }

        using (document)
        {
            cancellationToken.ThrowIfCancellationRequested();
            input.Progress?.Report(new MediaProgress(0.4));

            properties[PdfSchema.Container] = "pdf";
            properties[PdfSchema.PageCount] = document.NumberOfPages;
            properties[PdfSchema.IsEncrypted] = document.IsEncrypted;

            if (document.Version > 0)
            {
                properties[PdfSchema.PdfVersion] = document.Version;
            }

            var information = document.Information;
            AddText(properties, PdfSchema.Title, information.Title);
            AddText(properties, PdfSchema.Author, information.Author);
            AddText(properties, PdfSchema.Subject, information.Subject);
            AddText(properties, PdfSchema.Keywords, information.Keywords);
            AddText(properties, PdfSchema.Creator, information.Creator);
            AddText(properties, PdfSchema.Producer, information.Producer);
            AddTimestamp(properties, PdfSchema.CreatedAt, information.GetCreatedDateTimeOffset());
            AddTimestamp(properties, PdfSchema.ModifiedAt, information.GetModifiedDateTimeOffset());

            AddFirstPageGeometry(properties, document);
            input.Progress?.Report(new MediaProgress(0.7));

            AddTextExcerpt(properties, document, cancellationToken);

            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Success(SourceId);
        }
    }

    private void AddFirstPageGeometry(IDictionary<string, object> properties, PdfDocument document)
    {
        if (document.NumberOfPages < 1)
        {
            return;
        }

        try
        {
            var page = document.GetPage(1);
            if (page.Width > 0)
            {
                properties[PdfSchema.PageWidth] = Math.Round(page.Width, 2);
            }

            if (page.Height > 0)
            {
                properties[PdfSchema.PageHeight] = Math.Round(page.Height, 2);
            }
        }
        catch (Exception exception) when (exception is PdfDocumentEncryptedException or InvalidOperationException)
        {
            // A first page that cannot be laid out leaves the geometry absent; the rest of the metadata stands.
        }
    }

    /// <summary>
    /// Collects a bounded plain-text excerpt from the leading pages. The bound is a character count rather
    /// than a page count, so a single dense page cannot blow past it, and truncation is reported explicitly
    /// so a consumer knows a search miss may be outside the excerpt.
    /// </summary>
    private void AddTextExcerpt(IDictionary<string, object> properties, PdfDocument document, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        var truncated = false;
        var pageLimit = Math.Min(document.NumberOfPages, options.MaxTextExcerptPages);

        for (var number = 1; number <= pageLimit; number++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string text;
            try
            {
                text = document.GetPage(number).Text;
            }
            catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
            {
                // A page that cannot be read is skipped; the excerpt keeps what earlier pages produced.
                continue;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            var remaining = options.MaxTextExcerptCharacters - builder.Length;
            if (remaining <= 0)
            {
                truncated = true;
                break;
            }

            if (text.Length > remaining)
            {
                builder.Append(text, 0, remaining);
                truncated = true;
                break;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(text);
        }

        if (builder.Length == 0)
        {
            // A scanned or image-only document has no text layer; absence is the honest empty state.
            return;
        }

        properties[PdfSchema.TextExcerpt] = builder.ToString();
        properties[PdfSchema.TextExcerptTruncated] = truncated;
    }

    /// <summary>
    /// Scans the tail of the document for an <c>/Encrypt</c> trailer entry. Only the last kilobyte is
    /// inspected, because that is where the trailer lives, and a document that declares encryption and will
    /// not open needs a credential rather than being reported as corrupt.
    /// </summary>
    private static bool DeclaresEncryption(byte[] data)
    {
        var start = Math.Max(0, data.Length - 1024);
        var tail = Encoding.ASCII.GetString(data, start, data.Length - start);
        return tail.Contains("/Encrypt", StringComparison.Ordinal);
    }

    private static void AddText(IDictionary<string, object> properties, string key, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            properties[key] = text.Trim();
        }
    }

    private static void AddTimestamp(IDictionary<string, object> properties, string key, DateTimeOffset? timestamp)
    {
        if (timestamp is { } value)
        {
            properties[key] = value;
        }
    }
}
