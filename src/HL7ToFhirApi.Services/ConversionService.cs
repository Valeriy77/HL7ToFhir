using Hl7.Fhir.Model;
using HL7ToFhirApi.Core;

namespace HL7ToFhirApi.Services;

public class ConversionService : IConversionService
{
    private readonly IHl7Parser _parser;
    private readonly IFhirMapper _mapper;

    public ConversionService(IHl7Parser parser, IFhirMapper mapper)
    {
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
    }

    public Bundle ConvertToFhir(string hl7Message)
    {
        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            throw new ArgumentException("HL7 message cannot be null or empty", nameof(hl7Message));
        }

        // Validate the HL7 message
        if (!_parser.Validate(hl7Message))
        {
            throw new ArgumentException("Invalid HL7 message format", nameof(hl7Message));
        }

        // Get message type and check if supported
        var messageType = _parser.GetMessageType(hl7Message);
        if (!_mapper.IsMessageTypeSupported(messageType))
        {
            throw new NotSupportedException($"Message type '{messageType}' is not supported for conversion");
        }

        // Parse the HL7 message
        var parsedMessage = _parser.Parse(hl7Message);

        // Map to FHIR
        var fhirBundle = _mapper.MapToFhir(parsedMessage);

        return fhirBundle;
    }

    public IEnumerable<Bundle> ConvertToFhirBatch(IEnumerable<string> hl7Messages)
    {
        if (hl7Messages == null)
        {
            throw new ArgumentNullException(nameof(hl7Messages));
        }

        var results = new List<Bundle>();

        foreach (var hl7Message in hl7Messages)
        {
            try
            {
                var bundle = ConvertToFhir(hl7Message);
                results.Add(bundle);
            }
            catch (Exception ex)
            {
                // Create an error bundle for failed conversions
                var errorBundle = new Bundle
                {
                    Type = Bundle.BundleType.Collection
                };

                errorBundle.Entry.Add(new Bundle.EntryComponent
                {
                    Resource = new OperationOutcome
                    {
                        Issue = new List<OperationOutcome.IssueComponent>
                        {
                            new OperationOutcome.IssueComponent
                            {
                                Severity = OperationOutcome.IssueSeverity.Error,
                                Code = OperationOutcome.IssueType.Invalid,
                                Diagnostics = ex.Message
                            }
                        }
                    }
                });

                results.Add(errorBundle);
            }
        }

        return results;
    }

    public bool CanConvert(string hl7Message)
    {
        if (string.IsNullOrWhiteSpace(hl7Message))
        {
            return false;
        }

        try
        {
            if (!_parser.Validate(hl7Message))
            {
                return false;
            }

            var messageType = _parser.GetMessageType(hl7Message);
            return _mapper.IsMessageTypeSupported(messageType);
        }
        catch
        {
            return false;
        }
    }
}
