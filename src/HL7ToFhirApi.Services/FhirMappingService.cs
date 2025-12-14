using Hl7.Fhir.Model;
using HL7ToFhirApi.Core;
using NHapi.Base.Model;
using NHapi.Model.V24.Segment;
using NHapi.Model.V24.Message;
using NHapi.Model.V24.Datatype;

namespace HL7ToFhirApi.Services;

public class FhirMappingService : IFhirMapper
{
    private readonly HashSet<string> _supportedMessageTypes = new()
    {
        "ADT^A01", // Admit patient
        "ADT^A04", // Register patient
        "ADT^A08", // Update patient information
        "ORU^R01"  // Observation result
    };

    public Bundle MapToFhir(IMessage hl7Message)
    {
        if (hl7Message == null)
        {
            throw new ArgumentNullException(nameof(hl7Message));
        }

        var bundle = new Bundle
        {
            Type = Bundle.BundleType.Collection,
            Timestamp = DateTimeOffset.Now
        };

        try
        {
            // Map PID segment to Patient resource (common across all ADT messages)
            var pidSegment = GetSegment<PID>(hl7Message, "PID");
            if (pidSegment != null)
            {
                var patient = MapPidToPatient(pidSegment);
                bundle.Entry.Add(new Bundle.EntryComponent
                {
                    Resource = patient,
                    FullUrl = $"urn:uuid:{Guid.NewGuid()}"
                });
            }

            // For ORU messages, map OBX segments to Observation resources
            if (hl7Message.GetStructureName().Contains("ORU"))
            {
                MapObservations(hl7Message, bundle);
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to map HL7 message to FHIR: {ex.Message}", ex);
        }

        return bundle;
    }

    public bool IsMessageTypeSupported(string messageType)
    {
        return _supportedMessageTypes.Contains(messageType);
    }

    public IEnumerable<string> GetSupportedMessageTypes()
    {
        return _supportedMessageTypes;
    }

    private Patient MapPidToPatient(PID pidSegment)
    {
        var patient = new Patient();

        // Map patient identifiers
        if (pidSegment.PatientID?.ID?.Value != null)
        {
            patient.Identifier.Add(new Identifier
            {
                System = "urn:oid:2.16.840.1.113883.19.5",
                Value = pidSegment.PatientID.ID.Value
            });
        }

        // Map patient name
        if (pidSegment.GetPatientName().Length > 0)
        {
            var hl7Name = pidSegment.GetPatientName(0);
            var humanName = new HumanName
            {
                Family = hl7Name.FamilyName?.Surname?.Value,
                Given = new List<string>()
            };

            if (!string.IsNullOrEmpty(hl7Name.GivenName?.Value))
            {
                humanName.Given = new[] { hl7Name.GivenName.Value };
            }

            patient.Name.Add(humanName);
        }

        // Map gender
        var gender = pidSegment.AdministrativeSex?.Value;
        patient.Gender = gender?.ToUpper() switch
        {
            "M" => AdministrativeGender.Male,
            "F" => AdministrativeGender.Female,
            "O" => AdministrativeGender.Other,
            "U" => AdministrativeGender.Unknown,
            _ => AdministrativeGender.Unknown
        };

        // Map date of birth
        if (pidSegment.DateTimeOfBirth?.TimeOfAnEvent != null)
        {
            string? dobValue = pidSegment.DateTimeOfBirth.TimeOfAnEvent.Value;
            if (!string.IsNullOrEmpty(dobValue) && dobValue.Length >= 8)
            {
                try
                {
                    var year = int.Parse(dobValue.Substring(0, 4));
                    var month = int.Parse(dobValue.Substring(4, 2));
                    var day = int.Parse(dobValue.Substring(6, 2));
                    patient.BirthDate = new DateTime(year, month, day).ToString("yyyy-MM-dd");
                }
                catch
                {
                    // If date parsing fails, skip birth date
                }
            }
        }

        // Map address
        if (pidSegment.GetPatientAddress().Length > 0)
        {
            var hl7Address = pidSegment.GetPatientAddress(0);
            var address = new Address
            {
                Line = new List<string>(),
                City = hl7Address.City != null ? hl7Address.City.Value : null,
                State = hl7Address.StateOrProvince != null ? hl7Address.StateOrProvince.Value : null,
                PostalCode = hl7Address.ZipOrPostalCode != null ? hl7Address.ZipOrPostalCode.Value : null,
                Country = hl7Address.Country != null ? hl7Address.Country.Value : null
            };

            if (hl7Address.StreetAddress != null)
            {
                string? streetAddress = hl7Address.StreetAddress.StreetOrMailingAddress?.Value;
                if (!string.IsNullOrEmpty(streetAddress))
                {
                    address.Line = new List<string> { streetAddress };
                }
            }

            patient.Address.Add(address);
        }

        // Map phone numbers
        if (pidSegment.GetPhoneNumberHome().Length > 0)
        {
            var hl7Phone = pidSegment.GetPhoneNumberHome(0);
            // XTN field - get formatted number or raw value (v2.4 structure)
            if (hl7Phone != null)
            {
                // Try the complete formatted number first
                string? phoneValue = hl7Phone.Get9999999X99999CAnyText?.Value;

                // If empty, try combining area code and phone number
                if (string.IsNullOrWhiteSpace(phoneValue))
                {
                    string? areaCode = hl7Phone.AreaCityCode?.Value;
                    string? phoneNumber = hl7Phone.PhoneNumber?.Value;
                    if (!string.IsNullOrWhiteSpace(areaCode) && !string.IsNullOrWhiteSpace(phoneNumber))
                    {
                        phoneValue = $"({areaCode}) {phoneNumber}";
                    }
                    else if (!string.IsNullOrWhiteSpace(phoneNumber))
                    {
                        phoneValue = phoneNumber;
                    }
                }

                if (!string.IsNullOrWhiteSpace(phoneValue))
                {
                    patient.Telecom.Add(new ContactPoint
                    {
                        System = ContactPoint.ContactPointSystem.Phone,
                        Value = phoneValue,
                        Use = ContactPoint.ContactPointUse.Home
                    });
                }
            }
        }

        return patient;
    }

    private void MapObservations(IMessage hl7Message, Bundle bundle)
    {
        // cast to ORU_R01 message to access the structured groups
        if (hl7Message is not ORU_R01 oruMessage)
        {
            return;
        }

        // get patient reference if available in bundle
        string? patientReference = null;
        var patientEntry = bundle.Entry.FirstOrDefault(e => e.Resource is Patient);
        if (patientEntry != null)
        {
            patientReference = patientEntry.FullUrl;
        }

        // iterate through all PATIENT_RESULT groups
        int patientResultCount = oruMessage.PATIENT_RESULTRepetitionsUsed;
        for (int i = 0; i < patientResultCount; i++)
        {
            var patientResult = oruMessage.GetPATIENT_RESULT(i);

            // extract and map patient from nested PID segment if not already in bundle
            if (patientReference == null && patientResult.PATIENT?.PID != null)
            {
                var pid = patientResult.PATIENT.PID;
                // only create patient resource if PID has meaningful data
                bool hasMeaningfulData = !string.IsNullOrEmpty(pid.PatientID?.ID?.Value) ||
                                        pid.GetPatientName().Length > 0;

                if (hasMeaningfulData)
                {
                    var patient = MapPidToPatient(pid);
                    var patientFullUrl = $"urn:uuid:{Guid.NewGuid()}";
                    bundle.Entry.Add(new Bundle.EntryComponent
                    {
                        Resource = patient,
                        FullUrl = patientFullUrl
                    });
                    patientReference = patientFullUrl;
                }
            }

            // iterate through all ORDER_OBSERVATION groups within this patient result
            int orderObsCount = patientResult.ORDER_OBSERVATIONRepetitionsUsed;
            for (int j = 0; j < orderObsCount; j++)
            {
                var orderObservation = patientResult.GetORDER_OBSERVATION(j);

                // get the OBR segment (observation request/order)
                var obrSegment = orderObservation.OBR;
                string? diagnosticServiceId = obrSegment?.UniversalServiceIdentifier?.Identifier?.Value;

                // iterate through all OBSERVATION groups within this order
                int observationCount = orderObservation.OBSERVATIONRepetitionsUsed;
                for (int k = 0; k < observationCount; k++)
                {
                    var observationGroup = orderObservation.GetOBSERVATION(k);
                    var obxSegment = observationGroup.OBX;

                    if (obxSegment != null)
                    {
                        var observation = MapObxToObservation(obxSegment, patientReference, diagnosticServiceId);
                        if (observation != null)
                        {
                            bundle.Entry.Add(new Bundle.EntryComponent
                            {
                                Resource = observation,
                                FullUrl = $"urn:uuid:{Guid.NewGuid()}"
                            });
                        }
                    }
                }
            }
        }
    }

    private Observation? MapObxToObservation(OBX obxSegment, string? patientReference, string? diagnosticServiceId)
    {
        var observation = new Observation
        {
            Status = ObservationStatus.Final
        };

        // map observation status from OBX-11
        if (obxSegment.ObservationResultStatus?.Value != null)
        {
            observation.Status = obxSegment.ObservationResultStatus.Value switch
            {
                "F" => ObservationStatus.Final,
                "P" => ObservationStatus.Preliminary,
                "C" => ObservationStatus.Corrected,
                "X" => ObservationStatus.Cancelled,
                "I" => ObservationStatus.Registered,
                _ => ObservationStatus.Final
            };
        }

        // link to patient if reference is available
        if (!string.IsNullOrEmpty(patientReference))
        {
            observation.Subject = new ResourceReference(patientReference);
        }

        // map observation identifier/code from OBX-3
        if (obxSegment.ObservationIdentifier != null)
        {
            var code = new CodeableConcept();
            var coding = new Coding();

            if (!string.IsNullOrEmpty(obxSegment.ObservationIdentifier.Identifier?.Value))
            {
                coding.Code = obxSegment.ObservationIdentifier.Identifier.Value;
            }

            if (!string.IsNullOrEmpty(obxSegment.ObservationIdentifier.Text?.Value))
            {
                coding.Display = obxSegment.ObservationIdentifier.Text.Value;
                code.Text = obxSegment.ObservationIdentifier.Text.Value;
            }

            if (!string.IsNullOrEmpty(obxSegment.ObservationIdentifier.NameOfCodingSystem?.Value))
            {
                coding.System = MapCodingSystemToUri(obxSegment.ObservationIdentifier.NameOfCodingSystem.Value);
            }

            code.Coding.Add(coding);
            observation.Code = code;
        }

        // map observation value from OBX-5 based on value type in OBX-2
        string? valueType = obxSegment.ValueType?.Value;
        if (obxSegment.GetObservationValue().Length > 0)
        {
            var observationValue = obxSegment.GetObservationValue(0);
            MapObservationValue(observation, observationValue, valueType);
        }

        // map units from OBX-6
        if (obxSegment.Units != null && !string.IsNullOrEmpty(obxSegment.Units.Identifier?.Value))
        {
            // if value is quantity, add unit to it
            if (observation.Value is Quantity quantity)
            {
                quantity.Unit = obxSegment.Units.Text?.Value ?? obxSegment.Units.Identifier.Value;
                quantity.Code = obxSegment.Units.Identifier.Value;
                quantity.System = "http://unitsofmeasure.org"; // UCUM
            }
        }

        // map reference range from OBX-7
        if (!string.IsNullOrEmpty(obxSegment.ReferencesRange?.Value))
        {
            observation.ReferenceRange.Add(new Observation.ReferenceRangeComponent
            {
                Text = obxSegment.ReferencesRange.Value
            });
        }

        // map abnormal flags from OBX-8
        if (obxSegment.GetAbnormalFlags().Length > 0)
        {
            var abnormalFlag = obxSegment.GetAbnormalFlags(0)?.Value;
            if (!string.IsNullOrEmpty(abnormalFlag))
            {
                observation.Interpretation.Add(new CodeableConcept
                {
                    Coding = new List<Coding>
                    {
                        new Coding
                        {
                            System = "http://terminology.hl7.org/CodeSystem/v3-ObservationInterpretation",
                            Code = MapAbnormalFlagToInterpretation(abnormalFlag),
                            Display = abnormalFlag
                        }
                    }
                });
            }
        }

        // map observation date/time from OBX-14
        if (obxSegment.DateTimeOfTheObservation?.TimeOfAnEvent?.Value != null)
        {
            string dateTimeValue = obxSegment.DateTimeOfTheObservation.TimeOfAnEvent.Value;
            observation.Effective = ParseHl7DateTime(dateTimeValue);
        }

        // add category for laboratory observations
        observation.Category.Add(new CodeableConcept
        {
            Coding = new List<Coding>
            {
                new Coding
                {
                    System = "http://terminology.hl7.org/CodeSystem/observation-category",
                    Code = "laboratory",
                    Display = "Laboratory"
                }
            }
        });

        return observation;
    }

    private void MapObservationValue(Observation observation, Varies observationValue, string? valueType)
    {
        if (observationValue?.Data == null)
        {
            return;
        }

        switch (valueType)
        {
            case "NM": // numeric
                if (observationValue.Data is NM nmValue && !string.IsNullOrEmpty(nmValue.Value))
                {
                    if (decimal.TryParse(nmValue.Value, out decimal numericValue))
                    {
                        observation.Value = new Quantity
                        {
                            Value = numericValue
                        };
                    }
                }
                break;

            case "ST": // string
            case "TX": // text
            case "FT": // formatted text
                if (observationValue.Data is ST stValue && !string.IsNullOrEmpty(stValue.Value))
                {
                    observation.Value = new FhirString(stValue.Value);
                }
                else if (observationValue.Data is TX txValue && !string.IsNullOrEmpty(txValue.Value))
                {
                    observation.Value = new FhirString(txValue.Value);
                }
                else if (observationValue.Data is FT ftValue && !string.IsNullOrEmpty(ftValue.Value))
                {
                    observation.Value = new FhirString(ftValue.Value);
                }
                break;

            case "CE": // coded element
            case "CWE": // coded with exceptions
                if (observationValue.Data is CE ceValue)
                {
                    observation.Value = new CodeableConcept
                    {
                        Coding = new List<Coding>
                        {
                            new Coding
                            {
                                Code = ceValue.Identifier?.Value,
                                Display = ceValue.Text?.Value,
                                System = MapCodingSystemToUri(ceValue.NameOfCodingSystem?.Value)
                            }
                        },
                        Text = ceValue.Text?.Value
                    };
                }
                break;

            case "TS": // timestamp
                if (observationValue.Data is TS tsValue && !string.IsNullOrEmpty(tsValue.TimeOfAnEvent?.Value))
                {
                    observation.Value = ParseHl7DateTime(tsValue.TimeOfAnEvent.Value);
                }
                break;

            default:
                // for unknown types, try to get string representation
                var stringValue = observationValue.Data.ToString();
                if (!string.IsNullOrEmpty(stringValue))
                {
                    observation.Value = new FhirString(stringValue);
                }
                break;
        }
    }

    private DataType? ParseHl7DateTime(string hl7DateTime)
    {
        if (string.IsNullOrEmpty(hl7DateTime))
        {
            return null;
        }

        try
        {
            // HL7 datetime format: YYYYMMDDHHMMSS.SSSS+/-ZZZZ
            // minimum length is 4 (year only)
            if (hl7DateTime.Length >= 4)
            {
                int year = int.Parse(hl7DateTime.Substring(0, 4));
                int month = hl7DateTime.Length >= 6 ? int.Parse(hl7DateTime.Substring(4, 2)) : 1;
                int day = hl7DateTime.Length >= 8 ? int.Parse(hl7DateTime.Substring(6, 2)) : 1;

                if (hl7DateTime.Length >= 14)
                {
                    int hour = int.Parse(hl7DateTime.Substring(8, 2));
                    int minute = int.Parse(hl7DateTime.Substring(10, 2));
                    int second = int.Parse(hl7DateTime.Substring(12, 2));

                    var dateTime = new DateTime(year, month, day, hour, minute, second, DateTimeKind.Unspecified);
                    return new FhirDateTime(dateTime);
                }
                else if (hl7DateTime.Length >= 8)
                {
                    return new Date(year, month, day);
                }
                else
                {
                    // only year and month
                    return new FhirDateTime($"{year:D4}-{month:D2}");
                }
            }
        }
        catch
        {
            // if parsing fails, return null
        }

        return null;
    }

    private string? MapCodingSystemToUri(string? codingSystem)
    {
        if (string.IsNullOrEmpty(codingSystem))
        {
            return null;
        }

        // map common HL7 coding systems to FHIR URIs
        return codingSystem.ToUpper() switch
        {
            "LN" or "LNC" => "http://loinc.org",
            "SCT" or "SNM" => "http://snomed.info/sct",
            "UCUM" => "http://unitsofmeasure.org",
            "ICD10" => "http://hl7.org/fhir/sid/icd-10",
            "ICD9" => "http://hl7.org/fhir/sid/icd-9-cm",
            "CPT" => "http://www.ama-assn.org/go/cpt",
            "RXNORM" => "http://www.nlm.nih.gov/research/umls/rxnorm",
            _ => $"urn:oid:{codingSystem}" // fallback to OID format
        };
    }

    private string MapAbnormalFlagToInterpretation(string abnormalFlag)
    {
        // map HL7 v2 abnormal flags to FHIR interpretation codes
        return abnormalFlag.ToUpper() switch
        {
            "L" => "L",     // Low
            "H" => "H",     // High
            "LL" => "LL",   // Critical low
            "HH" => "HH",   // Critical high
            "N" => "N",     // Normal
            "A" => "A",     // Abnormal
            "AA" => "AA",   // Very abnormal
            "<" => "L",     // Below low normal
            ">" => "H",     // Above high normal
            _ => abnormalFlag
        };
    }

    private T? GetSegment<T>(IMessage message, string segmentName) where T : class
    {
        try
        {
            var segmentProperty = message.GetType().GetProperty(segmentName);
            if (segmentProperty != null)
            {
                return segmentProperty.GetValue(message) as T;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }
}
