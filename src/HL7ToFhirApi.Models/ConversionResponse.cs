namespace HL7ToFhirApi.Models;

public class ConversionResponse
{
    /// <summary>
    /// Indicates whether the conversion was successful
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// The FHIR Bundle as JSON or XML string
    /// </summary>
    public string? FhirBundle { get; set; }

    /// <summary>
    /// Error details if conversion failed
    /// </summary>
    public ConversionError? Error { get; set; }

    /// <summary>
    /// The message type that was converted (e.g., "ADT^A01")
    /// </summary>
    public string? MessageType { get; set; }
}
