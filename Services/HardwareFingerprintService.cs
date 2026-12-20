using Microsoft.Win32;
using System.Management;
using System.Security.Cryptography;
using System.Text;

namespace RockolaNeon.Services;

public sealed record HardwareFingerprintSet(int Version, Dictionary<string, string> Components);

public static class HardwareFingerprintService
{
    private static readonly string[] PlaceholderValues =
    [
        "TO BE FILLED BY O.E.M.",
        "TO BE FILLED BY OEM",
        "DEFAULT STRING",
        "SYSTEM SERIAL NUMBER",
        "UNKNOWN",
        "NONE",
        "NOT SPECIFIED",
        "00000000",
        "0000000000000000"
    ];

    public static HardwareFingerprintSet Create()
    {
        var components = new Dictionary<string, string>(StringComparer.Ordinal);
        var machineGuid = ReadMachineGuid();
        if (!string.IsNullOrWhiteSpace(machineGuid))
            components["machineGuid"] = machineGuid;

        AddWmiComponent(components, "systemUuid",
            "SELECT UUID FROM Win32_ComputerSystemProduct", "UUID");
        AddWmiComponent(components, "baseboardSerial",
            "SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber");
        AddWmiComponent(components, "biosSerial",
            "SELECT SerialNumber FROM Win32_BIOS", "SerialNumber");

        if (components.Count < 3)
            throw new InvalidOperationException(
                "Windows no pudo obtener al menos tres identificadores de hardware válidos. " +
                "Ejecute RockolaNeon con permisos de administrador y vuelva a intentarlo.");

        return new HardwareFingerprintSet(2, components);
    }

    public static string GetComputerName()
    {
        var machineName = Normalize(Environment.MachineName);
        if (machineName.StartsWith("ROCKONOLA-", StringComparison.OrdinalIgnoreCase))
            machineName = machineName["ROCKONOLA-".Length..];
        return $"Rockonola-{machineName}";
    }

    public static string Serialize(HardwareFingerprintSet fingerprint)
        => System.Text.Json.JsonSerializer.Serialize(fingerprint, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase,
            WriteIndented = true
        });

    private static string ReadMachineGuid()
    {
        using var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
        var value = Convert.ToString(key?.GetValue("MachineGuid"), System.Globalization.CultureInfo.InvariantCulture);
        return HashComponent("machineGuid", value);
    }

    private static void AddWmiComponent(
        IDictionary<string, string> components, string key, string query, string property)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            using var results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    var value = Convert.ToString(item[property], System.Globalization.CultureInfo.InvariantCulture);
                    var hash = HashComponent(key, value);
                    if (!string.IsNullOrEmpty(hash))
                        components[key] = hash;
                    return;
                }
            }
        }
        catch (ManagementException)
        {
            // Some virtual machines and firmware implementations do not expose every WMI field.
        }
        catch (UnauthorizedAccessException)
        {
            // The caller reports a clear error if fewer than three usable identifiers remain.
        }
    }

    private static string HashComponent(string component, string? value)
    {
        var normalized = Normalize(value);
        if (string.IsNullOrWhiteSpace(normalized)
            || PlaceholderValues.Any(x => normalized.Equals(Normalize(x), StringComparison.OrdinalIgnoreCase)))
            return string.Empty;

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"RockolaNeon|v2|{component}|{normalized}"));
        return Convert.ToHexString(bytes);
    }

    private static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : string.Join(' ', value.Trim().Normalize(NormalizationForm.FormKC)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
