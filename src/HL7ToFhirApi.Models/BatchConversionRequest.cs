using System.ComponentModel.DataAnnotations;

namespace HL7ToFhirApi.Models;

public class BatchConversionRequest
{
    /// <summary>
    /// Collection of HL7 v2 messages to convert
    /// </summary>
    [Required(ErrorMessage = "At least one HL7 message is required")]
    [MinLength(1, ErrorMessage = "At least one HL7 message is required")]
    public List<string> Hl7Messages { get; set; } = new();

    /// <summary>
    /// Optional: Whether to return the result as JSON or XML (default: JSON)
    /// </summary>
    public OutputFormat OutputFormat { get; set; } = OutputFormat.Json;
}
