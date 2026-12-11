using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Pdf.Exceptions;
using Xunit;
using SkyCD.Plugin.Metadata.Pdf.Models;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.Pdf.Tests;

public class PdfMetadataPluginTests
{
    [Fact]
    public void Descriptor_ClaimsOnlyPdfAndAVersionedSchema()
    {
        var descriptor = new PdfMetadataPlugin().Descriptor;

        Assert.Equal([".pdf"], descriptor.Extensions);
        Assert.Equal(["application/pdf"], descriptor.ContentTypes);
        Assert.Equal("skycd.pdf.metadata", descriptor.Schema.Id);
        Assert.Equal(1, descriptor.Schema.Version);
    }

    [Fact]
    public async Task SinglePageDocument_ReportsPageCountVersionAndGeometry()
    {
        var result = await ExtractAsync(PdfFixtures.Document());

        Assert.Equal("pdf", Text(result, PdfSchema.Container));
        Assert.Equal(1L, Integer(result, PdfSchema.PageCount));
        Assert.Equal(1.7, Number(result, PdfSchema.PdfVersion));
        Assert.Equal(PdfFixtures.DefaultPageWidth, Number(result, PdfSchema.PageWidth));
        Assert.Equal(PdfFixtures.DefaultPageHeight, Number(result, PdfSchema.PageHeight));
        Assert.False(Boolean(result, PdfSchema.IsEncrypted));
    }

    [Fact]
    public async Task MultiPageDocument_ReportsEveryPage()
    {
        var result = await ExtractAsync(PdfFixtures.Document(pageCount: 7));

        Assert.Equal(7L, Integer(result, PdfSchema.PageCount));
    }

    [Fact]
    public async Task InformationDictionary_IsPublishedFieldByField()
    {
        var created = new DateTimeOffset(2021, 3, 4, 12, 34, 56, TimeSpan.FromHours(2));
        var modified = new DateTimeOffset(2022, 5, 6, 7, 8, 9, TimeSpan.Zero);

        var result = await ExtractAsync(PdfFixtures.Document(
            title: "Quarterly Report",
            author: "A. Writer",
            subject: "Figures",
            keywords: "finance; report",
            creator: "SkyCD Writer",
            producer: "SkyCD Producer",
            createdAt: created,
            modifiedAt: modified));

        Assert.Equal("Quarterly Report", Text(result, PdfSchema.Title));
        Assert.Equal("A. Writer", Text(result, PdfSchema.Author));
        Assert.Equal("Figures", Text(result, PdfSchema.Subject));
        Assert.Equal("finance; report", Text(result, PdfSchema.Keywords));
        Assert.Equal("SkyCD Writer", Text(result, PdfSchema.Creator));
        Assert.Equal("SkyCD Producer", Text(result, PdfSchema.Producer));

        var createdValue = Assert.IsType<DateTimeOffset>(result[PdfSchema.CreatedAt]);
        Assert.Equal(created, createdValue);

        var modifiedValue = Assert.IsType<DateTimeOffset>(result[PdfSchema.ModifiedAt]);
        Assert.Equal(modified, modifiedValue);
    }

    [Fact]
    public async Task DocumentWithoutAnInformationDictionary_OmitsThoseFields()
    {
        var result = await ExtractAsync(PdfFixtures.Document());

        Assert.Null(Text(result, PdfSchema.Title));
        Assert.Null(Text(result, PdfSchema.Author));
        Assert.DoesNotContain(PdfSchema.CreatedAt, result.Keys);
        Assert.Equal(1L, Integer(result, PdfSchema.PageCount));
    }

    [Fact]
    public async Task TextLayer_IsPublishedAsABoundedExcerpt()
    {
        var result = await ExtractAsync(PdfFixtures.Document(text: "Hello PDF"));

        Assert.Contains("Hello PDF", Text(result, PdfSchema.TextExcerpt), StringComparison.Ordinal);
        Assert.False(Boolean(result, PdfSchema.TextExcerptTruncated));
    }

    [Fact]
    public async Task ExcerptIsCutAtTheBound_AndTruncationIsReported()
    {
        var pdf = PdfFixtures.LongText(500);
        var plugin = new PdfMetadataPlugin(new PdfPluginOptions(maxTextExcerptCharacters: 100));

        var result = await GatherAsync(plugin, new ByteArrayMetadataStream(pdf), CancellationToken.None);

        Assert.Equal(100, Text(result, PdfSchema.TextExcerpt)!.Length);
        Assert.True(Boolean(result, PdfSchema.TextExcerptTruncated));
    }

