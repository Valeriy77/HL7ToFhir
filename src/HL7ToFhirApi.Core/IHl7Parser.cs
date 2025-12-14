using NHapi.Base.Model;

namespace HL7ToFhirApi.Core;

public interface IHl7Parser
{
    /// <summary>
    /// Parses an HL7 v2 message string into a structured message object
    /// </summary>
    /// <param name="hl7Message">The raw HL7 message string</param>
    /// <returns>Parsed HL7 message</returns>
    /// <exception cref="ArgumentException">Thrown when the HL7 message is invalid</exception>
    IMessage Parse(string hl7Message);

    /// <summary>
    /// Validates an HL7 message format
    /// </summary>
    /// <param name="hl7Message">The raw HL7 message string</param>
    /// <returns>True if valid, false otherwise</returns>
    bool Validate(string hl7Message);

    /// <summary>
    /// Gets the message type from an HL7 message
    /// </summary>
    /// <param name="hl7Message">The raw HL7 message string</param>
    /// <returns>Message type (e.g., "ADT^A01")</returns>
    string GetMessageType(string hl7Message);
}
