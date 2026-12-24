# Hand-over

Where the last session-lane shift stopped, for the next coordinator on any computer. Replace this text at the end of each shift.
Stopped on 2026-12-23 at about 17:35 Arizona time for a reboot. Read `Tasks/Doing` and each task's Notes beside it.

## First, in this order
1. **v0.4.0-preview.31** (approved; tag at `1aacee858f`): release run 51379617209, attempt 2, had 24 of 27 jobs passed and three waiting
   for a macOS runner. If they were cancelled with "not acquired by Runner", run `gh run rerun 51379617209 --failed`. Then check the GitHub
   release, the 16 packages on nuget.org, a test install and the rolling `preview`, and tell the `surly-*` session about preview.30
   (`23b14fca0e`) and preview.31.
2. **Pull request 518** (`audit`, BL-7241: the self-test that turns CI red by chance): merge when its push run 51466678093 is exactly
   `success`. A skipped pull request run is not a pass.
3. **Pull request 519** (every start script pulls first): Stewart approved merging it on 2026-12-23. Its launchers were tried in a throwaway
   copy and held in all five cases. Merge when push run 51470424980 is exactly `success`. It does not cover `claude` typed directly.
4. When preview.31 is out, merge `master` into `work/dark-factory`. It brings 516 to 519.
5. **CI on `work/dark-factory`**: runs 51464245337 and 51470878632 were waiting. Close what a green one covers with `Close-PassedTasks.ps1`.

## Unfinished work, on `lane-work/lane-<n>`
The head of `Save-LaneWork.ps1` says how to take a branch up. Delete its `handoff/` folder before pushing to `work/dark-factory`.

| Lane | Saved | Holds | Next |
|---|---|---|---|
| 1 | `466b933184` | BL-7201, BL-7228: unbuilt, untested | Build, test, gates; then the Linux checks of BL-7185 and BL-7187 (`handoff/wsl-checks.sh`) |
| 2 | `9155390f01` | BL-7233 and a draft of BL-7183: tests only, never run | See the tests fail, then the fix in BL-7233's Notes |
| 3 | `87945fad0b` | BL-7251, BL-7170: unbuilt, untested | Build, test, gates, compare with curl; then BL-7145, 7146, 7144 |
| 4 | `6cce3d58aa` | BL-7243, BL-7242, BL-7182: 15 test projects pass | Check the format of its own files, rebase, retest what the rebase brings, push |
| 5 | `277fb1ff5c` | BL-7174, tested before its last rebase; BL-7253 filed | Retest Http, push, Linux check; then BL-7175, 7171, 7176 |
| 6 | `49fa714545` | BL-7186: unbuilt, untested | Build, test, gates, push; then the Windows checks below; then BL-7181 |
| 7 | `7ba8936989` | BL-7239, 7238, 7240, tested before their rebase; BL-7155's Linux check passed | Rebase, `handoff/lane-7/after.ps1`, push |

- **Windows checks of BL-7164, BL-7165 and BL-7166**: Stewart approved running the built Windows `curl.exe` against test servers on this
  computer (2026-12-23). The servers are in lane 6's `handoff/`. BL-7165's third line names a public server; use the stand-in there.
- Next free ADR numbers: 1845 on. Given out and maybe unused: 1806, 1818, 1825 to 1844.
- `LaneBrief.md`: a lane whose command is denied stops there; it does not get the same result another way.
