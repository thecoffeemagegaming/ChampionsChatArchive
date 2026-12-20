# Champion Companion

<img src="src/HeroChat.png" width="100" alt="Masked chat bubble">

A Windows desktop viewer for Champions Online conversations. Read a finished demo, paste a chat history, or open a text log. Filter channels and accounts, clean up out-of-character dialogue and join consecutive lines before exporting TXT or HTML.

[Download the latest release](https://github.com/thecoffeemagegaming/ChampionsChatArchive/releases/latest) · [Quick start](QuickStart.txt)

### Demo player and character gallery

Open Demo player from the dashboard or chat editor. Choose a trusted local recording in the default Steam demos folder. Play renders a silent sequence of JPEGs with a temporary copy of the game client. A rolling buffer supports seeking and playback rates from 0.25× to 4×. Double-click for a picture-only view. Rendering needs about 10 GB free on the temporary drive. Run them only when the game is not being patched. A game window may briefly appear on startup. Playback depends on the installed game build and graphics drivers.

Read demo chat opens the selected recording in the editor. Back to chats preserves the previous preview. Camera controls apply on the next run. Saved JPEGs go into each character's Screenshots subfolder. No recordings, game assets or saved images are included in the package.

### Dashboard

Choose **Download** in the editor to save your filtered transcript. Select a character or type a new one, then give the chat a title. The dashboard groups conversations by character and lets you search, reopen and rename them. Download saves all visible speakers. Only the speaker filter limits who appears.

On first launch, choose an existing local folder or create a new one. The app remembers your selection for your Windows account. **Change folder** switches libraries without moving files. Use a dedicated folder because the dashboard lists text logs from its immediate subfolders. A cloud-synced folder may sync your logs. The default location is `%LOCALAPPDATA%\Champions Chat Archive\Logs\<Character>\<Title>.txt`. They stay separate from the installation directory and GitHub. Use **Open Logs folder** to back them up.

### Using the app

Install with ChampionCompanion-Setup.exe or extract the portable ZIP. The Windows binaries are unsigned. The app looks for demos in the default Steam location. Use Open demo for other locations. Record in the game with /demo_record Name and finish with /demo_record_stop.

The archive opens demos read-only. Chats stay on your computer. Recordings may include private tells. Review the preview before sharing an export.

### Updates

The app contacts GitHub at startup and when you click Check updates. GitHub sees normal request metadata including the client IP and app version. The app sends no conversation contents. A newer stable release lights up the update button. Downloads require your approval. The app checks the installer against the SHA-256 digest from the GitHub API before saving. This integrity check is not a publisher signature. Close the app before running the installer. Offline use is supported.

### Build and release

Use Windows with PowerShell 7, .NET Framework 4.8, Windows Installer and makecab. From the repository root run **pwsh -File Build.ps1**. The script compiles the app, runs synthetic tests and packages the installer and portable ZIP in out/.

For each release, increase Version in Version.psd1 and generate a fresh ProductCode with **[guid]::NewGuid().ToString("B")**. Keep the MSI UpgradeCode stable. Commit and push changes to main, then run **pwsh -File Publish.ps1** with GitHub CLI authenticated as a maintainer. The script builds and publishes a stable release for that commit. Only published stable releases with a vX.Y.Z tag and ChampionCompanion-Setup.exe trigger the updater.

Keep personal logs, demos, credentials and test exports out of commits.
