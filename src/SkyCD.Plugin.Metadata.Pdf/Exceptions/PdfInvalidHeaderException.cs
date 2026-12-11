namespace SkyCD.Plugin.Metadata.Pdf.Exceptions;

public sealed class PdfInvalidHeaderException()
    : PdfDecodeException("the source does not start with a PDF header");