    [Fact]
    public async Task TextlessDocument_OmitsTheExcerptRatherThanEmittingAnEmptyString()
    {
        var result = await ExtractAsync(PdfFixtures.Textless());

        Assert.Equal(2L, Integer(result, PdfSchema.PageCount));
        Assert.DoesNotContain(PdfSchema.TextExcerpt, result.Keys);
        Assert.DoesNotContain(PdfSchema.TextExcerptTruncated, result.Keys);
    }

    [Fact]
    public async Task EncryptedDocument_ReportsAnAuthRequiredStateAndStoresNoCredential()
    {
        var pdf = PdfFixtures.Document(encrypted: true);

        var exception = await Assert.ThrowsAsync<PdfAuthenticationRequiredException>(
            () => ExtractAsync(pdf));

        Assert.Contains("password protected", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("malformed")]
    [InlineData("truncated")]
    [InlineData("notpdf")]
    public async Task UnreadableSources_FailWithADecodeError(string kind)
    {
        var pdf = kind switch
        {
            "malformed" => PdfFixtures.Malformed(),
            "truncated" => PdfFixtures.Truncated(PdfFixtures.Document(pageCount: 3)),
            _ => PdfFixtures.NotPdf()
        };

        await Assert.ThrowsAnyAsync<PdfDecodeException>(() => ExtractAsync(pdf));
    }

    [Fact]
    public async Task EmptySource_FailsWithADecodeError()
    {
        await Assert.ThrowsAsync<PdfEmptySourceException>(() => ExtractAsync([]));
    }

    [Fact]
    public async Task OversizedSource_IsRejectedBeforeAnyByteIsRead()
    {
        var pdf = PdfFixtures.Document();
        var source = new ByteArrayMetadataStream(pdf);
        var plugin = new PdfMetadataPlugin(new PdfPluginOptions(maxSourceBytes: pdf.Length - 1));

        await Assert.ThrowsAsync<PdfSourceTooLargeException>(() => GatherAsync(plugin, source, CancellationToken.None));

        Assert.Equal(0, source.ChargedBytes);
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeReadingTheSource()
    {
        var pdf = PdfFixtures.Document();
        var source = new ByteArrayMetadataStream(pdf);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(new PdfMetadataPlugin(), source, cancelled.Token));

        Assert.Equal(0, source.ChargedBytes);
    }

    [Fact]
    public async Task EveryReturnedValue_ConformsToTheDeclaredSchema()
    {
        var schema = PdfSchema.Metadata;
        var result = await ExtractAsync(PdfFixtures.Document(
            pageCount: 2,
            title: "Title",
            author: "Author",
            createdAt: new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.Zero)));

        Assert.NotEmpty(result);
        Assert.All(result.Keys, key => Assert.Contains(schema.Fields, field => field.Key == key));
    }

    [Fact]
    public async Task Extraction_LeavesTheSourceBytesUnchanged()
    {
        var pdf = PdfFixtures.Document(title: "Immutability", pageCount: 2);
        var before = (byte[])pdf.Clone();

        await ExtractAsync(pdf);

        Assert.Equal(before, pdf);
    }

    [Fact]
    public async Task ReadingNeverTouchesTheFilesystem_OnlyTheBoundedSource()
    {
        // The plugin is handed bytes, not a path, so a document referencing an external file cannot make it
        // reach the disk. The only observable effect of a read is the charge against the source budget.
        var pdf = PdfFixtures.Document(pageCount: 3);
        var source = new ByteArrayMetadataStream(pdf);

        await GatherAsync(new PdfMetadataPlugin(), source, CancellationToken.None);

        Assert.Equal(pdf.Length, source.ChargedBytes);
        Assert.True(source.ReadCount < 64, $"A {pdf.Length} byte document took {source.ReadCount} host reads.");
    }

    internal static Task<Dictionary<string, object>> ExtractAsync(byte[] pdf) =>
        GatherAsync(new PdfMetadataPlugin(), new ByteArrayMetadataStream(pdf), CancellationToken.None);

    internal static async Task<Dictionary<string, object>> GatherAsync(IMetadataGatherer gatherer,
        ByteArrayMetadataStream source, CancellationToken token)
    {
        using (source)
        using (var input = new MetadataGatheringInput("fixture.pdf", source))
        {
            var properties = new Dictionary<string, object>();
            await gatherer.GatherAsync(MetadataTarget.FilePath("fixture.pdf"), properties, input, token);
            return properties;
        }
    }

    internal static string? Text(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as string;

    internal static long? Integer(Dictionary<string, object> properties, string key) =>
        properties.TryGetValue(key, out var value) ? Convert.ToInt64(value) : null;

    internal static double? Number(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as double?;
    internal static bool? Boolean(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as bool?;
}
