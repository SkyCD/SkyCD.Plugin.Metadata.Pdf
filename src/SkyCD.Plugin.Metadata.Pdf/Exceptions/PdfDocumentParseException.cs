using System;

namespace SkyCD.Plugin.Metadata.Pdf.Exceptions;

public sealed class PdfDocumentParseException(Exception innerException)
    : PdfDecodeException("the document structure could not be parsed", innerException);
