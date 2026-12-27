namespace Blazejewicz.A2Ui.TokenGen;

/// <summary>
/// Command-line entry point for generating and drift-checking Blazor CSS and Avalonia AXAML token artifacts.
/// </summary>
public static class Program
{
    private const string Fluent2RelativePath = "tokens/fluent2.tokens.json";
    private const string ComposerRelativePath = "tokens/composer.tokens.json";

    /// <summary>Runs the token generator CLI.</summary>
    /// <param name="args">Command-line arguments (<c>--check</c>, <c>--root &lt;path&gt;</c>).</param>
    /// <returns><c>0</c> on success; <c>1</c> on validation error, drift, or usage error.</returns>
    public static int Main(string[] args)
    {
        bool checkOnly = false;
        string? explicitRoot = null;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--check":
                    checkOnly = true;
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

        string? repoRoot = explicitRoot ?? FindRepoRoot();
        if (repoRoot is null)
        {
            Console.Error.WriteLine("tokengen: could not locate repository root containing A2Ui.slnx");
            return 1;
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

            Console.WriteLine($"tokengen: wrote {artifacts.Count} generated files.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine($"tokengen: {ex.Message}");
            return 1;
        }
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
}
