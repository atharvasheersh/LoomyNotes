# Build prompt for Productivity Sidebar

Build a native Windows 10 and 11 app called **Productivity Sidebar**. It should give me one place to capture seven things for today, with three high-priority slots for the work I want to tackle first. The workflow is inspired by the Highlight practice in *Make Time*, adapted to three daily priorities.

## Desktop behavior

- Build the app in C# with WPF on .NET 10. Use a borderless, always-on-top rail 86 logical pixels wide, docked near the **right edge of the monitor under the pointer** and spanning most of the monitor height. Respect Windows display scaling and let the note list scroll on short displays.
- Use **Alt + Space** to show or hide the sidebar from any app. This takes over the Windows window-menu shortcut while the sidebar runs. If another app already registered it, try **Ctrl + Alt + L**. Show the active shortcut in the footer. If both shortcuts are occupied, direct the user to the system tray.
- Show the sidebar on launch. Hiding it should keep it running in the tray. Give the tray menu **Show sidebar**, **Open history**, and **Quit** actions. Launching the app again should bring the existing instance forward.
- Pressing `Esc` should close the editor if it’s open and hide the sidebar otherwise.

## The seven-note board

- Show exactly **three High Priority slots** at the top and **four neutral Note slots** below. Keep priorities first in the layout and let me complete items in any order. Label each empty slot **Add Note** when the list is open.
- Clicking an empty slot opens a compact editor. Require a nonblank, single-line title of up to 100 characters. Allow optional multiline details of up to 2,000 characters. Provide **Save** and **Cancel**, and support `Ctrl + Enter` to save.
- In the sidebar, show **only the title as note content**. Truncate long titles visually with an ellipsis. Keep the full title available in the editor and accessible to screen readers.
- Clicking a high-priority note, empty or filled, opens its editor and widens the strip toward the left. Save, cancel, or press Esc to return to the slim strip. Use the check or reopen control next to a saved highlight to change its status in place.
- Clicking a filled regular card toggles completion. Provide a pencil action to edit or delete regular notes inside the slim strip. Show a checkmark and strikethrough for completed cards and keep them in their original slots. Editing a note should preserve its completion status. Show a small progress indicator such as **2 of 5 done**.
- Support keyboard navigation, visible focus, and descriptive accessible labels for adding, editing, completing, and reopening notes.

## Visual design

Use [lumabar](https://github.com/Acadbek/lumabar) as a reference for the **glass material and desktop polish**. Give Productivity Sidebar its own vertical layout, card design, typography, and motion.

- Use color-neutral glass with a light reflective edge, grayscale icons, and softly blurred backdrop color where Windows supports acrylic. Let the desktop show through. Curve the rail's top and bottom caps and leave a small screen-edge gap so both caps are visible. Give the tiles rounded corners and use a pale backing for text in the open editor and overview.
- Distinguish the three high-priority notes through grouping and border emphasis. Keep the overview header to Today and the date, with History and the shortcut in the footer.
- Keep the rail at the right edge and show a large, readable avatar below the logo. Hovering or using the mouse wheel lifts and bounces the focused icon with a smaller bounce on its immediate neighbors. Open a single note on icon click and show the full overview only through its own button. Provide right-click and F2 renaming, and honor Windows animation preferences.

## Daily reset and local history

- Show filled-note titles briefly on hover. Enable **Enter saves and closes** by default, with a switch in Settings. Keep **Shift + Enter** for a new line in Details and **Ctrl + Enter** as an explicit save shortcut.
- Give every note a **Repeat Tomorrow** action with **High Priority** and **Normal** choices. Save one pending copy on the next local date. A second request updates the same copy, and a full group leaves the existing notes intact.
- Break each day's archive into **Done** and **Pending** status folders, each with **High Priority** and **Normal** subfolders as needed. Keep the dated snapshot and existing status summaries readable, and refresh the archive views when opening or moving history.

- Put **Settings** on the rail. Include the appearance picker (Modern by default, Classic available), six typefaces and font sizes, and built-in spell checking with a language choice. Put the avatar below the logo and above the seven notes. It opens a local **Profile** page for a name and photo. On Modern, clicking an empty tile opens its compact **Title** and **Details** editor alongside the rail.
- Put **Save location** and **Open history** in Settings. Copy daily records into a newly selected folder, retain the original history, and detect conflicts before changing the active folder.

- Use the Windows **local calendar date**. At midnight, switch to a fresh seven-slot board. Apply the same logic when the app wakes from sleep or starts after several closed days. Keep both completed and unfinished notes under the day they were created. Close any unsaved draft when the day changes.
- Save each successful add, edit, completion, reopening, or deletion immediately. Use this folder structure:

  ```text
  Documents\productivity-sidebar\
    YYYY\
      MM\
        YYYY-MM-DD\
          notes.json
          Done\
            High Priority\
            Normal\
          Pending\
            High Priority\
            Normal\
  ```

- Store the date and all seven ordered slots in `notes.json`. Store each occupied slot’s title, details, and completion timestamp, using `null` for empty slots and for completion timestamps on open notes. **History** should open the archive in File Explorer.
- Copy history from the former Local App Data default when upgrading and retain the source. Honor existing custom save locations.
- Create the dated file only after the first note is saved. If every note for a day is deleted, remove that day’s file and prune empty folders. Days with no saved notes should leave no log.
- Write changes to a temporary file in the same folder, then replace the saved file after the write succeeds. If reading or writing fails, show a clear error and preserve the existing data. The app should work offline with no account.

## Acceptance checks and deliverables

1. Confirm the rail follows the right edge and both rounded caps are visible. Hover over a tile and verify that it bounces, its immediate neighbors bounce less, and the rail stays slim. Use the wheel to move the same motion along the rail. Verify that clicking a priority tile opens its wider editor and clicking a regular tile opens its own editor at the smaller width.
2. Add a note with details. Confirm only its title appears on the card. Complete it with one click, reopen it, and verify that editing preserves its completion state.
3. Test the global shortcut while another app is focused. Hide the sidebar, reopen it from the tray, and verify that launching a second time brings back the same instance.
4. Restart the app and verify that titles, details, positions, and completion states persist. Simulate midnight across a month boundary and confirm the new board is empty while the previous date’s file stays intact.
5. Verify that skipped days create no files, deleting the last note removes the day’s file, and a simulated write failure leaves the previous file intact.

Deliver the complete source code, a **self-contained Windows executable**, and a README covering build commands, shortcuts, and the archive location.
