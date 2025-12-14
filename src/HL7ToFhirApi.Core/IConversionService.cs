using Hl7.Fhir.Model;

namespace HL7ToFhirApi.Core;

public interface IConversionService
{
    /// <summary>
    /// Converts an HL7 v2 message to a FHIR Bundle
    /// </summary>
    /// <param name="hl7Message">Raw HL7 message string</param>
    /// <returns>FHIR Bundle with mapped resources</returns>
    /// <exception cref="ArgumentException">Thrown when HL7 message is invalid</exception>
    /// <exception cref="NotSupportedException">Thrown when message type is not supported</exception>
    Bundle ConvertToFhir(string hl7Message);

    /// <summary>
    /// Converts multiple HL7 v2 messages to FHIR Bundles
    /// </summary>
    /// <param name="hl7Messages">Collection of raw HL7 message strings</param>
    /// <returns>Collection of FHIR Bundles</returns>
    IEnumerable<Bundle> ConvertToFhirBatch(IEnumerable<string> hl7Messages);

    /// <summary>
    /// Validates if an HL7 message can be converted
    /// </summary>
    /// <param name="hl7Message">Raw HL7 message string</param>
    /// <returns>True if the message can be converted, false otherwise</returns>
    bool CanConvert(string hl7Message);
}
