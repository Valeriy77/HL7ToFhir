using HL7ToFhirApi.Core;
using NHapi.Base.Model;
using NHapi.Base.Parser;

namespace HL7ToFhirApi.Services;

public class Hl7ParserService : IHl7Parser
{
    private readonly PipeParser _parser;

    public Hl7ParserService()
    {
        _parser = new PipeParser();
    }

    public IMessage Parse(string hl7Message)
    {
        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            throw new ArgumentException("HL7 message cannot be null or empty", nameof(hl7Message));
        }

        try
        {
            return _parser.Parse(hl7Message);
        }
        catch (Exception ex)
        {
            throw new ArgumentException($"Failed to parse HL7 message: {ex.Message}", nameof(hl7Message), ex);
        }
    }

    public bool Validate(string hl7Message)
    {
        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            return false;
        }

        try
        {
            _parser.Parse(hl7Message);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string GetMessageType(string hl7Message)
    {
        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            throw new ArgumentException("HL7 message cannot be null or empty", nameof(hl7Message));
        }

        try
        {
            var message = _parser.Parse(hl7Message);

            // Parse MSH-9 directly from the message structure name
            // NHapi structure names use underscore (e.g., "ADT_A01")
            // We need to convert to caret format (e.g., "ADT^A01")
            var structureName = message.GetStructureName();

            // Convert structure name from ADT_A01 to ADT^A01
            if (structureName.Contains("_"))
            {
                var parts = structureName.Split('_');
                if (parts.Length == 2)
                {
                    return $"{parts[0]}^{parts[1]}";
                }
            }

            return structureName;
        }
        catch (Exception ex)
        {
            throw new ArgumentException($"Failed to get message type: {ex.Message}", nameof(hl7Message), ex);
        }
    }
}
