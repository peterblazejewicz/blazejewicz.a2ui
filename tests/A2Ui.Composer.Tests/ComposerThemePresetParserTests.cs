using Xunit;

namespace Blazejewicz.A2Ui.Composer.Tests;

public sealed class ComposerThemePresetParserTests
{
    [Theory]
    [InlineData(null, ComposerThemePreset.Fluent2)]
    [InlineData("", ComposerThemePreset.Fluent2)]
    [InlineData("   ", ComposerThemePreset.Fluent2)]
    [InlineData("fluent2", ComposerThemePreset.Fluent2)]
    [InlineData("FLUENT2", ComposerThemePreset.Fluent2)]
    [InlineData("Fluent2", ComposerThemePreset.Fluent2)]
    [InlineData("composer", ComposerThemePreset.Composer)]
    [InlineData("COMPOSER", ComposerThemePreset.Composer)]
    [InlineData("Composer", ComposerThemePreset.Composer)]
    [InlineData("  composer  ", ComposerThemePreset.Composer)]
    [InlineData("unknown", ComposerThemePreset.Fluent2)]
    [InlineData("fluent", ComposerThemePreset.Fluent2)]
    public void ParsePresetValue_ResolvesExpectedPreset(string? value, ComposerThemePreset expected)
    {
        ComposerThemePreset actual = ComposerThemePresetParser.ParsePresetValue(value);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null, ComposerThemePreset.Fluent2)]
    [InlineData("", ComposerThemePreset.Fluent2)]
    [InlineData("not a uri :::", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?origin=https%3A%2F%2Fa2ui-project.github.io", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=fluent2", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=FLUENT2", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=composer", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=Composer", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=composer&origin=https%3A%2F%2Fa2ui-project.github.io", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?origin=https%3A%2F%2Fa2ui-project.github.io&preset=composer", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=comp%6Fser", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=+composer+", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=composer%2B", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?%70reset=composer", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?origin&preset=composer", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=%ZZ", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=%", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=unknown&origin=https%3A%2F%2Fa2ui-project.github.io", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=fluent2&preset=composer", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=composer&preset=fluent2", ComposerThemePreset.Composer)]
    [InlineData("https://example.com/host/?preset=unknown&preset=composer", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?preset=fluent2#preset=composer", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/#?preset=composer", ComposerThemePreset.Fluent2)]
    [InlineData("https://example.com/host/?PRESET=composer", ComposerThemePreset.Fluent2)]
    public void ParseFromUri_ResolvesFirstOccurrenceAndIgnoresUnrelatedParams(string? uri, ComposerThemePreset expected)
    {
        ComposerThemePreset actual = ComposerThemePresetParser.ParseFromUri(uri);
        Assert.Equal(expected, actual);
    }
}
