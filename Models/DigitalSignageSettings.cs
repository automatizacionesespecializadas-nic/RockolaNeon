namespace RockolaNeon.Models;

sealed record DigitalSignageSettings(
    bool Enabled,
    string ContentFolder,
    int RotationSeconds,
    bool RandomOrder)
{
    public static DigitalSignageSettings Default => new(
        false,
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeon", "ContenidoTV"),
        15,
        false);
}