using RockolaNeon.Services;

namespace RockolaNeon;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => Report(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                Report(ex);
        };

        if (args.Any(argument => string.Equals(
            argument, "--provision-license-state", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                LicenseRuntimeService.ProvisionMachineStoreForCurrentUser(args.Length > 1 ? args[1] : null);
                Environment.ExitCode = 0;
            }
            catch (Exception ex)
            {
                Environment.ExitCode = 1;
                Report(ex);
            }
            return;
        }

        try
        {
            LicenseRuntimeService.EnsureProvisioned();
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            Report(ex);
        }
    }

    static void Report(Exception ex)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "rockola-error.log");
            File.WriteAllText(path, ex.ToString());
        }
        catch
        {
            // Ignore logging failures.
        }

        try
        {
            MessageBox.Show(ex.Message, "RockolaNeon", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch
        {
            // The UI may already be tearing down.
        }
    }
}
