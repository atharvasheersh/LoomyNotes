# Productivity Sidebar Modern

A Windows desktop dock for seven daily sticky notes. The three silver tiles are for high-priority notes inspired by the daily Highlight practice in *Make Time*. The four space-grey tiles are for regular notes.

## Daily workflow

1. Launch the app. The 86-unit glass rail sits at the right edge with curved caps, a reflective rim, and recessed grayscale tiles. Systems that support acrylic show the desktop softly blurred. Hover over a note icon, or use the wheel to step the bounce through the rail. A dot indicates a saved note, and a dim dot indicates a completed one.
2. Hover over a filled tile for a brief title preview. Click a rail icon to open its editor, then press **Enter** to save and close it. You can switch this off in Settings. **Shift + Enter** adds a line in Details, and **Ctrl + Enter** saves regardless of the setting. **Repeat Tomorrow** makes a one-day pending copy in either a High Priority or Normal slot.
3. Click the note icon at the top only when you want the complete overview. From there, a regular note's card toggles its completion status and its pencil opens the editor.
4. Press **Alt + Space** anywhere in Windows to toggle the sidebar. If another app has already registered it, the sidebar tries **Ctrl + Alt + L**. Open **?** at the bottom right for the active shortcut and a quick guide. **Esc** closes Help or the editor before hiding the sidebar. **Ctrl + Enter** saves an open editor.
5. Use the bottom-right gear for **Settings**. Choose Modern or Classic, select a typeface and font size, change the spelling language, or turn spell check off. Use **Open history** there to browse past notes. Click the avatar below the logo to open **Profile** and save a name and photo. The sidebar stays available in the system tray while hidden.

## Local storage

Saved notes default to `%LOCALAPPDATA%\ProductivitySidebar\history\YYYY\MM\YYYY-MM-DD\notes.json`. Set **Save location** in Settings to choose another folder. Existing history is copied when you switch, with the source files retained. The app flags conflicting daily files so the original and destination records stay safe. Slots 1–3 are highlights and slots 4–7 are regular notes. Each occupied slot stores its title, details, and completion timestamp. Settings and the profile picture are also stored locally.

The board switches to the new day using your Windows local date. Each dated folder contains **Done** and **Pending** archive views alongside the daily snapshot. Repeat Tomorrow saves a separate, unfinished note on the next date. An untouched day creates no file. Deleting the last note removes that day's files and any resulting empty folders.

## Build and run

Install the [.NET 10 SDK for Windows](https://dotnet.microsoft.com/en-us/download/dotnet/10.0), then run these commands from the repository root.

```powershell
dotnet run --project .\ProductivitySidebar.csproj
```

To create a self-contained 64-bit Windows app, publish the project and run `artifacts\win-x64\ProductivitySidebar.exe`.

```powershell
dotnet publish .\ProductivitySidebar.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o .\artifacts\win-x64
```

Use `win-arm64` in place of `win-x64` for a native ARM64 build. The published executable carries the .NET runtime with it.

## Project prompt

The reusable [build prompt](BUILD_PROMPT.md) specifies the behavior, design, file layout and acceptance checks.
