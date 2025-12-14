using Hl7.Fhir.Serialization;
using HL7ToFhirApi.Core;
using HL7ToFhirApi.Models;
using Microsoft.AspNetCore.Mvc;

namespace HL7ToFhirApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConversionController : ControllerBase
{
    private readonly IConversionService _conversionService;
    private readonly IHl7Parser _parser;
    private readonly IFhirMapper _mapper;
    private readonly ILogger<ConversionController> _logger;

    public ConversionController(
        IConversionService conversionService,
        IHl7Parser parser,
        IFhirMapper mapper,
        ILogger<ConversionController> logger)
    {
        _conversionService = conversionService ?? throw new ArgumentNullException(nameof(conversionService));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Converts a single HL7 v2 message to FHIR
    /// </summary>
    /// <param name="request">Conversion request containing the HL7 message</param>
    /// <returns>Conversion response with FHIR bundle</returns>
    [HttpPost]
    [ProducesResponseType(typeof(ConversionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ConversionResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public IActionResult Convert([FromBody] ConversionRequest request)
    {
        try
        {
            _logger.LogInformation("Processing HL7 to FHIR conversion request");

            if (!ModelState.IsValid)
            {
                return BadRequest(new ConversionResponse
                {
                    Success = false,
                    Error = new ConversionError
                    {
                        Code = "INVALID_REQUEST",
                        Message = "Invalid request data",
                        Details = string.Join("; ", ModelState.Values
                            .SelectMany(v => v.Errors)
                            .Select(e => e.ErrorMessage))
                    }
                });
            }

            // Get message type before conversion
            string messageType;
            try
            {
                messageType = _parser.GetMessageType(request.Hl7Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to parse HL7 message");
                return BadRequest(new ConversionResponse
                {
                    Success = false,
                    Error = new ConversionError
                    {
                        Code = "PARSE_ERROR",
                        Message = "Failed to parse HL7 message",
                        Details = ex.Message
                    }
                });
            }

            // Convert to FHIR
            var bundle = _conversionService.ConvertToFhir(request.Hl7Message);

            // Serialize based on output format
            string serializedBundle;
            if (request.OutputFormat == OutputFormat.Xml)
            {
                var xmlSerializer = new FhirXmlSerializer();
                serializedBundle = xmlSerializer.SerializeToString(bundle);
            }
            else
            {
                var jsonSerializer = new FhirJsonSerializer();
                serializedBundle = jsonSerializer.SerializeToString(bundle);
            }

            _logger.LogInformation("Successfully converted HL7 message of type {MessageType} to FHIR", messageType);

            return Ok(new ConversionResponse
            {
                Success = true,
                FhirBundle = serializedBundle,
                MessageType = messageType
            });
        }
        catch (NotSupportedException ex)
        {
            _logger.LogWarning(ex, "Unsupported message type");
            return BadRequest(new ConversionResponse
            {
                Success = false,
                Error = new ConversionError
                {
                    Code = "UNSUPPORTED_MESSAGE_TYPE",
                    Message = ex.Message
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during conversion");
            return StatusCode(500, new ConversionResponse
            {
                Success = false,
                Error = new ConversionError
                {
                    Code = "INTERNAL_ERROR",
                    Message = "An unexpected error occurred during conversion",
                    Details = ex.Message
                }
            });
        }
    }

    /// <summary>
    /// Converts multiple HL7 v2 messages to FHIR
    /// </summary>
    /// <param name="request">Batch conversion request</param>
    /// <returns>Batch conversion response</returns>
    [HttpPost("batch")]
    [ProducesResponseType(typeof(BatchConversionResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult ConvertBatch([FromBody] BatchConversionRequest request)
    {
        try
        {
            _logger.LogInformation("Processing batch conversion of {Count} messages", request.Hl7Messages.Count);

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var response = new BatchConversionResponse
            {
                TotalProcessed = request.Hl7Messages.Count
            };

            foreach (var hl7Message in request.Hl7Messages)
            {
                try
                {
                    var messageType = _parser.GetMessageType(hl7Message);
                    var bundle = _conversionService.ConvertToFhir(hl7Message);

                    string serializedBundle;
                    if (request.OutputFormat == OutputFormat.Xml)
                    {
                        var xmlSerializer = new FhirXmlSerializer();
                        serializedBundle = xmlSerializer.SerializeToString(bundle);
                    }
                    else
                    {
                        var jsonSerializer = new FhirJsonSerializer();
                        serializedBundle = jsonSerializer.SerializeToString(bundle);
                    }

                    response.Results.Add(new ConversionResponse
                    {
                        Success = true,
                        FhirBundle = serializedBundle,
                        MessageType = messageType
                    });

                    response.SuccessCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to convert message in batch");
                    response.Results.Add(new ConversionResponse
                    {
                        Success = false,
                        Error = new ConversionError
                        {
                            Code = "CONVERSION_ERROR",
                            Message = ex.Message
                        }
                    });

                    response.FailureCount++;
                }
            }

            _logger.LogInformation("Batch conversion completed: {Success} succeeded, {Failed} failed",
                response.SuccessCount, response.FailureCount);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during batch conversion");
            return StatusCode(500, new
            {
                error = "An unexpected error occurred during batch conversion",
                details = ex.Message
            });
        }
    }

    /// <summary>
    /// Gets a list of supported HL7 message types
    /// </summary>
    /// <returns>List of supported message types</returns>
    [HttpGet("supported-messages")]
    [ProducesResponseType(typeof(IEnumerable<string>), StatusCodes.Status200OK)]
    public IActionResult GetSupportedMessageTypes()
    {
        var supportedTypes = _mapper.GetSupportedMessageTypes();
        return Ok(new
        {
            supportedMessageTypes = supportedTypes,
            count = supportedTypes.Count()
        });
    }

    /// <summary>
    /// Health check endpoint
    /// </summary>
    /// <returns>Service health status</returns>
    [HttpGet("health")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Health()
    {
        return Ok(new
        {
            status = "healthy",
            timestamp = DateTime.UtcNow,
            service = "HL7 to FHIR Conversion API"
        });
    }
}
