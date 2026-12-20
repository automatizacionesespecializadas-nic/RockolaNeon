using System.Text.Json;

namespace RockolaNeon.Services;

public sealed record ActivationRequest(
    int Version,
    string RequestUid,
    string ComputerName,
    string DeviceCode,
    HardwareFingerprintSet HardwareFingerprint);

public static class ActivationRequestService
{
    public static string CreateJson()
    {
        var request = new ActivationRequest(
            2,
            Guid.NewGuid().ToString("D"),
            HardwareFingerprintService.GetComputerName(),
            "PENDING",
            HardwareFingerprintService.Create());

        return JsonSerializer.Serialize(request, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });
    }
}
