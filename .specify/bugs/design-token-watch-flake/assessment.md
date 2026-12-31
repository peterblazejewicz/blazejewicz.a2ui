# Bug Assessment: On Windows, the token watcher and a program that reads its output block each other

- **Slug**: design-token-watch-flake
- **Created**: 2026-12-31
- **Source**: pasted text (failure seen in local test runs on Windows on 2026-12-31); no URL supplied
- **Verdict**: valid (a test defect, and a small defect in the token tool)
- **Severity**: low

## Report (verbatim or summarized)

`DesignTokenTests.RunWatch_RegeneratesOnValidEdit_SurvivesMalformedJson_AndExitsZeroOnCancelAsync` failed in several copies of the repository while 12 test processes ran at once:

```text
System.IO.IOException : The process cannot access the file '...\src\A2Ui.Blazor\wwwroot\css\a2ui-tokens.css' because it is being used by another process.
   at System.IO.File.ReadAllText(String path, Encoding encoding)
   at ...DesignTokenTests... in ...\tests\A2Ui.Core.Tests\DesignTokenTests.cs:524
```

## Symptom

The test starts `A2Ui.TokenGen` in watch mode, edits a token file, and polls the generated CSS file until the new colour appears. On a busy Windows machine it fails at random, in one of two ways:

1. **The read is refused** (`IOException`, lines 524 and 543). This is the reported failure.
2. **The CSS is never updated** ("Watch mode did not regenerate after valid edit.", line 523). This is rarer and was found during this assessment.

The second one also affects people who use `--watch`. If any program has the CSS file open at the wrong moment, the tool prints "Access to the path is denied." and drops the edit. The CSS stays out of date until the next save.

Severity rationale: the tool is for contributors and is not part of any package. The error is printed, and saving again repairs the file. The Windows CI job has not failed on this test: it passed in all 5 push runs since the test was added (`b57b73b`). It could fail there at random if the runner's temp folder is on NTFS, where the failure is easiest to reproduce. That is an assumption: the runner's file system was not checked.

## Reproduction

**The test**, on Windows:

1. Build `tests/A2Ui.Core.Tests` in Release.
2. Set `TEMP` to a folder on an NTFS drive.
3. Run only this test repeatedly, with 6 processes sharing 2 CPUs.

| Condition | Failed runs |
| --- | --- |
| NTFS, 6 processes on 2 CPUs (three series) | 27 of 264 |
| ReFS, 6 processes on 2 CPUs | 0 of 81 |
| NTFS or ReFS, one process at a time | 0 of 52 |

Of the 27 failures, 20 were at line 543, 5 at line 524, and 2 at line 523. The original failure happened on ReFS (`D:\tmp`) under a different load, so ReFS is not safe either.

**The tool**, every time:

1. Start `A2Ui.TokenGen --watch`.
2. Open the generated `a2ui-tokens.css` in another program, and keep it open.
3. Save a valid change to `tokens/fluent2.tokens.json`.
4. Close the CSS file after the first attempt to replace it. The tool has printed the error, and the CSS keeps the old value (20 of 20 tries, with the file closed 5 to 300 ms after the first attempt).

## Suspected Code Paths

- `tests/A2Ui.Core.Tests/DesignTokenTests.cs:524`, `:543`: polling with `File.ReadAllText`. The exception leaves `SpinWait.SpinUntil` and ends the test.
- `tests/A2Ui.Core.Tests/DesignTokenTests.cs:515`, `:527`, `:536`: single reads of the same file, with the same weakness.
- `tools/A2Ui.TokenGen/Program.cs:294`: `File.Move(tempPath, fullPath, overwrite: true)` replaces the CSS file.
- `tools/A2Ui.TokenGen/Program.cs:267-275`: only `IOException` is tried again. `UnauthorizedAccessException` is not an `IOException`, so it goes straight to the second handler, which prints the message and gives up.

## Root Cause Hypothesis

Confidence: **high**. Both directions were reproduced separately.

