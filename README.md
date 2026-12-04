# Productivity Sidebar

A Windows desktop sidebar for seven daily sticky notes. Start with three red highlights inspired by the daily Highlight practice in *Make Time*, then use the four regular notes for everything else.

## Daily workflow

1. Launch the app. The 68-unit translucent rail fills the monitor's height and sits flush to the right. Hover to reveal the note list, or press Enter or Space on the rail's plus button. Point at a note tile, or use the mouse wheel over the rail, to magnify one tile at a time. Moving away closes the list.
2. Click one of the three red **High Priority** notes to open its wider editor. Use the check or reopen button beside a saved priority to change its status in place. Leaving the panel while editing keeps the editor open.
3. Click an empty slot to add a note, or click a filled regular card to complete or reopen it. To rename a saved note, right-click its tile and choose **Rename note**, or focus the tile and press **F2**. The pencil also opens the regular note editor.
4. Press **Alt + Space** anywhere in Windows to toggle the sidebar. This takes over the Windows window-menu shortcut while the sidebar is running. If another app has already registered it, the sidebar tries **Ctrl + Alt + L**. The footer displays the active shortcut or directs you to the tray. **Esc** closes the editor or hides the sidebar. **Ctrl + Enter** saves an open editor.
5. Click **History** to browse the daily files in File Explorer. The sidebar stays available in the system tray while hidden. Choose **Quit** in the tray menu to exit fully.

## Local storage

Saved notes are written under `%LOCALAPPDATA%\ProductivitySidebar\history\YYYY\MM\YYYY-MM-DD\notes.json`. Slots 1–3 are highlights and slots 4–7 are regular notes. Each occupied slot stores its title, optional details and completion timestamp. Edits and status changes are saved immediately, so history survives a restart or shutdown before midnight.

The board switches to the new day using your Windows local date. Completed and unfinished notes stay with their original date. An untouched day creates no file. Deleting the last note removes that day's file and any resulting empty date, month or year folders.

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
