using System.ComponentModel.DataAnnotations;

namespace HL7ToFhirApi.Models;

public class ConversionRequest
{
    /// <summary>
    /// The raw HL7 v2 message to convert
    /// </summary>
    [Required(ErrorMessage = "HL7 message is required")]
    public string Hl7Message { get; set; } = string.Empty;

    /// <summary>
    /// Optional: Whether to return the result as JSON or XML (default: JSON)
    /// </summary>
    public OutputFormat OutputFormat { get; set; } = OutputFormat.Json;
}

public enum OutputFormat
{
    Json,
    Xml
}
