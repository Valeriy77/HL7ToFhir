using Hl7.Fhir.Model;
using HL7ToFhirApi.Services;
using NHapi.Base.Parser;

namespace HL7ToFhirApi.Tests;

public class FhirMappingServiceTests
{
    private readonly FhirMappingService _mapper;
    private readonly PipeParser _parser;

    public FhirMappingServiceTests()
    {
        _mapper = new FhirMappingService();
        _parser = new PipeParser();
    }

    [Fact]
    public void MapObservations_SimpleNumericObservation_ShouldMapCorrectly()
    {
        // Arrange - simple ORU^R01 message with one numeric observation
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG001|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        Assert.NotNull(bundle);
        Assert.Equal(Bundle.BundleType.Collection, bundle.Type);

        // should have patient + observation
        Assert.Equal(2, bundle.Entry.Count);

        var patient = bundle.Entry[0].Resource as Patient;
        Assert.NotNull(patient);

        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);
        Assert.Equal(ObservationStatus.Final, observation.Status);

        // check observation code
        Assert.NotNull(observation.Code);
        Assert.Equal("WBC", observation.Code.Coding[0].Code);
        Assert.Equal("White Blood Count", observation.Code.Coding[0].Display);
        Assert.Equal("http://loinc.org", observation.Code.Coding[0].System);

        // check value
        var quantity = observation.Value as Quantity;
        Assert.NotNull(quantity);
        Assert.Equal(7.5m, quantity.Value);
        Assert.Equal("10*3/uL", quantity.Unit);
        Assert.Equal("10*3/uL", quantity.Code);

        // check reference range
        Assert.Single(observation.ReferenceRange);
        Assert.Equal("4.0-11.0", observation.ReferenceRange[0].Text);

        // check interpretation (N = Normal)
        Assert.Single(observation.Interpretation);
        Assert.Equal("N", observation.Interpretation[0].Coding[0].Code);

        // check category
        Assert.Single(observation.Category);
        Assert.Equal("laboratory", observation.Category[0].Coding[0].Code);

