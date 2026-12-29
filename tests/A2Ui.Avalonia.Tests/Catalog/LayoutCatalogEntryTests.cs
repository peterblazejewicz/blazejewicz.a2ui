using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Blazejewicz.A2Ui.Avalonia.Catalog;
using Blazejewicz.A2Ui.Avalonia.Catalog.Entries;
using Blazejewicz.A2Ui.Avalonia.Themes;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Blazejewicz.A2Ui.TestHelpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.Catalog;

public sealed class LayoutCatalogEntryTests
{
    // ── Row ───────────────────────────────────────────────────

    [AvaloniaFact]
    public void RowCatalogEntry_Create_RendersChildrenHorizontally()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(
            dm,
            new TextBlock { Text = "Left" },
            new TextBlock { Text = "Right" }
        );

        var component = new RowComponent { Id = "row1", Children = ChildList.FromIds(["c1", "c2"]) };

        var control = entry.Create(component, dm, ctx);

        // Default layout is StackPanel for non-spaceBetween
        Assert.IsAssignableFrom<StackPanel>(control);
        var panel = (StackPanel)control;
        Assert.Equal(Orientation.Horizontal, panel.Orientation);
        Assert.Equal(2, panel.Children.Count);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_SpaceBetween_UsesGrid()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(
            dm,
            new TextBlock { Text = "Left" },
            new TextBlock { Text = "Right" }
        );

        var component = new RowComponent
        {
            Id = "row1",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "spaceBetween",
            Align = "center",
        };

        var control = entry.Create(component, dm, ctx);

