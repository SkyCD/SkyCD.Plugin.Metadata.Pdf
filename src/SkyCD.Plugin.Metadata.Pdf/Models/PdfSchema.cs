using System;
using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Media;

namespace SkyCD.Plugin.Metadata.Pdf.Models;

/// <summary>
/// Stable schema identities, field keys and source types published by the PDF plugin. Field keys and units
/// are part of the cached-data contract: changing the meaning or unit of a field requires a new schema
/// version, because the host keys stored results by schema id and version.
/// </summary>
public static class PdfSchema
{
    public const string MetadataSchemaId = "skycd.pdf.metadata";
    public const int MetadataSchemaVersion = 1;

    public const string PreviewSchemaId = "skycd.pdf.preview";
    public const int PreviewSchemaVersion = 2;

    public const string Container = "Container";
    public const string PageCount = "PageCount";
    public const string PdfVersion = "PdfVersion";
    public const string PageWidth = "PageWidth";
    public const string PageHeight = "PageHeight";
    public const string IsEncrypted = "IsEncrypted";

    public const string Title = "Title";
    public const string Author = "Author";
    public const string Subject = "Subject";
    public const string Keywords = "Keywords";
    public const string Creator = "Creator";
    public const string Producer = "Producer";
    public const string CreatedAt = "CreatedAt";
    public const string ModifiedAt = "ModifiedAt";

    /// <summary>Bounded text excerpt of the leading pages, plain text only.</summary>
    public const string TextExcerpt = "TextExcerpt";

    /// <summary>True when the excerpt was cut short by the configured bound.</summary>
    public const string TextExcerptTruncated = "TextExcerptTruncated";

    public static readonly IReadOnlyList<string> Extensions = [".pdf"];

    public static readonly IReadOnlyList<string> ContentTypes = ["application/pdf"];

    public static readonly IReadOnlyDictionary<string, string> MetadataUnits = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [PageWidth] = "pt",
        [PageHeight] = "pt"
    };
    public static readonly IReadOnlyList<string> MetadataPropertyKeys = [
        Container,
        PageCount,
        PdfVersion,
        PageWidth,
        PageHeight,
        IsEncrypted,
        Title,
        Author,
        Subject,
        Keywords,
        Creator,
        Producer,
        CreatedAt,
        ModifiedAt,
        TextExcerpt,
        TextExcerptTruncated
    ];

    /// <summary>Preview results carry the rendered page rather than values, so the schema is identity only.</summary>
    public static readonly IReadOnlyList<string> PreviewPropertyKeys = [KnownPropertyKeys.Thumbnail];
}
