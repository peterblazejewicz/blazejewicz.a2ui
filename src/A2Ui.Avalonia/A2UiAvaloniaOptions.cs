using Avalonia.Controls;
using Avalonia.Media;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Rendering;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia;

/// <summary>
/// Configuration and catalog extensibility options for the <c>A2Ui.Avalonia</c> renderer and built-in catalog entries.
/// </summary>
public sealed class A2UiAvaloniaOptions
{
    private readonly List<Action<CatalogRegistryBuilder>> _catalogActions = [];

    /// <summary>
    /// Default maximum allowed size in bytes for downloaded images (10 MB).
    /// </summary>
    public const int DefaultMaxImageBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Gets the default monospace <see cref="FontFamily"/> used for Markdown inline code spans.
    /// </summary>
    public static FontFamily DefaultMonospaceFontFamily { get; } = new("Consolas, Menlo, monospace");

    /// <summary>
    /// Gets the set of URI schemes permitted for media URLs (<c>Image</c>, <c>Video</c>, <c>AudioPlayer</c>).
    /// Defaults to <c>http</c>, <c>https</c>, and <c>data</c> (case-insensitive).
    /// Ignored when <see cref="MediaUrlPolicy"/> is explicitly set.
    /// </summary>
    public HashSet<string> AllowedMediaSchemes { get; } =
        new(["http", "https", "data"], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets an explicit <see cref="Core.Rendering.MediaUrlPolicy"/> enforced by media components.
    /// When <see langword="null"/>, a policy derived from <see cref="AllowedMediaSchemes"/> is used.
    /// </summary>
    public MediaUrlPolicy? MediaUrlPolicy { get; set; }

    /// <summary>
    /// Gets or sets an optional absolute <c>http</c> or <c>https</c> base URI used by
    /// <see cref="HttpA2UiImageLoader"/> to resolve root-relative or relative image URLs
    /// (for example, the page origin in Avalonia Browser/WASM or an agent server base URL on desktop).
    /// </summary>
    public Uri? ImageBaseUri
    {
        get;
        set
        {
            if (value is not null && !IsValidBaseUri(value))
            {
                throw new ArgumentException(
                    "ImageBaseUri must be an absolute http or https URI without userinfo.",
                    nameof(value)
                );
            }

            field = value;
        }
    }

    private static bool IsValidBaseUri(Uri uri) =>
        uri.IsAbsoluteUri
        && !MediaUrlPolicy.ContainsControlCharacters(uri.OriginalString)
        && uri.Scheme is "http" or "https"
        && !MediaUrlPolicy.HasUserInfo(uri);

    /// <summary>
    /// Gets or sets the maximum allowed size in bytes for downloaded or inline-decoded images.
    /// Defaults to <see cref="DefaultMaxImageBytes"/> (10 MB).
    /// </summary>
    public int MaxImageBytes
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = DefaultMaxImageBytes;

    /// <summary>
    /// Gets or sets the <see cref="FontFamily"/> used for Markdown inline code spans.
    /// When <see langword="null"/> (the default), falls back to the <c>A2UiFontFamilyMono</c>
    /// theme resource and then <see cref="DefaultMonospaceFontFamily"/>.
    /// On Avalonia Browser/WASM or Linux hosts without system monospace fonts, set this to a bundled font
    /// (for example <c>new FontFamily("avares://MyApp/Assets/Fonts#JetBrains Mono")</c>).
    /// </summary>
    public FontFamily? MonospaceFontFamily { get; set; }

    /// <summary>
    /// Gets or sets an optional custom <see cref="IIconPathProvider"/> checked before built-in Basic Catalog SVG paths.
    /// </summary>
    public IIconPathProvider? IconPathProvider { get; set; }

    /// <summary>
    /// Gets or sets whether <see cref="Controls.A2UiSurface"/> automatically attaches
    /// <see cref="Themes.A2UiDefaultStyles"/>. Defaults to <see langword="true"/>.
    /// Set to <see langword="false"/> to omit default A2UI styling or register
    /// <see cref="Themes.A2UiDefaultStyles"/> once in <c>Application.Styles</c>
    /// for app-wide resource overrides.
    /// </summary>
    public bool UseDefaultStyles { get; set; } = true;

    /// <summary>
    /// Gets or sets whether <see cref="Controls.A2UiSurface"/> automatically applies the opt-in
    /// <see cref="Themes.A2UiComposerStyles"/> overlay matching A2UI Composer's default appearance.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool UseComposerTheme { get; set; }

    /// <summary>Registers a catalog entry. Throws if already registered.</summary>
    /// <param name="entry">The catalog entry to register.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiAvaloniaOptions Register(Catalog.ICatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._catalogActions.Add(b => b.Register(entry));
        return this;
    }

    /// <summary>Registers a simple factory delegate for the specified A2UI component type name.</summary>
    /// <param name="componentType">The A2UI component type name.</param>
    /// <param name="factory">Factory delegate creating an Avalonia control for the component.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiAvaloniaOptions Register(
        string componentType,
        Func<A2UiComponent, DataModel, IRenderContext, Control> factory
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(componentType);
        ArgumentNullException.ThrowIfNull(factory);
        this._catalogActions.Add(b => b.Register(componentType, factory));
        return this;
    }

    /// <summary>Registers or replaces a catalog entry for an existing or new A2UI component type name.</summary>
    /// <param name="entry">The catalog entry to register or override.</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiAvaloniaOptions RegisterOrReplace(Catalog.ICatalogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        this._catalogActions.Add(b => b.RegisterOrReplace(entry));
        return this;
    }

    /// <summary>
    /// Registers or additively merges a separate sub-catalog under <paramref name="catalogId"/>.
    /// Repeated calls for the same <paramref name="catalogId"/> merge entries and throw on
    /// protocol-version mismatch or duplicate component type.
    /// </summary>
    /// <param name="catalogId">The catalog identifier URI or key.</param>
    /// <param name="configure">Callback populating the sub-catalog builder.</param>
    /// <param name="protocolVersion">Protocol version associated with the sub-catalog (default: <c>"1.0"</c>).</param>
    /// <returns>This options instance for fluent chaining.</returns>
    public A2UiAvaloniaOptions RegisterCatalog(
        string catalogId,
        Action<CatalogRegistryBuilder> configure,
        string protocolVersion = A2UiProtocol.Version10
    )
    {
        ArgumentException.ThrowIfNullOrEmpty(catalogId);
        ArgumentNullException.ThrowIfNull(configure);
        this._catalogActions.Add(b =>
        {
            CatalogRegistryBuilder subBuilder = new()
            {
                CatalogId = catalogId,
                ProtocolVersion = protocolVersion,
            };
            configure(subBuilder);
            b.RegisterCatalog(catalogId, subBuilder.Build(), protocolVersion);
        });
        return this;
    }

    /// <summary>Applies all configured catalog registrations and overrides to <paramref name="builder"/>.</summary>
    /// <param name="builder">The target catalog builder.</param>
    public void ApplyTo(CatalogRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        foreach (Action<CatalogRegistryBuilder> action in this._catalogActions)
        {
            action(builder);
        }
    }

    internal MediaUrlPolicy GetEffectiveMediaUrlPolicy()
    {
        if (this.MediaUrlPolicy is { } explicitPolicy)
        {
            return explicitPolicy;
        }

        if (this.AllowedMediaSchemes.SetEquals(MediaUrlPolicy.DefaultAllowedSchemes))
        {
            return MediaUrlPolicy.Default;
        }

        return new MediaUrlPolicy(this.AllowedMediaSchemes);
    }
}