        // spaceBetween uses a Grid with star spacers
        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.Children.Count);
        // 2 children -> 2 auto columns + 1 star spacer = 3 column definitions
        Assert.Equal(3, grid.ColumnDefinitions.Count);
        Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_Center_SetsHorizontalAlignmentCenter()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(dm, new TextBlock { Text = "Child" });

        var component = new RowComponent
        {
            Id = "row1",
            Children = ChildList.FromIds(["c1"]),
            Justify = "center",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsAssignableFrom<StackPanel>(control);
        var panel = (StackPanel)control;
        Assert.Equal(HorizontalAlignment.Center, panel.HorizontalAlignment);
    }

    // ── Column ────────────────────────────────────────────────

    [AvaloniaFact]
    public void ColumnCatalogEntry_Create_RendersChildrenVertically()
    {
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(
            dm,
            new TextBlock { Text = "Top" },
            new TextBlock { Text = "Bottom" }
        );

        var component = new ColumnComponent
        {
            Id = "col1",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "start",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsAssignableFrom<StackPanel>(control);
        var panel = (StackPanel)control;
        Assert.Equal(Orientation.Vertical, panel.Orientation);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal(VerticalAlignment.Top, panel.VerticalAlignment);
    }

    [AvaloniaFact]
    public void ColumnCatalogEntry_Create_SpaceBetween_UsesGrid()
    {
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(
            dm,
            new TextBlock { Text = "Top" },
            new TextBlock { Text = "Bottom" }
        );

        var component = new ColumnComponent
        {
            Id = "col1",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "spaceBetween",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.Children.Count);
        // Vertical spaceBetween -> row definitions
        Assert.Equal(3, grid.RowDefinitions.Count);
        Assert.True(grid.RowDefinitions[1].Height.IsStar);
    }

    // ── Cross-axis alignment ──────────────────────────────────

    [AvaloniaFact]
    public void RowCatalogEntry_Create_AlignCenter_SetsChildVerticalAlignmentCenter()
    {
        var child1 = new TextBlock { Text = "A" };
        var child2 = new TextBlock { Text = "B" };
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(dm, child1, child2);

        var component = new RowComponent
        {
            Id = "row1",
            Children = ChildList.FromIds(["c1", "c2"]),
            Align = "center",
        };

        entry.Create(component, dm, ctx);

        // Cross-axis for horizontal row is vertical
        Assert.Equal(VerticalAlignment.Center, child1.VerticalAlignment);
        Assert.Equal(VerticalAlignment.Center, child2.VerticalAlignment);
    }

    [AvaloniaFact]
    public void ColumnCatalogEntry_Create_AlignCenter_SetsChildHorizontalAlignmentCenter()
    {
        var child1 = new TextBlock { Text = "A" };
        var child2 = new TextBlock { Text = "B" };
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(dm, child1, child2);

        var component = new ColumnComponent
        {
            Id = "col1",
            Children = ChildList.FromIds(["c1", "c2"]),
            Align = "center",
        };

        entry.Create(component, dm, ctx);

        // Cross-axis for vertical column is horizontal
        Assert.Equal(HorizontalAlignment.Center, child1.HorizontalAlignment);
        Assert.Equal(HorizontalAlignment.Center, child2.HorizontalAlignment);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_SpaceBetween_ZeroChildren_ReturnsEmptyGrid()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(dm); // no children

        var component = new RowComponent
        {
            Id = "row2",
            Children = ChildList.FromIds([]),
            Justify = "spaceBetween",
        };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Empty(grid.Children);
        Assert.Empty(grid.ColumnDefinitions);
    }

    [AvaloniaTheory]
    [InlineData("spaceAround", 0.5)]
    [InlineData("spaceEvenly", 1.0)]
    public void RowCatalogEntry_Create_DistributedJustify_UsesExpectedStarSpacerGrid(string justify, double outerStar)
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var child1 = new TextBlock { Text = "A" };
        var child2 = new TextBlock { Text = "B" };
        var ctx = new ChildReturningRenderContext(dm, child1, child2);

        var component = new RowComponent
        {
            Id = "row_dist",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = justify,
        };

        var grid = Assert.IsType<Grid>(entry.Create(component, dm, ctx));
        Assert.Contains("A2UiDistributedRow", grid.Classes);
        Assert.Equal(5, grid.ColumnDefinitions.Count);
        Assert.Equal(new GridLength(outerStar, GridUnitType.Star), grid.ColumnDefinitions[0].Width);
        Assert.Equal(GridLength.Auto, grid.ColumnDefinitions[1].Width);
        Assert.Equal(new GridLength(1, GridUnitType.Star), grid.ColumnDefinitions[2].Width);
        Assert.Equal(GridLength.Auto, grid.ColumnDefinitions[3].Width);
        Assert.Equal(new GridLength(outerStar, GridUnitType.Star), grid.ColumnDefinitions[4].Width);
        Assert.Equal(1, Grid.GetColumn(child1));
        Assert.Equal(3, Grid.GetColumn(child2));
    }

    [AvaloniaTheory]
    [InlineData("spaceAround", 0.5)]
    [InlineData("spaceEvenly", 1.0)]
    public void ColumnCatalogEntry_Create_DistributedJustify_UsesExpectedStarSpacerGrid(string justify, double outerStar)
    {
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var child1 = new TextBlock { Text = "Top" };
        var child2 = new TextBlock { Text = "Bottom" };
        var ctx = new ChildReturningRenderContext(dm, child1, child2);

        var component = new ColumnComponent
        {
            Id = "col_dist",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = justify,
        };

        var grid = Assert.IsType<Grid>(entry.Create(component, dm, ctx));
        Assert.Contains("A2UiDistributedColumn", grid.Classes);
        Assert.Equal(5, grid.RowDefinitions.Count);
        Assert.Equal(new GridLength(outerStar, GridUnitType.Star), grid.RowDefinitions[0].Height);
        Assert.Equal(GridLength.Auto, grid.RowDefinitions[1].Height);
        Assert.Equal(new GridLength(1, GridUnitType.Star), grid.RowDefinitions[2].Height);
        Assert.Equal(GridLength.Auto, grid.RowDefinitions[3].Height);
        Assert.Equal(new GridLength(outerStar, GridUnitType.Star), grid.RowDefinitions[4].Height);
        Assert.Equal(1, Grid.GetRow(child1));
        Assert.Equal(3, Grid.GetRow(child2));
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Update_DistributedJustifyTransitionsInPlace()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var child1 = new TextBlock { Text = "A" };
        var child2 = new TextBlock { Text = "B" };

        var betweenComp = new RowComponent
        {
            Id = "row_trans",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "spaceBetween",
        };
        var grid = Assert.IsType<Grid>(entry.Create(betweenComp, dm, new ChildReturningRenderContext(dm, child1, child2)));
        Assert.Equal(3, grid.ColumnDefinitions.Count);
        Assert.Equal(0, Grid.GetColumn(child1));
        Assert.Equal(2, Grid.GetColumn(child2));

        var aroundComp = new RowComponent
        {
            Id = "row_trans",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "spaceAround",
        };
        Assert.True(entry.Update(grid, aroundComp, dm, new ChildReturningRenderContext(dm, child1, child2)));
        Assert.Equal(5, grid.ColumnDefinitions.Count);
        Assert.Equal(new GridLength(0.5, GridUnitType.Star), grid.ColumnDefinitions[0].Width);
        Assert.Equal(1, Grid.GetColumn(child1));
        Assert.Equal(3, Grid.GetColumn(child2));

        var evenlyComp = new RowComponent
        {
            Id = "row_trans",
            Children = ChildList.FromIds(["c1", "c2"]),
            Justify = "spaceEvenly",
        };
        Assert.True(entry.Update(grid, evenlyComp, dm, new ChildReturningRenderContext(dm, child1, child2)));
        Assert.Equal(5, grid.ColumnDefinitions.Count);
        Assert.Equal(new GridLength(1, GridUnitType.Star), grid.ColumnDefinitions[0].Width);
        Assert.Equal(1, Grid.GetColumn(child1));
        Assert.Equal(3, Grid.GetColumn(child2));
    }

    [AvaloniaFact]
    public void ColumnCatalogEntry_AlignCenter_StretchesDistributedRowOnly()
    {
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var distRow = new Grid { Classes = { "A2UiDistributedRow" } };
        var weightedRow = new Grid { Classes = { "A2UiWeightedRow" } };
        var distColumn = new Grid { Classes = { "A2UiDistributedColumn" } };
        var compositeGrid = new Grid { Classes = { "DateTimeComposite" } };
        var ctx = new ChildReturningRenderContext(dm, distRow, weightedRow, distColumn, compositeGrid);

        var component = new ColumnComponent
        {
            Id = "col_align",
            Children = ChildList.FromIds(["c1", "c2", "c3", "c4"]),
            Align = "center",
        };

        entry.Create(component, dm, ctx);

        Assert.Equal(HorizontalAlignment.Stretch, distRow.HorizontalAlignment);
        Assert.Equal(HorizontalAlignment.Stretch, weightedRow.HorizontalAlignment);
        Assert.Equal(HorizontalAlignment.Center, distColumn.HorizontalAlignment);
        Assert.Equal(HorizontalAlignment.Center, compositeGrid.HorizontalAlignment);
    }

    // ── Weight (star-sized proportional layout) ───────────────

    [AvaloniaFact]
    public void RowCatalogEntry_Create_EqualWeights_UsesStarGrid()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new WeightedChildRenderContext(
            dm,
            new Dictionary<string, double> { ["c1"] = 1, ["c2"] = 1 },
            new TextBlock { Text = "Left" },
            new TextBlock { Text = "Right" }
        );

        var component = new RowComponent { Id = "row1", Children = ChildList.FromIds(["c1", "c2"]) };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.ColumnDefinitions.Count);
        Assert.True(grid.ColumnDefinitions[0].Width.IsStar);
        Assert.Equal(1, grid.ColumnDefinitions[0].Width.Value);
        Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
        Assert.Equal(1, grid.ColumnDefinitions[1].Width.Value);
        Assert.Equal(2, grid.Children.Count);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_UnequalWeights_UsesProportionalStarColumns()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new WeightedChildRenderContext(
            dm,
            new Dictionary<string, double> { ["c1"] = 2, ["c2"] = 1 },
            new TextBlock { Text = "Wide" },
            new TextBlock { Text = "Narrow" }
        );

        var component = new RowComponent { Id = "row1", Children = ChildList.FromIds(["c1", "c2"]) };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.ColumnDefinitions.Count);
        Assert.Equal(2, grid.ColumnDefinitions[0].Width.Value);
        Assert.Equal(1, grid.ColumnDefinitions[1].Width.Value);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_MixedWeights_ZeroWeightGetsAuto()
    {
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new WeightedChildRenderContext(
            dm,
            new Dictionary<string, double> { ["c1"] = 0, ["c2"] = 1 },
            new TextBlock { Text = "Auto" },
            new TextBlock { Text = "Star" }
        );

        var component = new RowComponent { Id = "row1", Children = ChildList.FromIds(["c1", "c2"]) };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.ColumnDefinitions.Count);
        Assert.True(grid.ColumnDefinitions[0].Width.IsAuto);
        Assert.True(grid.ColumnDefinitions[1].Width.IsStar);
    }

    [AvaloniaFact]
    public void ColumnCatalogEntry_Create_EqualWeights_UsesStarGridRows()
    {
        var entry = new ColumnCatalogEntry();
        var dm = new DataModel();
        var ctx = new WeightedChildRenderContext(
            dm,
            new Dictionary<string, double> { ["r1"] = 1, ["r2"] = 3 },
            new TextBlock { Text = "Top" },
            new TextBlock { Text = "Bottom" }
        );

        var component = new ColumnComponent { Id = "col1", Children = ChildList.FromIds(["r1", "r2"]) };

        var control = entry.Create(component, dm, ctx);

        Assert.IsType<Grid>(control);
        var grid = (Grid)control;
        Assert.Equal(2, grid.RowDefinitions.Count);
        Assert.True(grid.RowDefinitions[0].Height.IsStar);
        Assert.Equal(1, grid.RowDefinitions[0].Height.Value);
        Assert.True(grid.RowDefinitions[1].Height.IsStar);
        Assert.Equal(3, grid.RowDefinitions[1].Height.Value);
    }

    [AvaloniaFact]
    public void RowCatalogEntry_Create_NoWeights_FallsBackToStackPanel()
    {
        // When all weights are null/0, normal StackPanel layout is used
        var entry = new RowCatalogEntry();
        var dm = new DataModel();
        var ctx = new ChildReturningRenderContext(
            dm,
            new TextBlock { Text = "Left" },
            new TextBlock { Text = "Right" }
        );

        var component = new RowComponent { Id = "row1", Children = ChildList.FromIds(["c1", "c2"]) };

        var control = entry.Create(component, dm, ctx);

        Assert.IsAssignableFrom<StackPanel>(control);
    }

    [AvaloniaFact]
    public void Row_WithFixedArtworkAndLongTextColumn_WrapsWithinCardWidth()
    {
        var artwork = new Border { Width = 100, Height = 100 };
        var longText = new TextBlock
        {
            Text = "How AI is transforming the way we design and build products across every platform and screen size.",
            TextWrapping = TextWrapping.Wrap,
        };
        var audioEntry = new AudioPlayerCatalogEntry();
        var videoEntry = new VideoCatalogEntry();
        var dm = new DataModel();
        var audioControl = Assert.IsType<Border>(
            audioEntry.Create(
                new AudioPlayerComponent
                {
                    Id = "audio",
                    Url = DynamicValue.FromString("https://www.soundhelix.com/examples/mp3/SoundHelix-Song-1.mp3"),
                },
                dm,
                new ChildReturningRenderContext(dm)
            )
        );
        var videoControl = Assert.IsType<Border>(
            videoEntry.Create(
                new VideoComponent
                {
                    Id = "video",
                    Url = DynamicValue.FromString("https://example.com/very/long/path/to/video/stream.mp4"),
                },
                dm,
                new ChildReturningRenderContext(dm)
            )
        );

        var colEntry = new ColumnCatalogEntry();
        var contentColumn = Assert.IsAssignableFrom<StackPanel>(
            colEntry.Create(
                new ColumnComponent { Id = "content", Children = ChildList.FromIds(["text", "audio"]) },
                dm,
                new ChildReturningRenderContext(dm, longText, audioControl)
            )
        );

        var rowEntry = new RowCatalogEntry();
        var row = Assert.IsAssignableFrom<StackPanel>(
            rowEntry.Create(
                new RowComponent { Id = "main_row", Children = ChildList.FromIds(["artwork", "content"]), Align = "start" },
                dm,
                new ChildReturningRenderContext(dm, artwork, contentColumn)
            )
        );

        var card = new Border { Padding = new global::Avalonia.Thickness(16), Child = row };
        var window = new Window { Width = 500, Height = 400, Content = card };
        window.Styles.Add(new FluentTheme());
        window.Show();
        try
        {
            window.UpdateLayout();

            Assert.Equal(TextWrapping.Wrap, Assert.IsType<StackPanel>(audioControl.Child).Children.OfType<TextBlock>().Single().TextWrapping);
            Assert.Equal(TextWrapping.Wrap, Assert.IsType<StackPanel>(videoControl.Child).Children.OfType<TextBlock>().Single().TextWrapping);
            Assert.Equal(100, artwork.Bounds.Width, precision: 1);
            Assert.True(
                contentColumn.Bounds.Right <= row.Bounds.Width + 0.5,
                $"Expected contentColumn.Bounds.Right ({contentColumn.Bounds.Right}) <= row.Bounds.Width ({row.Bounds.Width})."
            );
            Assert.True(
                longText.Bounds.Height > longText.FontSize * 1.5,
                $"Expected long text to wrap onto multiple lines, got height {longText.Bounds.Height} (fontSize {longText.FontSize})."
            );
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Row_WithShortChildren_KeepsNaturalWidths()
    {
        var left = new TextBlock { Text = "45 min" };
        var right = new TextBlock { Text = "Dec 15, 2024" };
        var dm = new DataModel();
        var row = Assert.IsAssignableFrom<StackPanel>(
            new RowCatalogEntry().Create(
                new RowComponent { Id = "meta_row", Children = ChildList.FromIds(["duration", "date"]) },
                dm,
                new ChildReturningRenderContext(dm, left, right)
            )
        );

        var window = new Window { Width = 500, Height = 200, Content = row };
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new A2UiDefaultStyles());
        window.Show();
        try
        {
            window.UpdateLayout();

            Assert.Contains("A2UiRow", row.Classes);
            Assert.True(left.Bounds.Width < 150, $"Expected compact left width, got {left.Bounds.Width}.");
            Assert.True(right.Bounds.Width < 200, $"Expected compact right width, got {right.Bounds.Width}.");
            Assert.True(left.Bounds.Width < right.Bounds.Width, $"Expected natural width sizing, got left={left.Bounds.Width}, right={right.Bounds.Width}.");
            double expectedSpacing = DesignTokenTestHelper.Default.GetDimensionPx("space.m");
            Assert.Equal(left.Bounds.Right + expectedSpacing, right.Bounds.Left, precision: 1);
        }
        finally
        {
            window.Close();
        }
    }

    // ── List listStyle ────────────────────────────────────────

    private static (A2UiRenderer Renderer, SurfaceManager Manager, Surface Surface, Control Control) RenderVersionedList(
        ListComponent list,
        string protocolVersion,
        params TextComponent[] items
    )
    {
        string catalogId = protocolVersion switch
        {
            A2UiProtocol.Version09 => A2UiProtocol.BasicCatalogIdV09,
            A2UiProtocol.Version091 => A2UiProtocol.BasicCatalogIdV091,
            _ => A2UiProtocol.BasicCatalogIdV10,
        };
        var renderer = new A2UiRenderer(CatalogRegistry.CreateDefault());
        var manager = new SurfaceManager(
            options: new SurfaceManagerOptions { ErrorHandlingMode = A2UiErrorHandlingMode.Lenient }
        );
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "s_list",
                CatalogId = catalogId,
                Version = A2UiProtocolVersionExtensions.Parse(protocolVersion),
            }
        );
        var surface = manager.GetSurface("s_list")!;
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [list, .. items],
            }
        );
        return (renderer, manager, surface, renderer.Render(surface));
    }

    [AvaloniaFact]
    public void List_WithListStyleOrdered_RendersNumberedItems()
    {
        var component = new ListComponent
        {
            Id = "root",
            ListStyle = "ordered",
            Children = ChildList.FromIds(["c1", "c2"]),
        };

        var (_, _, _, control) = RenderVersionedList(
            component,
            A2UiProtocol.Version09,
            new TextComponent { Id = "c1", Text = DynamicValue.FromString("First") },
            new TextComponent { Id = "c2", Text = DynamicValue.FromString("Second") }
        );
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(2, panel.Children.Count);

        var row1 = Assert.IsType<StackPanel>(panel.Children[0]);
        Assert.Equal(Orientation.Horizontal, row1.Orientation);
        Assert.Equal(6, row1.Spacing);
        var marker1 = Assert.IsType<TextBlock>(row1.Children[0]);
        Assert.Equal("1.", marker1.Text);
        Assert.Equal("First", Assert.IsType<TextBlock>(row1.Children[1]).Text);

        var row2 = Assert.IsType<StackPanel>(panel.Children[1]);
        Assert.Equal(Orientation.Horizontal, row2.Orientation);
        Assert.Equal(6, row2.Spacing);
        var marker2 = Assert.IsType<TextBlock>(row2.Children[0]);
        Assert.Equal("2.", marker2.Text);
        Assert.Equal("Second", Assert.IsType<TextBlock>(row2.Children[1]).Text);
    }

    [AvaloniaFact]
    public void List_WithListStyleUnordered_RendersBulletedItems()
    {
        var component = new ListComponent
        {
            Id = "root",
            ListStyle = "unordered",
            Children = ChildList.FromIds(["c1", "c2"]),
        };

        var (_, _, _, control) = RenderVersionedList(
            component,
            A2UiProtocol.Version09,
            new TextComponent { Id = "c1", Text = DynamicValue.FromString("Alpha") },
            new TextComponent { Id = "c2", Text = DynamicValue.FromString("Beta") }
        );
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(2, panel.Children.Count);

        var row1 = Assert.IsType<StackPanel>(panel.Children[0]);
        var marker1 = Assert.IsType<TextBlock>(row1.Children[0]);
        Assert.Equal("•", marker1.Text);
        Assert.Equal("Alpha", Assert.IsType<TextBlock>(row1.Children[1]).Text);

        var row2 = Assert.IsType<StackPanel>(panel.Children[1]);
        var marker2 = Assert.IsType<TextBlock>(row2.Children[0]);
        Assert.Equal("•", marker2.Text);
        Assert.Equal("Beta", Assert.IsType<TextBlock>(row2.Children[1]).Text);
    }

    [AvaloniaTheory]
    [InlineData(A2UiProtocol.Version091, "ordered")]
    [InlineData(A2UiProtocol.Version091, "unordered")]
    [InlineData(A2UiProtocol.Version10, "ordered")]
    [InlineData(A2UiProtocol.Version10, "unordered")]
    public void List_NonV09_IgnoresListStyleOnCreateAndUpdate(string protocolVersion, string listStyle)
    {
        var component = new ListComponent
        {
            Id = "root",
            ListStyle = listStyle,
            Children = ChildList.FromIds(["c1", "c2"]),
        };

        var (renderer, manager, surface, control) = RenderVersionedList(
            component,
            protocolVersion,
            new TextComponent { Id = "c1", Text = DynamicValue.FromString("Item1") },
            new TextComponent { Id = "c2", Text = DynamicValue.FromString("Item2") }
        );
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal("Item1", Assert.IsType<TextBlock>(panel.Children[0]).Text);
        Assert.Equal("Item2", Assert.IsType<TextBlock>(panel.Children[1]).Text);

        // Update with a different marker style still ignores listStyle outside v0.9
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [component with { ListStyle = listStyle == "ordered" ? "unordered" : "ordered" }],
            }
        );
        var updatedControl = renderer.Render(surface);
        Assert.Same(sv, updatedControl);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal("Item1", Assert.IsType<TextBlock>(panel.Children[0]).Text);
        Assert.Equal("Item2", Assert.IsType<TextBlock>(panel.Children[1]).Text);
    }

    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("none")]
    public void List_WithListStyleNoneOrNull_PreservesDirectChildren(string? listStyle)
    {
        var entry = new ListCatalogEntry();
        var dm = new DataModel();
        var t1 = new TextBlock { Text = "Item1" };
        var t2 = new TextBlock { Text = "Item2" };
        var ctx = new ChildReturningRenderContext(dm, t1, t2);

        var component = new ListComponent
        {
            Id = "list1",
            ListStyle = listStyle,
            Children = ChildList.FromIds(["c1", "c2"]),
        };

        var control = entry.Create(component, dm, ctx);
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(2, panel.Children.Count);
        Assert.Same(t1, panel.Children[0]);
        Assert.Same(t2, panel.Children[1]);
    }

    [AvaloniaFact]
    public void List_WithHorizontalDirection_IgnoresListStyle()
    {
        var component = new ListComponent
        {
            Id = "root",
            Direction = "horizontal",
            ListStyle = "ordered",
            Children = ChildList.FromIds(["c1"]),
        };

        var (_, _, _, control) = RenderVersionedList(
            component,
            A2UiProtocol.Version09,
            new TextComponent { Id = "c1", Text = DynamicValue.FromString("Item1") }
        );
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(Orientation.Horizontal, panel.Orientation);
        Assert.Single(panel.Children);
        Assert.Equal("Item1", Assert.IsType<TextBlock>(panel.Children[0]).Text);
    }

    [AvaloniaFact]
    public void List_Update_WithListStyleChange_UpdatesMarkers()
    {
        var compUnordered = new ListComponent
        {
            Id = "root",
            ListStyle = "unordered",
            Children = ChildList.FromIds(["c1", "c2"]),
        };

        var (renderer, manager, surface, control) = RenderVersionedList(
            compUnordered,
            A2UiProtocol.Version09,
            new TextComponent { Id = "c1", Text = DynamicValue.FromString("Item1") },
            new TextComponent { Id = "c2", Text = DynamicValue.FromString("Item2") }
        );
        var sv = Assert.IsType<ScrollViewer>(control);
        var panel = Assert.IsType<StackPanel>(sv.Content);
        Assert.Equal(2, panel.Children.Count);
        var rowUnordered = Assert.IsType<StackPanel>(panel.Children[0]);
        var markerUnordered = Assert.IsType<TextBlock>(rowUnordered.Children[0]);
        Assert.Equal("•", markerUnordered.Text);

        // Update to ordered
        var compOrdered = compUnordered with { ListStyle = "ordered" };
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [compOrdered],
            }
        );
        var updatedControl = renderer.Render(surface);
        Assert.Same(sv, updatedControl);
        Assert.Equal(2, panel.Children.Count);
        var rowOrdered1 = Assert.IsType<StackPanel>(panel.Children[0]);
        var markerOrdered1 = Assert.IsType<TextBlock>(rowOrdered1.Children[0]);
        Assert.Equal("1.", markerOrdered1.Text);
        var rowOrdered2 = Assert.IsType<StackPanel>(panel.Children[1]);
        var markerOrdered2 = Assert.IsType<TextBlock>(rowOrdered2.Children[0]);
        Assert.Equal("2.", markerOrdered2.Text);

        // Update to none
        var compNone = compUnordered with { ListStyle = "none" };
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components = [compNone],
            }
        );
        var updatedToNoneControl = renderer.Render(surface);
        Assert.Same(sv, updatedToNoneControl);
        Assert.Equal(2, panel.Children.Count);
        Assert.Equal("Item1", Assert.IsType<TextBlock>(panel.Children[0]).Text);
        Assert.Equal("Item2", Assert.IsType<TextBlock>(panel.Children[1]).Text);
    }
}

