# Productivity Sidebar

A Windows desktop sidebar for seven daily sticky notes. Start with three red highlights inspired by the daily Highlight practice in *Make Time*, then use the four regular notes for everything else.

## Daily workflow

1. Launch the app. A translucent panel floats at the right edge of the display under your pointer.
2. Click an empty slot to add a title and optional details. Put your most important work in the three red slots at the top.
3. Click a filled card to mark it done. Click it again to reopen it. Use the pencil to read or edit the details, change the title, or delete the note and free its slot.
4. Press **Alt + Shift + L** anywhere in Windows to toggle the sidebar. If that shortcut is already taken, the app tries **Ctrl + Alt + L**. The footer displays the active shortcut or directs you to the tray. **Esc** closes the editor or hides the sidebar. **Ctrl + Enter** saves an open editor.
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
