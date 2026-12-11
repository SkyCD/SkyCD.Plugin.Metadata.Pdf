using System;

namespace SkyCD.Plugin.Metadata.Pdf.Exceptions;

/// <summary>
/// Exception thrown when a source claims to be a PDF but cannot be parsed.
/// </summary>
public abstract class PdfDecodeException : Exception
{
    private const string PredefinedMessage = "The PDF document could not be read.";

    protected PdfDecodeException()
        : base(PredefinedMessage)
    {
    }

    protected PdfDecodeException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected PdfDecodeException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
