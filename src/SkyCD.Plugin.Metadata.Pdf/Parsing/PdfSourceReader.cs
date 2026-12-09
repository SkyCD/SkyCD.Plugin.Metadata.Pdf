using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Pdf.Exceptions;

namespace SkyCD.Plugin.Metadata.Pdf.Parsing;

/// <summary>
/// Reads a bounded source into memory before any PDF library sees it.
/// </summary>
/// <remarks>
/// Both the parser and the renderer take a byte array rather than a stream, and reading in one pass keeps the
/// host's budget accounting simple: the charge equals the document size, once. Because the plugin only ever
/// holds bytes and never a path, it cannot follow an external file reference even if a document asks it to.
/// </remarks>
internal static class PdfSourceReader
{
    private const int ChunkBytes = 256 * 1024;

    public static async Task<byte[]> ReadAllAsync(
        MetadataGatheringInput input,
        IDictionary<string, object> properties,
        long maxSourceBytes,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = input.Stream;
        var length = source.CanSeek ? source.Length :
            properties.TryGetValue("Length", out var value) && value is long knownLength ? knownLength : (long?)null;
        var limit = Math.Min(maxSourceBytes, int.MaxValue);
        if (length > limit)
            throw new PdfSourceTooLargeException(length.Value, maxSourceBytes);

        byte[] bytes;
        if (length is >= 0)
        {
            bytes = new byte[length.Value];
            try
            {
                await source.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
            }
            catch (EndOfStreamException exception)
            {
                throw new PdfDecodeException("the source ended before its reported length", exception);
            }
        }
        else
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[(int)Math.Min(ChunkBytes, limit + 1)];
            while (true)
            {
                var count = (int)Math.Min(chunk.Length, limit - buffer.Length + 1);
                var read = await source.ReadAsync(chunk.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
                if (read == 0)
                    break;
                if (read > limit - buffer.Length)
                    throw new PdfSourceTooLargeException(buffer.Length + read, maxSourceBytes);

                buffer.Write(chunk, 0, read);
            }

            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
            throw new PdfDecodeException("the source is empty");

        if (bytes.Length < 5 || !StartsWithPdfMagic(bytes))
        {
            throw new PdfDecodeException("the source does not start with a PDF header");
        }

        return bytes;
    }

    private static bool StartsWithPdfMagic(byte[] data) =>
        data[0] == (byte)'%' && data[1] == (byte)'P' && data[2] == (byte)'D' && data[3] == (byte)'F' && data[4] == (byte)'-';
}
