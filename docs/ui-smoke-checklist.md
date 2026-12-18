# WinForms UI Manual Smoke Checklist

Because WinForms dialog and lifecycle tests are expensive to automate reliably in CI, run this quick manual smoke checklist before releases or after any `Form1` / dialog change:

1. **First-Run Warning**: Delete `app_settings.json` temporarily, launch app, confirm unverified-defaults warning dialog appears once, then does not repeat on second launch.
2. **Debounced Live Preview**: Paste ~500 lines of text, type rapidly, and confirm the UI stays responsive and `Page 1 of N` updates ~300 ms after typing stops.
3. **Table Lifecycle**: Import a `.docx` with a table, toggle **Draw tables** ON (verify grid lines in preview), edit a character in the text box, and confirm stale table grids are cleared.
4. **Character Filter Highlighting**: Paste `Hello 😀 αβγ €`, confirm red highlight + report label + **Remove Skipped** button.
5. **Preset & Export Overwrite Confirmation**:
   - Save a preset using an existing name -> confirm overwrite prompt appears.
   - Export a 2-page document to `page1.gcode` / `page2.gcode`, export again to the same folder -> confirm overwrite prompt appears.
6. **Close-Time Save Safety**: Mark `app_settings.json` read-only, close the app, confirm no unhandled crash occurs.
7. **Privacy Default**: With **Settings > Remember Input Text on Exit** unchecked, enter private text, close app, inspect `app_settings.json` and confirm the text was not saved.
