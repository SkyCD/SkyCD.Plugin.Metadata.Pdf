using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Pdf.Exceptions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;
using SkyCD.Plugin.Metadata.Pdf.Export;
using SkyCD.Plugin.Metadata.Pdf.Models;
using SkyCD.Plugin.Metadata.Pdf.Parsing;

namespace SkyCD.Plugin.Metadata.Pdf;

/// <summary>
/// Renders a bounded thumbnail of a PDF's first page.
/// </summary>
/// <remarks>
/// Rendering is delegated to <see cref="IPdfPageRenderer"/> so that a missing or unloadable rasterizer
/// degrades to a metadata-only result instead of failing the extraction. A password-protected document is
/// reported as needing a credential; no password is requested, guessed or stored, and none is passed to the
/// rasterizer.
/// </remarks>
public sealed class PdfPreviewPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "PDF Preview";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly PdfPluginOptions options;
    private readonly IPdfPageRenderer renderer;

    public PdfPreviewPlugin()
        : this(PdfPluginOptions.Default, new DocnetPdfPageRenderer())
    {
    }

    public PdfPreviewPlugin(PdfPluginOptions options)
        : this(options, new DocnetPdfPageRenderer())
    {
    }

    /// <summary>Hosts and tests may supply their own rasterizer.</summary>
    public PdfPreviewPlugin(PdfPluginOptions options, IPdfPageRenderer renderer)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
    }

    public string OutputSchemaId => PdfSchema.PreviewSchemaId;
    public int OutputSchemaVersion => PdfSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => PdfSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => PdfSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => PdfSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        // Checked before any read: with no rasterizer there is nothing to produce, so the source budget is
        // left untouched and the metadata capability carries the result alone.
        if (!renderer.IsAvailable)
        {
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        var data = await PdfSourceReader.ReadAllAsync(input, properties, options.MaxSourceBytes, cancellationToken)
            .ConfigureAwait(false);

        // Confirming the document is readable and unencrypted costs little and turns an unusable rasterizer
        // failure into the correct diagnosis: a password-protected file is an auth-required state, not a
        // rendering problem.
        try
        {
            using var document = PdfDocument.Open(data, new ParsingOptions
            {
                UseLenientParsing = true,
                SkipMissingFonts = true
            });

            if (document.IsEncrypted && document.NumberOfPages < 1)
            {
                throw new PdfAuthenticationRequiredException("the document is password protected");
            }
        }
        catch (PdfDocumentEncryptedException exception)
        {
            throw new PdfAuthenticationRequiredException("the document is password protected", exception);
        }
        catch (PdfAuthenticationRequiredException)
        {
            throw;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new PdfDocumentParseException(exception);
        }

        input.Progress?.Report(new MediaProgress(0.4));

        var png = await renderer
            .RenderPageAsync(data, pageIndex: 0, options.MaxThumbnailDimension, cancellationToken)
            .ConfigureAwait(false);

        input.Progress?.Report(new MediaProgress(1));

        if (png is null || png.Length == 0)
        {
            return MetadataGatheringResult.Skip(SourceId);
        }

        properties[KnownPropertyKeys.Thumbnail] = new MediaPreviewArtifact("image/png", png);
        return MetadataGatheringResult.Success(SourceId);
    }
}
