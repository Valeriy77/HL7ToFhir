namespace HL7ToFhirApi.Models;

public class ConversionError
{
    /// <summary>
    /// Error code
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Error message
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Additional details about the error
    /// </summary>
    public string? Details { get; set; }
}
