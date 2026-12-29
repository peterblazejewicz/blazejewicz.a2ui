using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Integration.Minimal;

/// <summary>
/// Integration tests for minimal/5_complex_layout.json.
/// Column (spaceBetween/stretch) with h1, Row (start/start) with 2 TextFields, caption.
/// </summary>
public sealed class ComplexLayoutTests
{
    [AvaloniaFact]
    public void Root_IsGrid_ColumnWithSpaceBetween()
    {
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        Assert.IsType<Grid>(result.RootControl);
    }

    [AvaloniaFact]
    public void Contains_HeaderTextBlock_H1()
    {
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        List<TextBlock> textBlocks = GalleryTestHelper.FindAll<TextBlock>(result.RootControl);
        Assert.Contains(textBlocks, tb => tb.Text == "User Profile Form" && tb.Classes.Contains("Heading1"));
    }

    [AvaloniaFact]
    public void Contains_TwoTextBoxes_WithPersistentLabelsAndNullPlaceholders()
    {
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        List<TextBlock> labels = [.. GalleryTestHelper.FindAll<TextBlock>(result.RootControl).Where(tb => tb.Classes.Contains("FieldLabel"))];
        Assert.Equal(2, labels.Count);
        Assert.Equal("First Name", labels[0].Text);
        Assert.Equal("Last Name", labels[1].Text);

        List<TextBox> textBoxes = GalleryTestHelper.FindAll<TextBox>(result.RootControl);
        Assert.Equal(2, textBoxes.Count);
        Assert.Null(textBoxes[0].PlaceholderText);
        Assert.Null(textBoxes[1].PlaceholderText);
    }

    [AvaloniaFact]
    public void Contains_FooterTextBlock_Caption()
    {
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        List<TextBlock> textBlocks = GalleryTestHelper.FindAll<TextBlock>(result.RootControl);
        Assert.Contains(textBlocks, tb => tb.Text == "Please fill out all fields." && tb.Classes.Contains("Caption"));
    }

    [AvaloniaFact]
    public void InnerRow_IsGrid_BecauseChildrenHaveWeights()
    {
        // The form_row Row has first_name/last_name with weight:1 — it should
        // render as a star-sized Grid, not a StackPanel.
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        List<Grid> grids = GalleryTestHelper.FindAll<Grid>(result.RootControl);
        Grid? innerRow = grids.FirstOrDefault(g => g.ColumnDefinitions.Count == 2);

        Assert.NotNull(innerRow);
        Assert.True(innerRow.ColumnDefinitions.All(cd => cd.Width.IsStar));
    }

    [AvaloniaFact]
    public void InnerRow_UsesWeightedGrid_BothTextFieldsGetStarSizing()
    {
        // first_name and last_name both have weight:1 → inner Row should be a
        // proportional star-sized Grid, not a StackPanel.
        RenderResult result = GalleryTestHelper.ReplayExample("minimal/5_complex_layout.json");

        // Find the Grid that has exactly 2 star-sized column definitions (the weighted row)
        List<Grid> allGrids = GalleryTestHelper.FindAll<Grid>(result.RootControl);
        Grid? weightedGrid = allGrids.FirstOrDefault(g =>
            g.ColumnDefinitions.Count == 2 && g.ColumnDefinitions.All(cd => cd.Width.IsStar)
        );

        Assert.NotNull(weightedGrid);
        Assert.Equal(2, weightedGrid.ColumnDefinitions.Count);
        Assert.Equal(1, weightedGrid.ColumnDefinitions[0].Width.Value);
        Assert.Equal(1, weightedGrid.ColumnDefinitions[1].Width.Value);
        Assert.Equal(2, weightedGrid.Children.Count);
    }
}
