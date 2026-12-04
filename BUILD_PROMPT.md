# Build prompt for Productivity Sidebar

Build a native Windows 10 and 11 app called **Productivity Sidebar**. It should give me one place to capture seven things for today, with three red slots for the work I want to tackle first. The workflow is inspired by the Highlight practice in *Make Time*, adapted to three daily priorities.

## Desktop behavior

- Build the app in C# with WPF on .NET 10. Use a borderless, always-on-top rail 68 logical pixels wide, docked flush to the **right edge of the monitor under the pointer** and spanning the full monitor height. Respect Windows display scaling and let the note list scroll on short displays.
- Use **Alt + Space** to show or hide the sidebar from any app. This takes over the Windows window-menu shortcut while the sidebar runs. If another app already registered it, try **Ctrl + Alt + L**. Show the active shortcut in the footer. If both shortcuts are occupied, direct the user to the system tray.
- Show the sidebar on launch. Hiding it should keep it running in the tray. Give the tray menu **Show sidebar**, **Open history**, and **Quit** actions. Launching the app again should bring the existing instance forward.
- Pressing `Esc` should close the editor if it’s open and hide the sidebar otherwise.

## The seven-note board

- Show exactly **three red High Priority slots** at the top and **four neutral Note slots** below. Keep priorities first in the layout and let me complete items in any order. Label each empty slot **Add Note** when the list is open.
- Clicking an empty slot opens a compact editor. Require a nonblank, single-line title of up to 100 characters. Allow optional multiline details of up to 2,000 characters. Provide **Save** and **Cancel**, and support `Ctrl + Enter` to save.
- In the sidebar, show **only the title as note content**. Truncate long titles visually with an ellipsis. Keep the full title available in the editor and accessible to screen readers.
- Clicking a red highlight, empty or filled, opens its editor and widens the strip toward the left. Save, cancel, or press Esc to return to the slim strip. Use the check or reopen control next to a saved highlight to change its status in place.
- Clicking a filled regular card toggles completion. Provide a pencil action to edit or delete regular notes inside the slim strip. Show a checkmark and strikethrough for completed cards and keep them in their original slots. Editing a note should preserve its completion status. Show a small progress indicator such as **2 of 5 done**.
- Support keyboard navigation, visible focus, and descriptive accessible labels for adding, editing, completing, and reopening notes.

## Visual design

Use [lumabar](https://github.com/Acadbek/lumabar) as a reference for the **glass material and desktop polish**. Give Productivity Sidebar its own vertical layout, card design, typography, and motion.

- Use genuinely translucent blue-green glass, a subtle cyan edge, and darker translucent cards, following the glass colors in the lumabar reference. The desktop beneath the rail should be visible through the tint. Keep the dock's outer edge flush with the display and round the note cards.
- Use muted red backgrounds and red accents for the three highlights. Give regular notes a quieter neutral treatment. Keep the header to **Today** and the local date, with **History** and the shortcut in the footer.
- Keep the 68-unit rail at the right edge and slide the note list out to its left on hover. Magnify just the tile under the pointer, or step the magnification through the rail with the mouse wheel. Show the tile's title on hover and provide right-click and F2 actions for renaming it. Keep the editor open while editing and honor Windows animation preferences.

## Daily reset and local history

- Use the Windows **local calendar date**. At midnight, switch to a fresh seven-slot board. Apply the same logic when the app wakes from sleep or starts after several closed days. Keep both completed and unfinished notes under the day they were created. Close any unsaved draft when the day changes.
- Save each successful add, edit, completion, reopening, or deletion immediately. Use this folder structure:

  ```text
  %LOCALAPPDATA%\ProductivitySidebar\history\
    YYYY\
      MM\
        YYYY-MM-DD\
          notes.json
  ```

- Store the date and all seven ordered slots in `notes.json`. Store each occupied slot’s title, details, and completion timestamp, using `null` for empty slots and for completion timestamps on open notes. **History** should open the archive in File Explorer.
- Create the dated file only after the first note is saved. If every note for a day is deleted, remove that day’s file and prune empty folders. Days with no saved notes should leave no log.
- Write changes to a temporary file in the same folder, then replace the saved file after the write succeeds. If reading or writing fails, show a clear error and preserve the existing data. The app should work offline with no account.

## Acceptance checks and deliverables

1. Confirm the rail touches the top, bottom, and right edges. Hover to reveal three High Priority slots and four regular slots, then move away to collapse it. Verify that a priority editor opens wider, a regular editor stays at the note-list width, and both stay open when the pointer leaves.
2. Add a note with details. Confirm only its title appears on the card. Complete it with one click, reopen it, and verify that editing preserves its completion state.
3. Test the global shortcut while another app is focused. Hide the sidebar, reopen it from the tray, and verify that launching a second time brings back the same instance.
4. Restart the app and verify that titles, details, positions, and completion states persist. Simulate midnight across a month boundary and confirm the new board is empty while the previous date’s file stays intact.
5. Verify that skipped days create no files, deleting the last note removes the day’s file, and a simulated write failure leaves the previous file intact.

Deliver the complete source code, a **self-contained Windows executable**, and a README covering build commands, shortcuts, and the archive location.
