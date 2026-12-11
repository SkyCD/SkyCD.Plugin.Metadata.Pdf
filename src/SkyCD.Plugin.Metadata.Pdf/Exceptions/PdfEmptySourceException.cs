namespace SkyCD.Plugin.Metadata.Pdf.Exceptions;

public sealed class PdfEmptySourceException()
    : PdfDecodeException("the source is empty");
