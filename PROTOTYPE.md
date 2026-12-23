# Threadline v0.0.1 — Technical feasibility prototype

*Never lose your thread.*

This is an early, unsigned Windows x64 WPF test build, not a production application. Use fictional data only and only run it where permitted by device policy. If Windows or corporate security blocks it, stop and obtain approval; do not bypass the control.

## GitHub build

Upload this starter package's extracted contents to the repository root, including the `.github/workflows/build-prototype.yml` file and `src/Threadline.Prototype` folder. Preserve the existing README and licence. The included .gitignore replaces the initial template and includes common build and sensitive-data exclusions; never rely on ignore rules alone.

In Actions, select **Build Threadline prototype**, then **Run workflow** if it has not already started on the main branch. Open the completed run, download **Threadline-v0.0.1-windows-x64** from Artifacts, extract the entire ZIP and run Threadline.exe from the extracted folder if authorised. Keep the DLLs beside the executable. No local development tools or separate .NET runtime installation should be required. This build requests standard user privileges, not elevation.

## Feasibility checklist

Use only fictional notes and screenshots.

1. Start Threadline, drag and resize it, and switch among ordinary applications. It should stay above them by default without repeatedly stealing input focus. Uncheck Always on top, then re-enable it.
2. Verify the privacy status. It reports whether Windows accepted/read back capture exclusion, not whether the meeting app is safe. Share a whole display with a trusted second participant in an approved test meeting while Threadline visibly contains only test notes. Have the participant confirm what they can see. Repeat with window share and different display layouts. Stop using it for confidential data if exclusion is unverified; minimise it or share only the intended app. It does not circumvent employer monitoring and does not promise exclusion from every recording mechanism.
3. Type fictional text. Copy a harmless test screenshot, then use Paste screenshot or Ctrl+V inside the scratchpad. Type additional text. Save, close and reopen. Confirm the text and image both reappear. Prototype image limit 8 MB / 16 million pixels; scratchpad file limit 32 MB. Formatting beyond plain text and images is not a prototype goal.
4. If permitted, test launch and note persistence while offline. The application contains no networking or telemetry; GitHub build/download does use the network.
5. Test display disconnect, scaling, and restart. Record observed results, including whether Windows or the meeting software blocks any feature. Test with synthetic data only.
6. In-app status should never claim actual meeting capture protection; verify participant view separately.

## Storage

Prototype JSON and its most recent backup are under the per-user local application data directory:
`%LOCALAPPDATA%\Threadline\Prototype\scratchpad.json`. The data is not encrypted, synced or uploaded. It is not appropriate for real work notes. To clear fictional test data, close the app and delete only the `Threadline\Prototype` folder if authorised. The final application's data storage, retention, backup, search and SQLite implementation will be designed and approved separately.

## Deliberately not included

Full work/analysis/meeting hierarchy, timer, SQLite storage, search, reminders, professional portfolio, briefing, rewards, application signing or an installer. The aim is to test native window behaviour, capture exclusion and local note/image persistence first. The source has not yet been compiled or executed on the user's Windows device; the GitHub build and the physical device checklist are the verification gates.
