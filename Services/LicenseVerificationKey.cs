using System.Reflection;
using System.Text;

namespace RockolaNeon.Services;

public static class LicenseVerificationKey
{
    private const string ResourceName = "RockolaNeon.LicenseVerificationPublicKey.pem";

    public static string LoadPem()
    {
        using var stream = typeof(LicenseVerificationKey).Assembly
            .GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                "No se encontró la clave pública oficial integrada en RockolaNeon.");

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var pem = reader.ReadToEnd();
        if (!pem.Contains("BEGIN PUBLIC KEY", StringComparison.Ordinal)
            || !pem.Contains("END PUBLIC KEY", StringComparison.Ordinal))
            throw new InvalidOperationException("La clave pública integrada no tiene formato PEM válido.");

        return pem;
    }
}