        // check patient reference
        Assert.NotNull(observation.Subject);
        Assert.Equal(bundle.Entry[0].FullUrl, observation.Subject.Reference);
    }

    [Fact]
    public void MapObservations_MultipleObservations_ShouldMapAll()
    {
        // Arrange - ORU message with multiple observations
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG002|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||F|||20231214110000\r" +
                        "OBX|2|NM|RBC^Red Blood Count^LN||4.8|10*6/uL|4.2-5.4|N|||F|||20231214110000\r" +
                        "OBX|3|NM|HGB^Hemoglobin^LN||14.5|g/dL|13.5-17.5|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        Assert.NotNull(bundle);
        // 1 patient + 3 observations
        Assert.Equal(4, bundle.Entry.Count);

        var observations = bundle.Entry.Skip(1).Select(e => e.Resource as Observation).ToList();
        Assert.Equal(3, observations.Count);
        Assert.All(observations, obs => Assert.NotNull(obs));

        // verify each observation code
        Assert.Equal("WBC", observations[0].Code.Coding[0].Code);
        Assert.Equal("RBC", observations[1].Code.Coding[0].Code);
        Assert.Equal("HGB", observations[2].Code.Coding[0].Code);

        // verify values
        Assert.Equal(7.5m, (observations[0].Value as Quantity)?.Value);
        Assert.Equal(4.8m, (observations[1].Value as Quantity)?.Value);
        Assert.Equal(14.5m, (observations[2].Value as Quantity)?.Value);
    }

    [Fact]
    public void MapObservations_StringValueType_ShouldMapAsString()
    {
        // Arrange - observation with string value
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG003|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|MICRO^MICROBIOLOGY^LN|||20231214110000\r" +
                        "OBX|1|ST|CULT^Culture Result^LN||No growth|||N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);

        var stringValue = observation.Value as FhirString;
        Assert.NotNull(stringValue);
        Assert.Equal("No growth", stringValue.Value);
    }

    [Fact]
    public void MapObservations_CodedElementValueType_ShouldMapAsCodeableConcept()
    {
        // Arrange - observation with coded element value
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG004|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|BLDTYP^Blood Type^LN|||20231214110000\r" +
                        "OBX|1|CE|BLDTYP^Blood Type^LN||A+^A Positive^ABO|||N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);

        var codeValue = observation.Value as CodeableConcept;
        Assert.NotNull(codeValue);
        Assert.Equal("A+", codeValue.Coding[0].Code);
        Assert.Equal("A Positive", codeValue.Coding[0].Display);
    }

    [Fact]
    public void MapObservations_AbnormalFlags_ShouldMapCorrectly()
    {
        // Arrange - observations with various abnormal flags
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG005|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CHEM^CHEMISTRY^LN|||20231214110000\r" +
                        "OBX|1|NM|GLU^Glucose^LN||45|mg/dL|70-100|L|||F|||20231214110000\r" +
                        "OBX|2|NM|K^Potassium^LN||6.5|mEq/L|3.5-5.0|H|||F|||20231214110000\r" +
                        "OBX|3|NM|NA^Sodium^LN||125|mEq/L|136-145|LL|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observations = bundle.Entry.Skip(1).Select(e => e.Resource as Observation).ToList();

        // Low
        Assert.Equal("L", observations[0].Interpretation[0].Coding[0].Code);

        // High
        Assert.Equal("H", observations[1].Interpretation[0].Coding[0].Code);

        // Critical low
        Assert.Equal("LL", observations[2].Interpretation[0].Coding[0].Code);
    }

    [Fact]
    public void MapObservations_DifferentObservationStatuses_ShouldMapCorrectly()
    {
        // Arrange - observations with different statuses
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG006|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||P|||20231214110000\r" +
                        "OBX|2|NM|RBC^Red Blood Count^LN||4.8|10*6/uL|4.2-5.4|N|||F|||20231214110000\r" +
                        "OBX|3|NM|HGB^Hemoglobin^LN||14.5|g/dL|13.5-17.5|N|||C|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observations = bundle.Entry.Skip(1).Select(e => e.Resource as Observation).ToList();

        Assert.Equal(ObservationStatus.Preliminary, observations[0].Status);
        Assert.Equal(ObservationStatus.Final, observations[1].Status);
        Assert.Equal(ObservationStatus.Corrected, observations[2].Status);
    }

    [Fact]
    public void MapObservations_DateTimeValue_ShouldParseCorrectly()
    {
        // Arrange - observation with date/time in OBX-14
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG007|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|LAB^Laboratory^LN|||20231214110000\r" +
                        "OBX|1|NM|TEST^Test^LN||5.0|mg/dL|||N|||F||20231214113045";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);
        Assert.NotNull(observation.Effective);

        var effectiveDateTime = observation.Effective as FhirDateTime;
        Assert.NotNull(effectiveDateTime);
        // verify the date portion
        Assert.Contains("2023-12-14", effectiveDateTime.Value);
    }

    [Fact]
    public void MapObservations_MultipleOrderObservationGroups_ShouldProcessAll()
    {
        // Arrange - message with multiple OBR segments (multiple orders)
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG008|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||ORDER1|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||F|||20231214110000\r" +
                        "OBR|2||ORDER2|CHEM^CHEMISTRY PANEL^LN|||20231214110000\r" +
                        "OBX|1|NM|GLU^Glucose^LN||95|mg/dL|70-100|N|||F|||20231214110000\r" +
                        "OBX|2|NM|BUN^Blood Urea Nitrogen^LN||18|mg/dL|7-20|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        Assert.NotNull(bundle);
        // 1 patient + 3 observations (1 from CBC, 2 from CHEM)
        Assert.Equal(4, bundle.Entry.Count);

        var observations = bundle.Entry.Skip(1).Select(e => e.Resource as Observation).ToList();
        Assert.Equal(3, observations.Count);

        // verify observation codes
        Assert.Equal("WBC", observations[0].Code.Coding[0].Code);
        Assert.Equal("GLU", observations[1].Code.Coding[0].Code);
        Assert.Equal("BUN", observations[2].Code.Coding[0].Code);
    }

    [Fact]
    public void MapObservations_WithoutPatient_ShouldNotCrash()
    {
        // Arrange - ORU message without PID segment (edge case)
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG009|P|2.4\r" +
                        "OBR|1||12345|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert - should still create observation, just without patient reference
        Assert.NotNull(bundle);
        var observation = bundle.Entry.FirstOrDefault(e => e.Resource is Observation)?.Resource as Observation;
        Assert.NotNull(observation);
        Assert.Null(observation.Subject); // no patient reference
    }

    [Fact]
    public void MapObservations_CodingSystemMapping_ShouldMapToFhirUris()
    {
        // Arrange - observation with LOINC coding system
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG010|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|LAB^Laboratory^LN|||20231214110000\r" +
                        "OBX|1|NM|2345-7^Glucose^LN||95|mg/dL|||N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);
        Assert.Equal("http://loinc.org", observation.Code.Coding[0].System);
        Assert.Equal("2345-7", observation.Code.Coding[0].Code);
    }

    [Fact]
    public void MapObservations_EmptyObservationValue_ShouldHandleGracefully()
    {
        // Arrange - observation without a value
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG011|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|LAB^Laboratory^LN|||20231214110000\r" +
                        "OBX|1|NM|TEST^Test^LN||||||N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert - should create observation even without value
        Assert.NotNull(bundle);
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);
        Assert.Null(observation.Value);
    }

    [Fact]
    public void MapObservations_TextValueType_ShouldMapAsString()
    {
        // Arrange - observation with TX (text) value type
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG012|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|PATH^PATHOLOGY^LN|||20231214110000\r" +
                        "OBX|1|TX|NOTE^Clinical Notes^LN||Patient shows signs of improvement|||N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);

        var textValue = observation.Value as FhirString;
        Assert.NotNull(textValue);
        Assert.Contains("improvement", textValue.Value);
    }

    [Fact]
    public void MapObservations_CategoryIsAlwaysLaboratory_ShouldBeSet()
    {
        // Arrange
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG013|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CBC^COMPLETE BLOOD COUNT^LN|||20231214110000\r" +
                        "OBX|1|NM|WBC^White Blood Count^LN||7.5|10*3/uL|4.0-11.0|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);
        Assert.Single(observation.Category);
        Assert.Equal("laboratory", observation.Category[0].Coding[0].Code);
        Assert.Equal("http://terminology.hl7.org/CodeSystem/observation-category",
                     observation.Category[0].Coding[0].System);
    }

    [Fact]
    public void MapObservations_DecimalValue_ShouldParseCorrectly()
    {
        // Arrange - numeric value with decimals
        var hl7Message = "MSH|^~\\&|LAB|FACILITY|APP|FACILITY|20231214120000||ORU^R01|MSG014|P|2.4\r" +
                        "PID|1||12345^^^MRN||DOE^JOHN||19800101|M\r" +
                        "OBR|1||12345|CHEM^CHEMISTRY^LN|||20231214110000\r" +
                        "OBX|1|NM|CA^Calcium^LN||9.2|mg/dL|8.5-10.5|N|||F|||20231214110000";

        var message = _parser.Parse(hl7Message);

        // Act
        var bundle = _mapper.MapToFhir(message);

        // Assert
        var observation = bundle.Entry[1].Resource as Observation;
        Assert.NotNull(observation);

        var quantity = observation.Value as Quantity;
        Assert.NotNull(quantity);
        Assert.Equal(9.2m, quantity.Value);
    }
}
