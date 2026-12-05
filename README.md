# Productivity Sidebar Modern

A Windows desktop dock for seven daily sticky notes. The three silver tiles are for high-priority notes inspired by the daily Highlight practice in *Make Time*. The four space-grey tiles are for regular notes.

## Daily workflow

1. Launch the app. The 86-unit glass rail sits at the right edge with curved caps, a reflective rim, and recessed grayscale tiles. Systems that support acrylic show the desktop softly blurred. Hover over a note icon to make it bounce, or use the wheel to glide the magnification between notes, one per notch. A dot indicates a saved note, and a dim dot indicates a completed one.
2. Hover over a filled tile for a short preview of its title and details. Click a rail icon to open its editor, then press **Enter** to save and close it. You can switch this off in Settings. **Shift + Enter** adds a line in Details, and **Ctrl + Enter** saves regardless of the setting. **Repeat Tomorrow** makes a one-day pending copy in either a High Priority or Normal slot.
3. Click the note icon at the top only when you want the complete overview. From there, a regular note's card toggles its completion status and its pencil opens the editor.
4. Press **Alt + Space** anywhere in Windows to toggle the sidebar. If another app has already registered it, the sidebar tries **Ctrl + Alt + L**. Click **?** at the bottom right for the active shortcut and quick instructions on saving notes, drawing, pasting images, and finding history. **Esc** closes the drawing canvas, Help, or the note editor before hiding the sidebar.
5. Use the bottom-right gear for **Settings**. Choose Modern or Classic, select a typeface and font size, change the spelling language, or turn spell check off. Use **Open history** there to browse past notes. Click the avatar below the logo to open **Profile** and save a name and photo. The sidebar stays available in the system tray while hidden.
6. In the note editor, use **Attach image** to choose a file, or **Paste image** or **Ctrl+V** to use a clipboard image. Choose **Draw** to sketch with a mouse, pen, or touch, then select **Use drawing** to attach it. A note can contain text, one image, or both. Adding a different image replaces the current attachment. Use **Save PNG** to export it as a file.

## Local storage

Saved notes default to `Documents\productivity-sidebar\YYYY\MM\YYYY-MM-DD\notes.json` under your Windows user account. The app copies history from the previous default in Local App Data on first launch and retains the source files. If you already chose a custom folder, the app keeps using it. Open **Settings → Save location** to choose a folder or switch to the new default with **Use default**. A conflict between daily files keeps the active folder in use. Settings and the profile picture are stored separately in Local App Data.

The board switches to the new day using your Windows local date. Each dated folder contains **Done** and **Pending** archives. Inside each, **High Priority** holds notes from slots 1–3 and **Normal** holds notes from slots 4–7. A priority folder appears when it contains a note, for example `YYYY\MM\YYYY-MM-DD\Pending\High Priority\notes.json`. Image attachments are saved as PNG data in the dated snapshot and its archive views. **Repeat Tomorrow** copies the image along with the text. An untouched day creates no file. Deleting the last note removes that day's files and any resulting empty folders.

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
