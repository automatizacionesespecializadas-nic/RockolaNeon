using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RockolaNeon.Services;

public sealed record ClientHardwareFingerprint(int Version, Dictionary<string, string> Components);

public sealed record ClientLicensePayload(
    int Version,
    string LicenseUid,
    string CustomerCode,
    string DeviceCode,
    string ComputerName,
    string HardwareFingerprint,
    string Type,
    string StartDate,
    string? EndDate,
    string IssuedUtc);

public sealed record ClientLicenseEnvelope(string PayloadJson, string Signature);

public enum ClientLicenseState
{
    Invalid,
    HardwareMismatch,
    NotYetValid,
    Active,
    Grace,
    Expired
}

public sealed record ClientLicenseValidation(
    ClientLicenseState State,
    string Message,
    ClientLicensePayload? Payload = null)
{
    public bool AllowsPlayback => State is ClientLicenseState.Active or ClientLicenseState.Grace;
}

public static class LicenseContractValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static ClientLicenseValidation Validate(
        string envelopeJson,
        ClientHardwareFingerprint currentFingerprint,
        string publicKeyPem,
        DateTimeOffset nowLocal)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(publicKeyPem))
                return Invalid("No está configurada la clave pública oficial de RockolaNeon.");

            var envelope = JsonSerializer.Deserialize<ClientLicenseEnvelope>(envelopeJson, JsonOptions);
            if (envelope is null || string.IsNullOrWhiteSpace(envelope.PayloadJson)
                || string.IsNullOrWhiteSpace(envelope.Signature))
                return Invalid("El archivo no contiene payloadJson y signature.");

            byte[] signature;
            try
            {
                signature = Convert.FromBase64String(envelope.Signature);
            }
            catch (FormatException)
            {
                return Invalid("La firma de la licencia no tiene formato Base64 válido.");
            }

            using (var verifier = ECDsa.Create())
            {
                verifier.ImportFromPem(publicKeyPem);
                if (!verifier.VerifyData(
                    Encoding.UTF8.GetBytes(envelope.PayloadJson),
                    signature,
                    HashAlgorithmName.SHA256))
                    return Invalid("La firma no corresponde a la clave oficial. La licencia fue alterada o no fue emitida por License Manager.");
            }

            var payload = JsonSerializer.Deserialize<ClientLicensePayload>(envelope.PayloadJson, JsonOptions);
            if (payload is null || payload.Version != 2)
                return Invalid("La licencia debe utilizar el contrato firmado versión 2.");

            if (string.IsNullOrWhiteSpace(payload.LicenseUid)
                || string.IsNullOrWhiteSpace(payload.CustomerCode)
                || string.IsNullOrWhiteSpace(payload.ComputerName)
                || string.IsNullOrWhiteSpace(payload.DeviceCode)
                || string.IsNullOrWhiteSpace(payload.Type)
                || string.IsNullOrWhiteSpace(payload.HardwareFingerprint)
                || !payload.DeviceCode.StartsWith("Rockonola-", StringComparison.OrdinalIgnoreCase))
                return Invalid("La licencia no contiene la identidad Rockonola- válida.");

            if (!DateOnly.TryParseExact(payload.StartDate, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var startDate))
                return Invalid("La fecha de inicio de la licencia no es válida.");

            DateOnly? endDate = null;
            if (string.Equals(payload.Type, "RENTAL", StringComparison.OrdinalIgnoreCase))
            {
                if (!DateOnly.TryParseExact(payload.EndDate, "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedEnd))
                    return Invalid("La renta debe incluir una fecha de vencimiento válida.");
                if (parsedEnd < startDate)
                    return Invalid("La fecha de vencimiento no puede ser anterior al inicio.");
                endDate = parsedEnd;
            }
            else if (string.Equals(payload.Type, "PERMANENT", StringComparison.OrdinalIgnoreCase))
            {
                if (payload.EndDate is not null)
                    return Invalid("Una licencia permanente no debe tener fecha de vencimiento.");
            }
            else
            {
                return Invalid("El tipo de licencia debe ser RENTAL o PERMANENT.");
            }

            if (!DateTimeOffset.TryParseExact(payload.IssuedUtc, "O", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out _))
                return Invalid("La fecha de emisión de la licencia no es válida.");

            var storedFingerprint = JsonSerializer.Deserialize<ClientHardwareFingerprint>(
                payload.HardwareFingerprint, JsonOptions);
            if (!IsValidFingerprint(storedFingerprint) || !IsValidFingerprint(currentFingerprint))
                return Invalid("La huella de hardware está incompleta o no cumple el contrato v2.");

            if (!HardwareMatches(storedFingerprint!, currentFingerprint))
                return new ClientLicenseValidation(
                    ClientLicenseState.HardwareMismatch,
                    "La licencia está firmada, pero no corresponde al hardware de esta PC.",
                    payload);

            var today = DateOnly.FromDateTime(nowLocal.DateTime);
            if (today < startDate)
                return new ClientLicenseValidation(ClientLicenseState.NotYetValid,
                    $"La licencia comienza el {startDate:dd/MM/yyyy}.", payload);

            if (string.Equals(payload.Type, "PERMANENT", StringComparison.OrdinalIgnoreCase))
                return new ClientLicenseValidation(ClientLicenseState.Active,
                    "Licencia permanente activa.", payload);

            if (today <= endDate!.Value)
                return new ClientLicenseValidation(ClientLicenseState.Active,
                    $"Licencia de renta activa hasta el {endDate:dd/MM/yyyy}.", payload);

            if (today <= endDate.Value.AddDays(3))
                return new ClientLicenseValidation(ClientLicenseState.Grace,
                    $"Licencia vencida. Período de gracia hasta el {endDate.Value.AddDays(3):dd/MM/yyyy}.", payload);

            return new ClientLicenseValidation(ClientLicenseState.Expired,
                "La licencia venció y el período de gracia de tres días terminó.", payload);
        }
        catch (CryptographicException)
        {
            return Invalid("No se pudo cargar la clave pública oficial o validar la firma.");
        }
        catch (JsonException)
        {
            return Invalid("El archivo de licencia contiene JSON inválido.");
        }
        catch (ArgumentException)
        {
            return Invalid("El archivo de licencia contiene datos no válidos.");
        }
    }

    public static bool HardwareMatches(
        ClientHardwareFingerprint stored,
        ClientHardwareFingerprint current)
    {
        if (stored.Version != 2 || current.Version != 2
            || stored.Components is null || current.Components is null)
            return false;

        var common = stored.Components.Keys.Intersect(current.Components.Keys, StringComparer.Ordinal);
        var availableCount = common.Count();
        if (availableCount < 3)
            return false;

        var requiredMatches = availableCount >= 4 ? 3 : 2;
        var matches = stored.Components.Count(pair =>
            current.Components.TryGetValue(pair.Key, out var value)
            && string.Equals(pair.Value, value, StringComparison.OrdinalIgnoreCase));

        return matches >= requiredMatches;
    }

    private static bool IsValidFingerprint(ClientHardwareFingerprint? fingerprint)
    {
        if (fingerprint is null || fingerprint.Version != 2
            || fingerprint.Components is null
            || fingerprint.Components.Count is < 3 or > 4)
            return false;

        return fingerprint.Components.All(pair =>
            !string.IsNullOrWhiteSpace(pair.Key)
            && pair.Value is { Length: 64 }
            && pair.Value.All(Uri.IsHexDigit));
    }

    private static ClientLicenseValidation Invalid(string message)
        => new(ClientLicenseState.Invalid, message);
}
