using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Dayweft;

/// The driver owns a disposable history across launches. Keep the process
/// handle open so a reused PID cannot become a new source of observations.
internal sealed class TestProfile : IDisposable
{
    private readonly Process driver;
    public Guid Id { get; }
    public string Directory => Path.Combine(Path.GetTempPath(), "Dayweft-DesktopTests", Id.ToString("D"));
    public int? ActiveDriverId => driver.HasExited ? null : driver.Id;

    private TestProfile(Guid id, Process driver)
    {
        Id = id;
        this.driver = driver;
    }

    public static TestProfile? Open(string[] args)
    {
        if (args is not ["--desktop-test", var identifier, var pidText]
            || identifier.Length != 36 || !Guid.TryParseExact(identifier, "D", out var id) || id == Guid.Empty
            || !int.TryParse(pidText, NumberStyles.None, CultureInfo.InvariantCulture, out int pid)
            || pid <= 0 || pid == Environment.ProcessId) return null;

        Process? candidate = null;
        try
        {
            candidate = Process.GetProcessById(pid);
            _ = candidate.SafeHandle;
            using var self = Process.GetCurrentProcess();
            if (candidate.HasExited || candidate.SessionId != self.SessionId ||
                !string.Equals(candidate.ProcessName, "DesktopTests", StringComparison.OrdinalIgnoreCase))
                return null;

            var profile = new TestProfile(id, candidate);
            candidate = null;
            return profile;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return null;
        }
        finally { candidate?.Dispose(); }
    }

    public void Dispose() => driver.Dispose();
}
