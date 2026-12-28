using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace Studue.Services;

// Copies backups to Proton Drive through Proton's official CLI, which is signed in once by hand
// on the server (docs/offsite-backups.md).
public static class OffsiteBackup
{
    // the CLI refreshes and stores its session on use, so two runs at once could invalidate each other's
    private static readonly SemaphoreSlim OneAtATime = new(1);

    public static bool IsConfigured(Settings settings) =>
        !string.IsNullOrEmpty(settings.ProtonDriveCli) && !string.IsNullOrEmpty(settings.ProtonDriveFolder);

    public static Task Upload(Settings settings, string backupPath, CancellationToken cancellationToken = default) =>
        Run(settings, ["upload", "--json", backupPath, settings.ProtonDriveFolder!], TimeSpan.FromMinutes(10), cancellationToken);

    // the names of the files in the Proton Drive folder right now
    public static async Task<HashSet<string>> ListUploaded(Settings settings)
    {
        var json = await Run(settings, ["list", "--json", settings.ProtonDriveFolder!], TimeSpan.FromMinutes(1));

        using var document = JsonDocument.Parse(json);
        var names = new HashSet<string>();
        foreach (var node in document.RootElement.EnumerateArray())
        {
            // "ok" is false for a name that could not be decrypted
            var name = node.GetProperty("name");
            if (name.GetProperty("ok").GetBoolean())
                names.Add(name.GetProperty("value").GetString()!);
        }

        return names;
    }

    private static async Task<string> Run(Settings settings, string[] arguments, TimeSpan timeLimit, CancellationToken cancellationToken = default)
    {
        await OneAtATime.WaitAsync(cancellationToken);
        try
        {
            return await RunCli(settings, arguments, timeLimit, cancellationToken);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    private static async Task<string> RunCli(Settings settings, string[] arguments, TimeSpan timeLimit, CancellationToken cancellationToken)
    {
        // --json also turns off the CLI's interactive prompts
        var startInfo = new ProcessStartInfo(settings.ProtonDriveCli!, ["filesystem", .. arguments])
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
            timeout.CancelAfter(timeLimit);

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
                throw new TimeoutException($"Proton Drive {arguments[0]} took longer than {timeLimit.TotalMinutes} min");
            }

            if (process.ExitCode != 0)
            {
                var message = string.Join(" ", output.Select(x => x.Trim()).Where(x => x != ""));
                throw new InvalidOperationException($"Proton Drive {arguments[0]} failed (exit code {process.ExitCode}): {message}");
            }

            return output[1];
        }
    }
}