/// <summary>
/// A render context that returns pre-built child controls in order,
/// allowing layout entry tests without a full Surface/Renderer pipeline.
/// </summary>
internal sealed class ChildReturningRenderContext(DataModel dm, params Control[] children) : IRenderContext
{
    private readonly DataModel _dm = dm;
    private readonly Queue<Control> _children = new(children);

    public Control? RenderChild(string? childId) => this._children.Count > 0 ? this._children.Dequeue() : null;

    public IEnumerable<Control> RenderChildren(string parentId)
    {
        while (this._children.Count > 0)
        {
            yield return this._children.Dequeue();
        }
    }

    public void FireUserAction(string eventName, object? payload = null, string? componentId = null) { }

    public string? Resolve(DynamicValue? value) => this._dm.Resolve(value);

    public void UpdateDataModel(string path, string? value) { }

    public double? GetComponentWeight(string componentId) => null;

    public ILogger? Logger => null;

    public CancellationToken SurfaceCancellation => CancellationToken.None;
}

/// <summary>
/// A render context with configurable per-ID weight values for testing weighted layouts.
/// </summary>
internal sealed class WeightedChildRenderContext(DataModel dm, Dictionary<string, double> weights, params Control[] children) : IRenderContext
{
    private readonly DataModel _dm = dm;
    private readonly Queue<Control> _children = new(children);
    private readonly Dictionary<string, double> _weights = weights;

    public Control? RenderChild(string? childId) => this._children.Count > 0 ? this._children.Dequeue() : null;

    public IEnumerable<Control> RenderChildren(string parentId)
    {
        while (this._children.Count > 0)
        {
            yield return this._children.Dequeue();
        }
    }

    public void FireUserAction(string eventName, object? payload = null, string? componentId = null) { }

    public string? Resolve(DynamicValue? value) => this._dm.Resolve(value);

    public void UpdateDataModel(string path, string? value) { }

    public double? GetComponentWeight(string componentId) =>
        this._weights.TryGetValue(componentId, out var w) ? w : null;

    public ILogger? Logger => null;

    public CancellationToken SurfaceCancellation => CancellationToken.None;
}
