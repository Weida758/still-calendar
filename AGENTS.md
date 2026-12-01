# Still Calendar contributor guide

These instructions apply throughout the repository. Still Calendar is a local Windows desktop app built with C#, WPF, and .NET Framework 4.8. Keep it simple to run, maintain, and distribute.

## Design and implementation

- Build small, cohesive features. Keep calendar rules, recurrence, task deadlines, and storage independent of WPF controls so they can be tested without driving the UI. Reuse existing code where it fits.
- Preserve existing calendars, backups, and workflows. Review backward compatibility before changing the file format. Handle date boundaries, daylight saving time, recurrence exceptions, and failed saves when they affect the change.
- Use clear labels, useful feedback, and consistent controls. Keep screens focused on the work. For UI changes, check keyboard navigation, readable contrast, and layout at the minimum window size and common display scaling where possible.
- Measure a performance problem before optimizing it. Expand recurring events only for the relevant dates, avoid unnecessary disk reads and UI redraws, and keep expensive work off the UI thread when it matters. Verify improvements against realistic workloads and keep the implementation readable.

## Privacy and security

- Keep normal operation offline. Task maintenance runs while the app is open, including at launch. Adding network access, telemetry, or background services requires explicit approval.
- Keep data encrypted with Windows Data Protection and use atomic saves and recovery copies. Validate imports and reject malformed or excessive data before it can replace a calendar. Preserve existing save-conflict checks and ask before destructive user actions.
- Use synthetic data for tests, demos, and screenshots. Review staged files and release archives for personal schedules, backups, credentials, absolute personal paths, and generated artifacts before sharing. Keep local data and build outputs out of Git.
- Prefer built-in platform capabilities. Justify new dependencies and check their maintenance, license, and security implications before adding them.

## Verify and ship

- Make changes through the normal app entry points. Add focused regression checks for behavior or failure cases that existing tests miss. Use isolated test data and keep the live calendar untouched during verification.
- Build and run the native checks for code changes. For UI changes, exercise the affected interactions and inspect the resulting layouts. Report any checks you could not complete.

  ```powershell
  & '.\Build Desktop.ps1' -Stage
  & '.\desktop\StillCalendar.Tests.exe' --self-test --data-dir '.\desktop\build\test-data'
  ```

- For a release, run `& '.\Package Release.ps1'`. Check the ZIP contents and checksums, and smoke-test the extracted app with a separate data folder. Keep development helpers and customer data out of the Windows package.

## Git workflow

- Start substantial changes on a focused branch. Keep commits scoped and use imperative subjects that describe the change. Separate unrelated changes.
- Inspect the staged diff and run `git diff --cached --check` before committing. Stage explicit files and use the repository's configured GitHub no-reply identity.
- Commit and push completed changes to the private GitHub repository. Use pull requests for feature branches, with a concise summary and verification notes. Preserve review history and merge or publish only within the user's authorized scope.
