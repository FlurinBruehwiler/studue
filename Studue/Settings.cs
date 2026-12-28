namespace Studue;

public class Settings
{
    public string DbFile { get; set; } = null!;
    public string FrontendUrl { get; set; } = null!;
    public string MailgunApiKey { get; set; } = null!;
    public string DatabaseBackupDir { get; set; } = null!;

    // both set: every nightly backup is also uploaded to this Proton Drive folder, see docs/offsite-backups.md
    public string? ProtonDriveCli { get; set; }
    public string? ProtonDriveFolder { get; set; }
}