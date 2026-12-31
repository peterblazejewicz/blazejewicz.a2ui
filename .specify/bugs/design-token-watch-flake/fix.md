# Bug Fix: The token watcher and a program that reads its output no longer block each other

- **Slug**: design-token-watch-flake
- **Fixed**: 2027-01-01
- **Assessment**: ./assessment.md
- **Status**: applied

## Summary

The watch test now reads the generated CSS file in a way that Windows allows while the file is being replaced. The watch mode of `A2Ui.TokenGen` now also tries again when Windows denies the replacement because another program has the file open, so it no longer drops the edit at the first refusal.

## Changes

| File | Change | Notes |
|------|--------|-------|
| `tools/A2Ui.TokenGen/Program.cs` | modified | The retry in `TryGenerateAndWrite` also covers `UnauthorizedAccessException`; still 3 attempts, 30 ms apart |
| `tests/A2Ui.Core.Tests/DesignTokenTests.cs` | modified | Helper `ReadSharedText`, used for all five reads of the CSS file in the watch test |
| `tests/A2Ui.Core.Tests/DesignTokenTests.cs` | added test | `RunWatch_OutputFileIsOpen_TriesReplacementAgain` |

## Diff Highlights

```csharp
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MaxAttempts)
{
    // Windows reports a file that another program has open as either exception.
    Thread.Sleep(30);
}
```

```csharp
// File.ReadAllText does not share deletion, so Windows refuses it while the watcher replaces the file.
private static string ReadSharedText(string path)
{
    using var reader = new StreamReader(
        File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)
    );
    return reader.ReadToEnd();
}
```

## Tests Added or Updated

- `tests/A2Ui.Core.Tests/DesignTokenTests.cs::RunWatch_RegeneratesOnValidEdit_SurvivesMalformedJson_AndExitsZeroOnCancelAsync`: only the reads changed. The checks are the same.
- `tests/A2Ui.Core.Tests/DesignTokenTests.cs::RunWatch_OutputFileIsOpen_TriesReplacementAgain`: with the CSS file open, the tool makes more than one attempt and then prints an error. It counts the temporary files that the tool creates, and waits up to 5 s for the notifications. Skipped outside Windows.

## Local Verification

**Load test on Windows**, `TEMP` on NTFS, 6 processes per pair of CPUs. The committed and the fixed version swapped their CPUs halfway.

| Test | Code | Failed runs |
| --- | --- | --- |
| Watch test | Committed | 13 of 89 |
| Watch test | Fixed | 0 of 90 |
| New test | Fixed | 0 of 84 |
| New test | Committed tool | 44 of 44 |
| New test | Tool that never tries again (`MaxAttempts = 1`) | 45 of 45 |

**The real tool**, on NTFS, while another program has the CSS file open and closes it 5, 20, or 45 ms after the first attempt:

| Tool | Edit applied |
| --- | --- |
| Committed | 0 of 15 |
| Fixed | 15 of 15 |

**Regression checks**:

- Windows: `tools/verify.ps1` passed. Format clean, Release build with 0 warnings, all Tier 0/1 tests passed (`A2Ui.Core.Tests`: 1,919 passed, 386 skipped).
- Linux (WSL): `A2Ui.Core.Tests` passed (1,918 passed, 387 skipped). The new test is the additional skipped one.

All temporary copies were deleted.

## Deviations from Assessment

None.

## Follow-ups

- A program that keeps the CSS file open for longer than about 60 ms can still make the tool drop an edit. The error is printed, as before. The assessment accepted this.
- The new test runs only on Windows. In CI, that is the job "Tier 0 (Windows Core Tests)".
