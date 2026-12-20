using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace RockolaNeon.Services;

public enum LicenseRuntimeState
{
    Trial,
    Active,
    Grace,
    NotYetValid,
    Expired,
    ClockRollback,
    Invalid
}

public sealed record LicenseRuntimeSnapshot(
    LicenseRuntimeState State,
    string Label,
    string Message,
    bool AllowsPlayback,
    TimeSpan Remaining,
    string? LicenseType);

public static class LicenseRuntimeService
{
    private const string RegistryPath = @"SOFTWARE\RockolaNeon\Licensing";
    private const string StateValueName = "ProtectedState";
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("RockolaNeon|MachineLicenseState|v1");
    private static readonly object Sync = new();
    private static LicenseRuntimeSnapshot? _cached;
    private static DateTimeOffset _cachedAtUtc = DateTimeOffset.MinValue;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FingerprintCacheDuration = TimeSpan.FromMinutes(10);
    private static ClientHardwareFingerprint? _cachedFingerprint;
    private static DateTimeOffset _fingerprintCachedAtUtc = DateTimeOffset.MinValue;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    private sealed record MachineLicenseState(
        int Version,
        long Revision,
        DateTimeOffset FirstRunUtc,
        DateTimeOffset LastSeenUtc,
        string? LicenseEnvelopeJson);

    public static void EnsureProvisioned()
    {
        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using (var existing = baseKey.OpenSubKey(RegistryPath, writable: false))
        {
            if (existing is not null)
            {
                if (existing.GetValue(StateValueName) is not byte[])
                    throw new InvalidOperationException(
                        "El registro de protección de licencia existe, pero su estado está incompleto. Se bloqueó el inicio para evitar reiniciar la prueba.");
                return;
            }
        }

        if (File.Exists(GetMirrorPath()))
            throw new InvalidOperationException(
                "Se encontró una copia secundaria de licenciamiento, pero falta el registro protegido de Windows. No se reiniciará la prueba.");

        using var requestingIdentity = WindowsIdentity.GetCurrent();
        var requestingSid = requestingIdentity.User
            ?? throw new InvalidOperationException("Windows no devolvió el SID de la cuenta que ejecuta RockolaNeon.");
        var executable = Environment.ProcessPath
            ?? throw new InvalidOperationException("No se pudo localizar el ejecutable para inicializar la protección de licencia.");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = true,
            Verb = "runas",
            Arguments = $"--provision-license-state {requestingSid.Value}"
        };

        try
        {
            using var process = Process.Start(start)
                ?? throw new InvalidOperationException("No se pudo iniciar la inicialización protegida.");
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new InvalidOperationException("La inicialización protegida de licencia no terminó correctamente.");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new InvalidOperationException(
                "Se canceló el permiso de administrador. RockolaNeon necesita inicializar una sola vez su protección de licencia para comenzar la prueba de 72 horas.", ex);
        }

