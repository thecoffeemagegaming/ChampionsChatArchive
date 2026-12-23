# Champion Companion

<img src="src/HeroChat.png" width="100" alt="Masked chat bubble">

A Windows desktop viewer for Champions Online conversations. Read a finished demo, paste a chat history, or open a text log. Filter channels and accounts, clean up out-of-character dialogue and join consecutive lines before exporting TXT or HTML.

[Download the latest release](https://github.com/thecoffeemagegaming/ChampionsChatArchive/releases/latest) · [Quick start](QuickStart.txt)

### Demo player and character gallery

Open **Demo player** and select a trusted recording. Play starts Live camera. Use F2 for the free camera, Disable sound for silent playback, or Pop out and F11 for full screen. Timeline offers buffered frames and precise jumps. Playback uses a temporary copy of the installed client and depends on your game build and graphics drivers. Allow about 10 GB of temporary space and avoid playback during game patches.

**Read demo chat** opens the recording in Chat Recorder. Use the character and photo title fields to save screenshots locally. No game assets, recordings or personal screenshots are bundled. Champion Companion is an unofficial fan project. Check the applicable game terms before use.

### Dashboard

Choose **Download** in Chat Recorder to save your filtered transcript. Select a character or type a new one, then give the chat a title. The dashboard groups conversations by character and lets you search, reopen and rename them. Download saves all visible speakers. Only the speaker filter limits who appears.

On first launch, choose an existing local folder or create a new one. The app remembers your selection for your Windows account. **Change folder** switches libraries without moving files. Use a dedicated folder because the dashboard lists text logs from its immediate subfolders. A cloud-synced folder may sync your logs. The default location is `%LOCALAPPDATA%\Champions Chat Archive\Logs\<Character>\<Title>.txt`. They stay separate from the installation directory and GitHub. Use **Open Logs folder** to back them up.

### Using the app

Install with ChampionCompanion-Setup.exe or extract the portable ZIP. The Windows binaries are unsigned. The app looks for demos in the default Steam location. Use Open > Read chat from demo for other locations. Record in the game with /demo_record Name and finish with /demo_record_stop.

The archive opens demos read-only. Chats stay on your computer. Recordings may include private tells. Review the preview before sharing an export.

### Updates

The app contacts GitHub at startup and when you click Updates. GitHub sees normal request metadata including the client IP and app version. The app sends no conversation contents. A newer stable release lights up the update button. Downloads require your approval. The app checks the installer against the SHA-256 digest from the GitHub API before saving. This integrity check is not a publisher signature. Close the app before running the installer. Offline use is supported.

### Build and release

Use Windows with PowerShell 7, .NET Framework 4.8, Windows Installer and makecab. From the repository root run **pwsh -File Build.ps1**. The script compiles the app, runs synthetic tests and packages the installer and portable ZIP in out/.

For each release, increase Version in Version.psd1 and generate a fresh ProductCode with **[guid]::NewGuid().ToString("B")**. Keep the MSI UpgradeCode stable. Commit and push changes to main, then run **pwsh -File Publish.ps1** with GitHub CLI authenticated as a maintainer. The script builds and publishes a stable release for that commit. Only published stable releases with a vX.Y.Z tag and ChampionCompanion-Setup.exe trigger the updater.

Keep personal logs, demos, credentials and test exports out of commits.
