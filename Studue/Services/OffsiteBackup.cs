using System.ComponentModel;
using System.Diagnostics;

namespace Studue.Services;

// Copies backups to Proton Drive through Proton's official CLI, which is signed in once by hand
// on the server (docs/offsite-backups.md).
public static class OffsiteBackup
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    // the CLI refreshes and stores its session on use, so two runs at once could invalidate each other's
    private static readonly SemaphoreSlim OneAtATime = new(1);

    public static bool IsConfigured(Settings settings) =>
        !string.IsNullOrEmpty(settings.ProtonDriveCli) && !string.IsNullOrEmpty(settings.ProtonDriveFolder);

    public static async Task Upload(Settings settings, string backupPath, CancellationToken cancellationToken = default)
    {
        await OneAtATime.WaitAsync(cancellationToken);
        try
        {
            await RunUpload(settings, backupPath, cancellationToken);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    private static async Task RunUpload(Settings settings, string backupPath, CancellationToken cancellationToken)
    {
        // --json also turns off the CLI's interactive prompts
        var startInfo = new ProcessStartInfo(
            settings.ProtonDriveCli!,
            ["filesystem", "upload", "--json", backupPath, settings.ProtonDriveFolder!]
        )
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        // the default store needs a desktop keyring
        startInfo.Environment["PROTON_DRIVE_CREDENTIALS_STORE"] = "pass";

        Process process;
        try
        {
            process = Process.Start(startInfo)!;
        }
        catch (Win32Exception e)
        {
            throw new InvalidOperationException($"Could not start the Proton Drive CLI: {e.Message}", e);
        }

        using (process)
        {
            process.StandardInput.Close();

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);

            string[] output;
            try
            {
                output = await Task.WhenAll(
                    process.StandardError.ReadToEndAsync(timeout.Token),
                    process.StandardOutput.ReadToEndAsync(timeout.Token)
                );
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException($"The Proton Drive upload took longer than {Timeout.TotalMinutes} minutes");
            }

            if (process.ExitCode != 0)
            {
                var message = string.Join(" ", output.Select(x => x.Trim()).Where(x => x != ""));
                throw new InvalidOperationException($"Proton Drive upload failed (exit code {process.ExitCode}): {message}");
            }
        }
    }
}
