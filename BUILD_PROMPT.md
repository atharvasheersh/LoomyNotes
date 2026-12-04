# Build prompt for Productivity Sidebar

## Role and goal

Act as a Windows desktop engineer and product designer. Build **Productivity Sidebar**, a small desktop app that gives me seven sticky-note slots for a single day. The first three slots are red highlights for my most important or time-sensitive work, inspired by the daily Highlight practice in *Make Time*. The remaining four are regular notes. Put the highlights first so I can see and tackle them before the rest of my list. Let me choose the order in which I complete the work.

## Desktop behavior

- Build a real Windows desktop app with C# and WPF on .NET 10. Use a compact, borderless, always-on-top panel along the right edge of the display under the pointer. Fit within the Windows work area and make the note list scroll on short displays.
- Show the panel on launch. Keep it available from the Windows system tray after I hide it. Give the tray a show action, an action to open the history folder, and an explicit quit action. Relaunching the executable should show the existing instance.
- Use `Alt+Shift+L` as the system-wide show/hide shortcut so the built-in `Alt+Space` shortcut stays available. If registration fails, try `Ctrl+Alt+L`. Show the active key combination in the panel, or direct me to the tray if both shortcuts are occupied. `Esc` should close the editor when it is open and hide the sidebar otherwise.

## Notes and interaction

- Render exactly seven fixed slots each day, with three red highlight slots followed by four neutral slots. Clicking an empty slot opens an editor. Saving requires a trimmed, nonblank single-line title of at most 100 characters. Allow optional multiline details of up to 2,000 characters.
- Show only the title as note content on a filled card. Keep optional details inside the editor. The main card click completes the note immediately and shows a check and strikethrough. Clicking a completed card reopens the note. Keep the card in its slot when its status changes.
- Give filled cards a separate pencil action for reading details, editing and deleting. Editing keeps the completion state. Deleting frees the slot. Allow me to cancel an edit or save it with `Ctrl+Enter`. Show a count of completed notes and update it after each change.
- Make every action keyboard-accessible with visible focus and descriptive screen-reader names. State should remain clear through checkmarks, text and labels as well as color. For a long title, truncate visually with an ellipsis while retaining the full text in the editor and accessible name.

## Daily reset and archive

- Use the Windows local calendar date. Show a fresh board after local midnight, including when the sidebar is hidden and when I relaunch after several days. Keep previous days' completed and unfinished notes in their original folders. A draft from yesterday should close when the date changes.
- Store notes locally at `%LOCALAPPDATA%\ProductivitySidebar\history\YYYY\MM\YYYY-MM-DD\notes.json`. The JSON should contain the calendar date and the seven ordered slots. Store each note's title, details and completion timestamp. Empty slots should be `null`. Expose the history folder in File Explorer from the sidebar and tray.
- Save each change as soon as it succeeds. Write a temporary file in the same directory and replace the prior file only after the new file has been written successfully. On failure, show an actionable message and keep the last saved data intact. Never treat a malformed notes file as an editable blank day.
- Create a dated file only after the first note is saved. If a day ends up empty because all notes were deleted, remove its file and prune the folders that became empty. Skipped days should leave no daily log. The app should function offline without an account.

## Visual direction

- Give the panel a dark, translucent surface with rounded corners, a subtle border and a crisp, readable type hierarchy. It should feel like a compact desktop utility. Display today's date, a progress indicator and the two note groups. Keep the controls and footer compact.
- Give the first three cards a muted red background and red outline, with a distinct neutral treatment for the other four. Preserve adequate contrast over light and dark desktop backgrounds.
- Use the macOS Dock as a motion reference. On hover, scale the card up by about 3% over roughly 140 ms, then ease it back on exit. Keep neighboring cards stable, reserve enough space to avoid clipping, and honor the Windows animation preference.

## Acceptance checks

1. Launch the executable and confirm there are three red and four neutral slots at the right edge. Fill all seven and confirm every filled card shows the title only.
2. Add a highlight with details, click its card to complete it, reopen it, and use the pencil to verify that its details were preserved. Save an edit and confirm it keeps the current completion state.
3. Switch to another desktop application. Toggle the sidebar with the registered global shortcut, hide it with `Esc`, and reopen it from the tray. Confirm another launch shows the existing window. Verify that hovering a card grows it smoothly.
4. Close and relaunch the app on the same day. Confirm titles, details, slot positions and completion states were persisted.
5. Test across local midnight and across a month boundary, both while running and after relaunch. Verify that today is blank and yesterday's date folder still has the prior notes. Verify a skipped day creates no file, then delete the last note on a populated day and confirm its file disappears.
6. Simulate a storage error and confirm the app surfaces the error without replacing existing data. Confirm keyboard focus, editor accessibility and the layout on a small or scaled screen.

## Deliverables

Deliver the complete source code, a self-contained Windows executable, and a README with setup commands, shortcuts, and the local history location. Put this prompt in `BUILD_PROMPT.md`. Push the source to `atharvasheersh/Productivity-SideBar` and set the GitHub description to a short summary that mentions the three highlights, global shortcut and local history. Keep personal notes and generated build files out of Git.