- **The replacement blocks the read.** While Windows replaces the file, it does not allow an open that refuses to share deletion. `File.ReadAllText` opens the file that way (`FileShare.Read`). In a probe that replaced a file while another thread read it, such reads failed on both file systems. Reads with `FileShare.ReadWrite | FileShare.Delete` never failed, in about 350,000 reads.
- **The read blocks the replacement.** While any program has the file open, `File.Move` fails with `UnauthorizedAccessException` (0x80070005). This does not depend on how the reader shares the file. The watcher does not retry this exception, although its retry was planned "for transient Windows locks" (`specs/008-theming-parity-and-visual-diff/research.md:74`).

The second cause was matched to the failure at line 523: in the series of 99 runs where the watcher's messages were kept, the run that failed there was the only one with an "access denied" message.

Linux allows a file to be replaced while it is open, so neither problem exists there.

## Proposed Remediation

**Preferred**: fix both sides. Each change is small.

1. **Test**: read the CSS file through a small private helper that opens it with `FileShare.ReadWrite | FileShare.Delete`, and use it for all five reads of that file in the test.
2. **Tool**: let the existing retry in `TryGenerateAndWrite` also cover `UnauthorizedAccessException`. The number of attempts (3) and the wait (30 ms) stay as they are.
3. **New test** for the tool, described below.

**Alternatives**:

- *Fix only the test.* This is enough to stop the reported failure. But the tool would still drop edits, and the rare failure at line 523 would remain possible.
- *Fix only the tool.* Not enough: the reads are still refused.
- *Catch the `IOException` while polling.* This works for the two polling reads, but not for the three single reads.
- *Retry until it works.* This would also cover a file that stays open for longer. But a write-protected file would then make the tool retry forever, so it needs more design than this bug justifies.

The variants were tried in temporary copies, on NTFS with the load described above:

| Variant | Watch test, failed runs |
| --- | --- |
| Current code | 16 of 200 (the second and third series above) |
| Test fix only | 0 of 158 |
| Tool fix only | 21 of 79 |
| Both (preferred) | 0 of 163 |

For half of the runs of "test fix only" and "both", another reader opened the CSS file about once per millisecond. The variants ran on different pairs of CPUs, and the failure rate differs between pairs. So only the difference between zero and not zero counts here: "tool fix only" is not shown to be worse than the current code.

With the tool fix, the edit was applied in 15 of 15 tries when the other program closed the file within 45 ms, and in 0 of 5 when it took 300 ms.

**Files likely to change**:

- `tests/A2Ui.Core.Tests/DesignTokenTests.cs`
- `tools/A2Ui.TokenGen/Program.cs`

**Tests to add or update**:

- `RunWatch_RegeneratesOnValidEdit_...`: change the reads only. The checks stay as they are.
- New: the tool tries again when the output file is open. Keep `a2ui-tokens.css` open, call `Program.RunWatch` with a token that is already cancelled (it generates once and returns), and count the temporary files it creates with a `FileSystemWatcher`. Expect more than one, and an error message. The notifications arrive late, so the test must wait for the second one, with a time limit (the trial used 5 s), and not read the count at once. It does not depend on how long the replacement or the retry takes. A trial version under the same load failed 44 of 44 times with the current tool and passed 83 of 83 times with the fix. Skip it on Linux and macOS, where an open file can be replaced.

## Risks & Considerations

- **Limit of the fix**: a program that keeps the CSS file open for longer than about 60 ms can still make the tool drop an edit. The error is printed, as today.
- **Write-protected output files**: the error message appears about 60 ms later than today.
- **One-shot mode** (`A2Ui.TokenGen` without `--watch`) does not retry at all. It ends with exit code 1 and a message, so nothing is lost silently. Not part of this bug.
- **Older spec**: the contract of the feature that added watch mode names only `IOException` for the retry (`specs/008-theming-parity-and-visual-diff/contracts/token-parity-and-tokengen-cli.md:72`). It stays as a record of that feature. Earlier bug fixes did not change `specs/` either.
- **Token file**: the test and the watcher also share the JSON file, and one could block the other in the same way. This did not happen in any run.
- **Check on Windows with `TEMP` on NTFS**: a passing run on ReFS proves little.

## Open Questions

- None.
