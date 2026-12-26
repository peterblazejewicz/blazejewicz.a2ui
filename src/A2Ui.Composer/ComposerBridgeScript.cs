using System.Reflection;

namespace Blazejewicz.A2Ui.Composer;

/// <summary>
/// Provides access to the canonical embedded <c>a2ui-composer-bridge.js</c> ES module source.
/// </summary>
public static class ComposerBridgeScript
{
    /// <summary>Logical manifest resource name of the embedded bridge ES module.</summary>
    public const string ResourceName = "Blazejewicz.A2Ui.Composer.a2ui-composer-bridge.js";

    /// <summary>
    /// Reads the embedded <c>a2ui-composer-bridge.js</c> ES module source as UTF-8 text.
    /// </summary>
    /// <returns>The JavaScript ES module source code.</returns>
    public static string ReadSource()
    {
        Assembly assembly = typeof(ComposerBridgeScript).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' was not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
