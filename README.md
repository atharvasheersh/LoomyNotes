# LoomyNotes

LoomyNotes is a Windows sidebar for daily priorities, quick notes, and sketches. It gives each day **three priority slots** for what matters most and **four regular slots** for smaller tasks and ideas. The layout adapts Jake Knapp and John Zeratsky’s daily Highlight idea from *Make Time*.

## Download

Download the Windows x64 MSI and run it. Setup shows the MIT license, lets you choose an installation folder, and adds a Start menu shortcut. The installer includes the .NET runtime. [Download LoomyNotes for Windows](https://github.com/atharvasheersh/LoomyNotes/releases/download/v1.0.1/LoomyNotes-1.0.1-win-x64.msi)

[Release notes and all downloads](https://github.com/atharvasheersh/LoomyNotes/releases) · [Changelog](CHANGELOG.md)

[LoomyNotes on SourceForge](https://sourceforge.net/projects/loomynotes/)

## Daily workflow

1. Press **Alt + Space** to show or hide the sidebar. If the shortcut is already in use, LoomyNotes tries **Ctrl + Alt + L**. Open **?** to see the active shortcut and the quick guide.
2. Click a tile to open its editor or hover over a filled tile for a preview. The top three slots are high priority. Scroll over the rail to glide between notes, one per notch.
3. Use **Attach image** to select a file, **Paste image** or **Ctrl+V** to use the clipboard, or **Draw → Use drawing** to attach a sketch. A note can contain text, one image, or both. **Save PNG** exports the attachment.
4. Press **Enter** to save and close by default. **Shift + Enter** adds a line in Details, and **Ctrl + Enter** saves even when Enter-to-save is off. Use **Mark done** to complete a note or **Repeat Tomorrow** to copy it and its attachment to the next day.
5. Open the gear for **Settings** to choose the Modern or Classic appearance, adjust the font or spell check, change the save folder, or open history. Click the avatar to edit your local profile.

The sidebar hides while Chrome is fullscreen on the same monitor. It comes back when you leave fullscreen and keeps any open draft.

## Local storage

Notes are stored as local JSON under `Documents\productivity-sidebar\YYYY\MM\YYYY-MM-DD\notes.json` by default. **Settings → Save location** lets you choose another folder. LoomyNotes uses the same data locations as Productivity Sidebar, so existing notes, profiles, and settings are available after the rename.

Each saved date has **Done** and **Pending** archives with **High Priority** and **Normal** subfolders as needed. Image attachments are stored as PNG data. A day with no saved notes leaves no log.

## Build from source

Install the .NET 10 SDK for Windows, then run the command from the repository root. [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

```powershell
dotnet run --project .\LoomyNotes.csproj
```

This command publishes a self-contained Windows x64 executable.

```powershell
dotnet publish .\LoomyNotes.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o .\artifacts\win-x64
```

Run `artifacts\win-x64\LoomyNotes.exe`. Use `win-arm64` as the runtime identifier for an ARM64 build.

## Build the Windows installer

Run this from the repository root with the .NET 10 SDK installed.

```powershell
.\installer\Build-Installer.ps1
```

The Windows x64 MSI is written to `artifacts\installer-win-x64`. Setup displays the MIT license and lets you choose the app’s installation folder. It defaults to `%LOCALAPPDATA%\Programs\LoomyNotes` for your Windows account and adds a Start menu shortcut. Uninstall through **Settings → Apps → Installed apps**. Manage note storage separately under **LoomyNotes → Settings → Save location**.
