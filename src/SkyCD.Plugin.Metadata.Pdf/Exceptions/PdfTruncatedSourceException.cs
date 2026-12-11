using System;

namespace SkyCD.Plugin.Metadata.Pdf.Exceptions;

public sealed class PdfTruncatedSourceException(Exception innerException)
    : PdfDecodeException("the source ended before its reported length", innerException);
