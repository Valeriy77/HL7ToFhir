using Hl7.Fhir.Model;
using NHapi.Base.Model;

namespace HL7ToFhirApi.Core;

public interface IFhirMapper
{
    /// <summary>
    /// Maps an HL7 v2 message to a FHIR Bundle containing mapped resources
    /// </summary>
    /// <param name="hl7Message">Parsed HL7 message</param>
    /// <returns>FHIR Bundle with mapped resources</returns>
    Bundle MapToFhir(IMessage hl7Message);

    /// <summary>
    /// Checks if a message type is supported for mapping
    /// </summary>
    /// <param name="messageType">HL7 message type (e.g., "ADT^A01")</param>
    /// <returns>True if supported, false otherwise</returns>
    bool IsMessageTypeSupported(string messageType);

    /// <summary>
    /// Gets a list of all supported message types
    /// </summary>
    /// <returns>List of supported message types</returns>
    IEnumerable<string> GetSupportedMessageTypes();
}
