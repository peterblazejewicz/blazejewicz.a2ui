using System.Text.Json;

namespace Blazejewicz.A2Ui.TokenGen;

/// <summary>
/// Command-line entry point for generating, drift-checking, and watching Blazor CSS and Avalonia AXAML token artifacts.
/// </summary>
public static class Program
{
    private const string Fluent2FileName = "fluent2.tokens.json";
    private const string ComposerFileName = "composer.tokens.json";
    private const string Fluent2RelativePath = "tokens/" + Fluent2FileName;
    private const string ComposerRelativePath = "tokens/" + ComposerFileName;
    private static readonly TimeSpan s_defaultDebounce = TimeSpan.FromMilliseconds(150);

    /// <summary>Runs the token generator CLI.</summary>
    /// <param name="args">Command-line arguments (<c>--check</c>, <c>--watch</c>, <c>--root &lt;path&gt;</c>).</param>
    /// <returns><c>0</c> on success or clean watch cancellation; <c>1</c> on validation error, drift, or usage error.</returns>
    public static int Main(string[] args)
    {
        bool checkOnly = false;
        bool watchMode = false;
        string? explicitRoot = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--check":
                    checkOnly = true;
                    break;
                case "--watch":
                    watchMode = true;
                    break;
                case "--root":
                    if (i + 1 >= args.Length)
                    {
                        Console.Error.WriteLine("tokengen: missing value for --root");
                        return 1;
                    }

                    explicitRoot = args[++i];
                    break;
                default:
                    Console.Error.WriteLine($"tokengen: unknown argument '{args[i]}'");
                    return 1;
            }
        }

        if (checkOnly && watchMode)
        {
            Console.Error.WriteLine("tokengen: --check and --watch cannot be combined");
            return 1;
        }

        string? repoRoot = explicitRoot ?? FindRepoRoot();
        if (repoRoot is null)
        {
            Console.Error.WriteLine("tokengen: could not locate repository root containing A2Ui.slnx");
            return 1;
        }

        if (watchMode)
        {
            using var cts = new CancellationTokenSource();
            ConsoleCancelEventHandler handler = (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cts.Cancel();
            };
            Console.CancelKeyPress += handler;
            try
            {
                return RunWatch(repoRoot, cts.Token);
            }
            finally
            {
                Console.CancelKeyPress -= handler;
            }
        }

        try
        {
            IReadOnlyList<GeneratedArtifact> artifacts = GenerateFromRoot(repoRoot);
            if (checkOnly)
            {
                List<string> drifted = CheckArtifacts(repoRoot, artifacts);
                if (drifted.Count > 0)
                {
                    foreach (string path in drifted)
                    {
                        Console.Error.WriteLine($"tokengen: drift detected in '{path}'");
                    }

                    return 1;
                }

                Console.WriteLine($"tokengen: {artifacts.Count} generated files are up to date.");
                return 0;
            }

            WriteArtifacts(repoRoot, artifacts);
            Console.WriteLine($"tokengen: wrote {artifacts.Count} generated files.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
        {
            Console.Error.WriteLine($"tokengen: {ex.Message}");
            return 1;
        }
    }

    internal static int RunWatch(
        string repoRoot,
        CancellationToken cancellationToken,
        TimeSpan? debounce = null,
        TextWriter? stdout = null,
        TextWriter? stderr = null
    )
    {
        TextWriter output = TextWriter.Synchronized(stdout ?? Console.Out);
        TextWriter error = TextWriter.Synchronized(stderr ?? Console.Error);
        string tokensDir = Path.Combine(repoRoot, "tokens");
        if (!Directory.Exists(tokensDir))
        {
            error.WriteLine($"tokengen: tokens directory not found at '{tokensDir}'");
            return 1;
        }

        TimeSpan effectiveDebounce = debounce ?? s_defaultDebounce;
        using var dirtySignal = new ManualResetEventSlim(initialState: false);

        void OnTokenFileEvent(object sender, FileSystemEventArgs e)
        {
            if (IsWatchedTokenFileName(e.Name))
            {
                dirtySignal.Set();
            }
        }

        void OnTokenFileRenamed(object sender, RenamedEventArgs e)
        {
            if (IsWatchedTokenFileName(e.Name) || IsWatchedTokenFileName(e.OldName))
            {
                dirtySignal.Set();
            }
        }

        using var watcher = new FileSystemWatcher(tokensDir)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        watcher.Changed += OnTokenFileEvent;
        watcher.Created += OnTokenFileEvent;
        watcher.Renamed += OnTokenFileRenamed;
        watcher.EnableRaisingEvents = true;

        TryGenerateAndWrite(repoRoot, output, error);
        output.WriteLine($"tokengen: watching '{tokensDir}' (press Ctrl+C to stop)...");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                dirtySignal.Wait(cancellationToken);

                // Coalesce bursty editor writes before regenerating.
                while (dirtySignal.IsSet)
                {
                    dirtySignal.Reset();
                    if (cancellationToken.WaitHandle.WaitOne(effectiveDebounce))
                    {
                        return 0;
                    }
                }

                TryGenerateAndWrite(repoRoot, output, error);
            }
        }
        catch (OperationCanceledException)
        {
            // Clean shutdown on cancellation.
        }
        finally
        {
            watcher.EnableRaisingEvents = false;
            watcher.Changed -= OnTokenFileEvent;
            watcher.Created -= OnTokenFileEvent;
            watcher.Renamed -= OnTokenFileRenamed;
        }

        return 0;
    }

    internal static IReadOnlyList<GeneratedArtifact> GenerateFromRoot(string repoRoot)
    {
        string baseFullPath = Path.Combine(repoRoot, Fluent2RelativePath.Replace('/', Path.DirectorySeparatorChar));
        string overlayFullPath = Path.Combine(repoRoot, ComposerRelativePath.Replace('/', Path.DirectorySeparatorChar));

        DesignTokenDocument baseDoc = TokenParser.ParseFile(baseFullPath, TokenDocumentRole.Base, Fluent2RelativePath);
        DesignTokenDocument overlayDoc = TokenParser.ParseFile(overlayFullPath, TokenDocumentRole.Overlay, ComposerRelativePath);

        IReadOnlyList<ResolvedToken> baseTokens = TokenParser.Resolve(baseDoc, baseDocument: null);
        IReadOnlyList<ResolvedToken> overlayTokens = TokenParser.Resolve(overlayDoc, baseDoc);

        return TokenEmitters.EmitAll(baseTokens, overlayTokens);
    }

    internal static List<string> CheckArtifacts(string repoRoot, IReadOnlyList<GeneratedArtifact> expected)
    {
        List<string> drifted = [];
        foreach (GeneratedArtifact artifact in expected)
        {
            string fullPath = Path.Combine(repoRoot, artifact.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullPath))
            {
                drifted.Add(artifact.RelativePath);
                continue;
            }

            byte[] actual = File.ReadAllBytes(fullPath);
            if (!actual.AsSpan().SequenceEqual(artifact.Content))
            {
                drifted.Add(artifact.RelativePath);
            }
        }

        return drifted;
    }

    internal static string? FindRepoRoot()
    {
        foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            DirectoryInfo? dir = new(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "A2Ui.slnx")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        return null;
    }

    private static bool IsWatchedTokenFileName(string? name) =>
        string.Equals(name, Fluent2FileName, StringComparison.OrdinalIgnoreCase)
        || string.Equals(name, ComposerFileName, StringComparison.OrdinalIgnoreCase);

    private static void TryGenerateAndWrite(string repoRoot, TextWriter stdout, TextWriter stderr)
    {
        const int MaxAttempts = 3;
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                IReadOnlyList<GeneratedArtifact> artifacts = GenerateFromRoot(repoRoot);
                WriteArtifacts(repoRoot, artifacts);
                stdout.WriteLine($"tokengen: wrote {artifacts.Count} generated files.");
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MaxAttempts)
            {
                // Windows reports a file that another program has open as either exception.
                Thread.Sleep(30);
            }
            catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or JsonException)
            {
                stderr.WriteLine($"tokengen: {ex.Message}");
                return;
            }
        }
    }

    private static void WriteArtifacts(string repoRoot, IReadOnlyList<GeneratedArtifact> artifacts)
    {
        foreach (GeneratedArtifact artifact in artifacts)
        {
            string fullPath = Path.Combine(repoRoot, artifact.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            string? directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string tempPath = $"{fullPath}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllBytes(tempPath, artifact.Content);
                File.Move(tempPath, fullPath, overwrite: true);
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                throw;
            }
        }
    }
}
