# Offsite backups

Every night at 04:00 (Zurich time) Studue backs up its database on the server and, once this
is set up, uploads that backup to Proton Drive with
[Proton's official CLI](https://proton.me/support/drive-cli). If either step fails, an
incident is created, which shows up on `/admin/incidents` and is sent by email.

Nothing is ever deleted from Proton Drive, so clear out old backups there now and then.

## Setup

The login stored on the server gives access to the whole Proton account it belongs to. An
account used only for these backups keeps your own files out of reach if the server is ever
broken into.

These steps assume a Debian or Ubuntu server and that the `studue` service runs as the user
`studue`. Check that first; if it prints another user, do steps 2 to 4 as that user:

```bash
systemctl show studue -p User
```

### 1. Install the tools

```bash
sudo apt install pass gnupg curl
```

### 2. Download the CLI

As the `studue` user. This is the x64 build of version 0.9.0; other builds, newer versions and
the checksums are on [Proton's download page](https://proton.me/download/drive/cli/index.html).

```bash
mkdir -p ~/bin
curl -fL -o ~/bin/proton-drive https://proton.me/download/drive/cli/0.9.0/linux-x64/proton-drive
echo "3533025ba69ae112b64e3e01fbcc1ad0688136a4043f6cf6a72886967d85fdcd9ec235479c2e113171614be5225bfba93427509a05ca5aa6071d924fa7e91ca8  $HOME/bin/proton-drive" | sha512sum -c
chmod +x ~/bin/proton-drive
```

Only continue if the checksum line says `OK`.

### 3. Create the store for the login

The key has no passphrase, because nobody is there to type one at night. Anyone who can read
the `studue` user's files can therefore use the login.

```bash
gpg --batch --passphrase '' --quick-generate-key studue-backup default default never
pass init studue-backup
```

### 4. Sign in and create the folder

Open the link that `auth login` prints on any device, and leave the terminal open until it
says it is done.

```bash
export PROTON_DRIVE_CREDENTIALS_STORE=pass
~/bin/proton-drive auth login
~/bin/proton-drive filesystem create-folder /my-files studue-backups
~/bin/proton-drive filesystem list /my-files
```

### 5. Turn it on

```bash
sudo systemctl edit studue
```

Add this, with the path that `echo ~studue/bin/proton-drive` prints:

```ini
[Service]
Environment=Studue__ProtonDriveCli=/home/studue/bin/proton-drive
Environment=Studue__ProtonDriveFolder=/my-files/studue-backups
```

```bash
sudo systemctl restart studue
```

### 6. Test it

Open `/admin/backups` and press "Upload" next to a backup. It should then say "Uploaded": the page
asks Proton Drive which backups are really there each time it is opened. A failure here is only shown on the page; incidents are for the
nightly backup.

## When it fails

- **"You need to login first"**: the CLI lost its login. Repeat `auth login` from step 4.
- **Errors after a Proton change**: Proton has announced an encryption change that older
  versions will not support. Repeat step 2 with the newest version and its checksum.
- **`Illegal instruction`**: the server's CPU lacks AVX2, which the normal x64 build needs.

## Restoring

Download the backup from Proton Drive, upload it on `/admin/backups` and restore it from the
list.
