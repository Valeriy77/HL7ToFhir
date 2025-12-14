namespace HL7ToFhirApi.Models;

public class BatchConversionResponse
{
    /// <summary>
    /// Collection of conversion results
    /// </summary>
    public List<ConversionResponse> Results { get; set; } = new();

    /// <summary>
    /// Total number of messages processed
    /// </summary>
    public int TotalProcessed { get; set; }

    /// <summary>
    /// Number of successful conversions
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// Number of failed conversions
    /// </summary>
    public int FailureCount { get; set; }
}