        using var verified = baseKey.OpenSubKey(RegistryPath, writable: false);
        if (verified?.GetValue(StateValueName) is not byte[])
            throw new InvalidOperationException("No se pudo confirmar el registro protegido de licencia.");
    }

    public static void ProvisionMachineStoreForCurrentUser(string? requestingUserSid = null)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var userSid = identity.User
            ?? throw new InvalidOperationException("Windows no devolvió el identificador de la cuenta actual.");

        var principal = new WindowsPrincipal(identity);
        if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            throw new UnauthorizedAccessException("La inicialización del registro HKLM requiere una cuenta administradora.");

        if (File.Exists(GetMirrorPath()))
            throw new InvalidOperationException(
                "Ya existe una copia local de licenciamiento. No se creará un estado nuevo porque podría reiniciar una prueba anterior.");

        var security = new RegistrySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        AddFullControl(security, new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null));
        AddFullControl(security, new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        AddFullControl(security, userSid);
        if (!string.IsNullOrWhiteSpace(requestingUserSid))
        {
            var requestingSid = new SecurityIdentifier(requestingUserSid);
            if (!requestingSid.Equals(userSid))
                AddFullControl(security, requestingSid);
        }

        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = baseKey.CreateSubKey(
            RegistryPath,
            RegistryKeyPermissionCheck.ReadWriteSubTree,
            RegistryOptions.None,
            security);

        if (key is null)
            throw new InvalidOperationException("Windows no permitió crear el registro protegido de licencia.");

        if (key.GetValue(StateValueName) is byte[])
            return;

        var now = DateTimeOffset.UtcNow;
        var initial = new MachineLicenseState(1, 1, now, now, null);
        WriteProtectedState(key, initial);
        key.SetValue("ProvisionedAtUtc", now.ToString("O"), RegistryValueKind.String);
        key.Flush();
    }

    public static LicenseRuntimeSnapshot GetSnapshot(bool forceRefresh = false)
    {
        lock (Sync)
        {
            var now = DateTimeOffset.UtcNow;
            if (!forceRefresh && _cached is not null && now - _cachedAtUtc < CacheDuration)
                return _cached;

            try
            {
                var state = LoadAndAdvanceClock();
                _cached = Evaluate(state, DateTimeOffset.Now);
            }
            catch (LicenseClockRollbackException ex)
            {
                _cached = new LicenseRuntimeSnapshot(
                    LicenseRuntimeState.ClockRollback,
                    "REVISAR RELOJ DEL EQUIPO",
                    ex.Message,
                    false,
                    TimeSpan.Zero,
                    null);
            }
            catch (Exception ex)
            {
                _cached = new LicenseRuntimeSnapshot(
                    LicenseRuntimeState.Invalid,
                    "LICENCIAMIENTO NO DISPONIBLE",
                    ex.Message,
                    false,
                    TimeSpan.Zero,
                    null);
            }

            _cachedAtUtc = now;
            return _cached;
        }
    }

    public static LicenseRuntimeSnapshot ImportLicense(string envelopeJson)
    {
        if (string.IsNullOrWhiteSpace(envelopeJson))
            throw new ArgumentException("Selecciona un archivo JSON de licencia.", nameof(envelopeJson));

        lock (Sync)
        {
            var state = LoadAndAdvanceClock();
            var currentFingerprint = GetCurrentFingerprint(force: true);
            var validation = LicenseContractValidator.Validate(
                envelopeJson,
                currentFingerprint,
                LicenseVerificationKey.LoadPem(),
                DateTimeOffset.Now);

            if (validation.State is ClientLicenseState.Invalid
                or ClientLicenseState.HardwareMismatch
                or ClientLicenseState.Expired)
                throw new InvalidDataException(validation.Message);

            var updated = state with
            {
                Revision = checked(state.Revision + 1),
                LastSeenUtc = DateTimeOffset.UtcNow,
                LicenseEnvelopeJson = envelopeJson
            };
            SaveState(updated);
            _cached = Evaluate(updated, DateTimeOffset.Now);
            _cachedAtUtc = DateTimeOffset.UtcNow;
            return _cached;
        }
    }

    public static bool IsPlaybackAllowed => GetSnapshot().AllowsPlayback;

    private static LicenseRuntimeSnapshot Evaluate(MachineLicenseState state, DateTimeOffset nowLocal)
    {
        if (string.IsNullOrWhiteSpace(state.LicenseEnvelopeJson))
        {
            var trial = LicenseTrialPolicy.Evaluate(state.FirstRunUtc, state.LastSeenUtc, DateTimeOffset.UtcNow);
            return trial.State switch
            {
                TrialState.Active => new LicenseRuntimeSnapshot(
                    LicenseRuntimeState.Trial,
                    "VERSIÓN DE PRUEBA",
                    $"Prueba activa · quedan {FormatRemaining(trial.Remaining)}.",
                    true,
                    trial.Remaining,
                    null),
                TrialState.ClockRollback => new LicenseRuntimeSnapshot(
                    LicenseRuntimeState.ClockRollback,
                    "REVISAR RELOJ DEL EQUIPO",
                    "Se detectó que el reloj retrocedió. La reproducción queda bloqueada hasta corregir la fecha y hora.",
                    false,
                    TimeSpan.Zero,
                    null),
                _ => new LicenseRuntimeSnapshot(
                    LicenseRuntimeState.Expired,
                    "PRUEBA FINALIZADA",
                    "La prueba de 72 horas terminó. Importa una licencia para reactivar la reproducción.",
                    false,
                    TimeSpan.Zero,
                    null)
            };
        }

        var validation = LicenseContractValidator.Validate(
            state.LicenseEnvelopeJson,
            GetCurrentFingerprint(),
            LicenseVerificationKey.LoadPem(),
            nowLocal);

        return validation.State switch
        {
            ClientLicenseState.Active => new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Active,
                string.Equals(validation.Payload?.Type, "PERMANENT", StringComparison.OrdinalIgnoreCase)
                    ? "LICENCIA PERMANENTE"
                    : "LICENCIA ACTIVA",
                validation.Message,
                true,
                TimeSpan.Zero,
                validation.Payload?.Type),
            ClientLicenseState.Grace => new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Grace,
                "PERÍODO DE GRACIA",
                validation.Message,
                true,
                TimeSpan.Zero,
                validation.Payload?.Type),
            ClientLicenseState.NotYetValid => EvaluateFutureLicenseDuringTrial(state, validation),
            ClientLicenseState.Expired => new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Expired,
                "LICENCIA VENCIDA",
                validation.Message,
                false,
                TimeSpan.Zero,
                validation.Payload?.Type),
            ClientLicenseState.HardwareMismatch => new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Invalid,
                "EQUIPO NO COINCIDE",
                validation.Message,
                false,
                TimeSpan.Zero,
                validation.Payload?.Type),
            _ => new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Invalid,
                "LICENCIA NO VÁLIDA",
                validation.Message,
                false,
                TimeSpan.Zero,
                validation.Payload?.Type)
        };
    }

    private static LicenseRuntimeSnapshot EvaluateFutureLicenseDuringTrial(
        MachineLicenseState state,
        ClientLicenseValidation validation)
    {
        var trial = LicenseTrialPolicy.Evaluate(
            state.FirstRunUtc, state.LastSeenUtc, DateTimeOffset.UtcNow);
        if (trial.State == TrialState.Active)
            return new LicenseRuntimeSnapshot(
                LicenseRuntimeState.Trial,
                "VERSIÓN DE PRUEBA",
                $"La licencia comienza en su fecha programada. {validation.Message} Prueba disponible: {FormatRemaining(trial.Remaining)}.",
                true,
                trial.Remaining,
                validation.Payload?.Type);

        return new LicenseRuntimeSnapshot(
            LicenseRuntimeState.NotYetValid,
            "LICENCIA AÚN NO VIGENTE",
            validation.Message,
            false,
            TimeSpan.Zero,
            validation.Payload?.Type);
    }

    private static ClientHardwareFingerprint GetCurrentFingerprint(bool force = false)
    {
        var now = DateTimeOffset.UtcNow;
        if (!force && _cachedFingerprint is not null &&
            now - _fingerprintCachedAtUtc < FingerprintCacheDuration)
            return _cachedFingerprint;

        var fingerprint = HardwareFingerprintService.Create();
        var current = new ClientHardwareFingerprint(fingerprint.Version, fingerprint.Components);
        _cachedFingerprint = current;
        _fingerprintCachedAtUtc = now;
        return current;
    }

    private static MachineLicenseState LoadAndAdvanceClock()
    {
        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = baseKey.OpenSubKey(RegistryPath, writable: true)
            ?? throw new InvalidOperationException("No se encontró el registro protegido de licenciamiento.");
        var state = ReadProtectedState(key);
        if (state.Version != 1 || state.Revision < 1 ||
            state.FirstRunUtc == default || state.LastSeenUtc == default)
            throw new InvalidDataException("El estado protegido de licenciamiento no cumple su versión o integridad.");

        var mirror = ReadMirror();

        if (mirror is not null)
        {
            if (mirror.Version != state.Version || mirror.FirstRunUtc != state.FirstRunUtc)
                throw new InvalidOperationException("La copia secundaria no coincide con la versión o el primer inicio protegido.");

            if (mirror.Revision > state.Revision)
                throw new LicenseClockRollbackException(
                    "La copia secundaria contiene una revisión más reciente que el registro protegido. Se detectó restauración o manipulación del estado local.");

            if (mirror.Revision == state.Revision && !Equivalent(mirror, state))
                throw new InvalidOperationException("El registro y la copia secundaria de licenciamiento no coinciden.");

            if (state.Revision - mirror.Revision > 1)
                throw new InvalidOperationException("La secuencia de revisiones de licenciamiento presenta un salto inesperado.");
        }

        var now = DateTimeOffset.UtcNow;
        if (now < state.LastSeenUtc.AddMinutes(-2))
            throw new LicenseClockRollbackException(
                $"La última hora protegida fue {state.LastSeenUtc.ToLocalTime():dd/MM/yyyy HH:mm:ss}. Corrige el reloj de Windows; no se reiniciará el período de prueba.");

        if (mirror is null || mirror.Revision < state.Revision)
            WriteMirror(state);

        if (now > state.LastSeenUtc.AddMinutes(1))
        {
            state = state with
            {
                Revision = checked(state.Revision + 1),
                LastSeenUtc = now
            };
            SaveState(state);
        }

        return state;
    }

    private static MachineLicenseState ReadProtectedState(RegistryKey key)
    {
        if (key.GetValue(StateValueName) is not byte[] protectedBytes)
            throw new InvalidOperationException("No existe el estado protegido de licenciamiento.");

        byte[]? plainBytes = null;
        try
        {
            plainBytes = ProtectedData.Unprotect(
                protectedBytes,
                Entropy,
                DataProtectionScope.LocalMachine);
            return JsonSerializer.Deserialize<MachineLicenseState>(plainBytes, JsonOptions)
                ?? throw new InvalidDataException("El estado protegido de licenciamiento está vacío.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (plainBytes is not null)
                CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    private static void SaveState(MachineLicenseState state)
    {
        using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using var key = baseKey.OpenSubKey(RegistryPath, writable: true)
            ?? throw new InvalidOperationException("No se puede escribir el registro protegido de licenciamiento.");

        var previous = ReadProtectedState(key);
        WriteProtectedState(key, state);
        key.Flush();
        try
        {
            WriteMirror(state);
        }
        catch
        {
            // Si la copia secundaria falla, revertir el registro primario para no informar
            // una importación exitosa cuando ambas copias no quedaron sincronizadas.
            WriteProtectedState(key, previous);
            key.Flush();
            throw;
        }
    }

    private static void WriteProtectedState(RegistryKey key, MachineLicenseState state)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions);
        byte[]? protectedBytes = null;
        try
        {
            protectedBytes = ProtectedData.Protect(
                plain,
                Entropy,
                DataProtectionScope.LocalMachine);
            key.SetValue(StateValueName, protectedBytes, RegistryValueKind.Binary);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            if (protectedBytes is not null)
                CryptographicOperations.ZeroMemory(protectedBytes);
        }
    }

    private static void AddFullControl(RegistrySecurity security, SecurityIdentifier sid)
    {
        security.AddAccessRule(new RegistryAccessRule(
            sid,
            RegistryRights.FullControl,
            InheritanceFlags.None,
            PropagationFlags.None,
            AccessControlType.Allow));
    }

    private static string GetMirrorPath()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RockolaNeon");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "license-state.db");
    }

    private static MachineLicenseState? ReadMirror()
    {
        var path = GetMirrorPath();
        if (!File.Exists(path))
            return null;

        using var connection = OpenMirror(path);
        using (var create = connection.CreateCommand())
        {
            create.CommandText = """
                CREATE TABLE IF NOT EXISTS LicenseState (
                    Id INTEGER PRIMARY KEY CHECK (Id = 1),
                    Version INTEGER NOT NULL,
                    Revision INTEGER NOT NULL,
                    FirstRunUtc TEXT NOT NULL,
                    LastSeenUtc TEXT NOT NULL,
                    LicenseEnvelopeJson TEXT NULL
                );
                """;
            create.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Version, Revision, FirstRunUtc, LastSeenUtc, LicenseEnvelopeJson
            FROM LicenseState WHERE Id = 1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("La copia secundaria de licenciamiento existe, pero está vacía.");
        return new MachineLicenseState(
            reader.GetInt32(0),
            reader.GetInt64(1),
            DateTimeOffset.Parse(reader.GetString(2), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None),
            DateTimeOffset.Parse(reader.GetString(3), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None),
            reader.IsDBNull(4) ? null : reader.GetString(4));
    }

    private static void WriteMirror(MachineLicenseState state)
    {
        var path = GetMirrorPath();
        using var connection = OpenMirror(path);
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS LicenseState (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                Version INTEGER NOT NULL,
                Revision INTEGER NOT NULL,
                FirstRunUtc TEXT NOT NULL,
                LastSeenUtc TEXT NOT NULL,
                LicenseEnvelopeJson TEXT NULL
            );
            INSERT INTO LicenseState
                (Id, Version, Revision, FirstRunUtc, LastSeenUtc, LicenseEnvelopeJson)
            VALUES
                (1, $version, $revision, $first, $last, $license)
            ON CONFLICT(Id) DO UPDATE SET
                Version = excluded.Version,
                Revision = excluded.Revision,
                FirstRunUtc = excluded.FirstRunUtc,
                LastSeenUtc = excluded.LastSeenUtc,
                LicenseEnvelopeJson = excluded.LicenseEnvelopeJson;
            """;
        command.Parameters.AddWithValue("$version", state.Version);
        command.Parameters.AddWithValue("$revision", state.Revision);
        command.Parameters.AddWithValue("$first", state.FirstRunUtc.ToString("O"));
        command.Parameters.AddWithValue("$last", state.LastSeenUtc.ToString("O"));
        command.Parameters.AddWithValue("$license", (object?)state.LicenseEnvelopeJson ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private static SqliteConnection OpenMirror(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString());
        connection.Open();
        return connection;
    }

    private static bool Equivalent(MachineLicenseState left, MachineLicenseState right)
        => left.Version == right.Version
            && left.Revision == right.Revision
            && left.FirstRunUtc == right.FirstRunUtc
            && left.LastSeenUtc == right.LastSeenUtc
            && string.Equals(left.LicenseEnvelopeJson, right.LicenseEnvelopeJson, StringComparison.Ordinal);

    private static string FormatRemaining(TimeSpan remaining)
    {
        var hours = (int)Math.Floor(remaining.TotalHours);
        var minutes = remaining.Minutes;
        return $"{hours} h {minutes:D2} min";
    }

    private sealed class LicenseClockRollbackException(string message) : InvalidOperationException(message) { }
}
