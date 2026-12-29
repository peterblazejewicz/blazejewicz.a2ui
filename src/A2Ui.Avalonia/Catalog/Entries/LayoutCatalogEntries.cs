using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;

namespace Blazejewicz.A2Ui.Avalonia.Catalog.Entries;

/// <summary>A2UI "Column" → vertical layout panel.</summary>
public sealed class ColumnCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => "Column";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ColumnComponent)component;
        var items = context.RenderChildrenWithWeights(component);
        return LayoutHelper.BuildLayout(
            Orientation.Vertical,
            items.Select(x => x.Control).ToList(),
            typed.Justify,
            typed.Align,
            items.Select(x => x.Weight).ToArray()
        );
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (ColumnComponent)component;
        var items = context.RenderChildrenWithWeights(component);
        return LayoutHelper.UpdateLayout(
            existing,
            Orientation.Vertical,
            items.Select(x => x.Control).ToList(),
            typed.Justify,
            typed.Align,
            items.Select(x => x.Weight).ToArray()
        );
    }
}

/// <summary>A2UI "Row" → horizontal layout panel.</summary>
public sealed class RowCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => "Row";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (RowComponent)component;
        var items = context.RenderChildrenWithWeights(component);
        return LayoutHelper.BuildLayout(
            Orientation.Horizontal,
            items.Select(x => x.Control).ToList(),
            typed.Justify,
            typed.Align,
            items.Select(x => x.Weight).ToArray()
        );
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var typed = (RowComponent)component;
        var items = context.RenderChildrenWithWeights(component);
        return LayoutHelper.UpdateLayout(
            existing,
            Orientation.Horizontal,
            items.Select(x => x.Control).ToList(),
            typed.Justify,
            typed.Align,
            items.Select(x => x.Weight).ToArray()
        );
    }
}

/// <summary>A2UI "Card" → Border with rounded corners and padding.</summary>
public sealed class CardCatalogEntry : ICatalogEntry
{
    /// <inheritdoc />
    public string ComponentType => "Card";

    /// <inheritdoc />
    public Control Create(A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        var border = new Border
        {
            Classes = { "Card" },
        };

        // Card uses single child property
        if (component.Child is not null)
        {
            Control? child = context.RenderChild(component.Child);
            if (child is not null)
            {
                RenderContext.DetachFromParent(child);
            }

            border.Child = child;
        }
        else
        {
            // Fall back to Children / Parent lookup when Child is not specified
            var panel = new StackPanel { Classes = { "A2UiCardContent" } };
            foreach (var child in context.RenderChildren(component.Id))
            {
                RenderContext.DetachFromParent(child);
                panel.Children.Add(child);
            }

            border.Child = panel;
        }

        return border;
    }

    /// <inheritdoc />
    public bool Update(Control existing, A2UiComponent component, DataModel dataModel, IRenderContext context)
    {
        if (existing is not Border border)
        {
            return false;
        }

        if (component.Child is not null)
        {
            Control? child = context.RenderChild(component.Child);
            if (!ReferenceEquals(border.Child, child))
            {
                if (child is not null)
                {
                    RenderContext.DetachFromParent(child);
                }

                border.Child = child;
            }

            return true;
        }

        var children = context.RenderChildren(component.Id).ToList();
        if (border.Child is StackPanel panel)
        {
            if (!LayoutHelper.SequenceReferenceEqual(panel.Children, children))
            {
                panel.Children.Clear();
                foreach (var child in children)
                {
                    RenderContext.DetachFromParent(child);
                    panel.Children.Add(child);
                }
            }

            return true;
        }

        var newPanel = new StackPanel { Classes = { "A2UiCardContent" } };
        foreach (var child in children)
        {
            RenderContext.DetachFromParent(child);
            newPanel.Children.Add(child);
        }

        border.Child = newPanel;
        return true;
    }
}

internal static class LayoutHelper
{
    /// <summary>
    /// Build the appropriate layout panel for the given orientation and justify mode.
    /// When weights are provided and any weight > 0, uses a proportional star-sized Grid.
    /// Uses Grid for spaceBetween, spaceAround, and spaceEvenly (distributes children with star-sized spacers),
    /// StackPanel for all other modes.
    /// </summary>
    public static Control BuildLayout(
        Orientation orientation,
        List<Control> children,
        string? justify,
        string? align,
        double[]? weights = null
    )
    {
        if (weights?.Any(w => w > 0) == true)
        {
            return BuildWeightedGrid(orientation, children, align, weights);
        }

        if (IsDistributedJustify(justify))
        {
            return BuildDistributedGrid(orientation, children, justify!, align);
        }

        StackPanel panel = orientation == Orientation.Horizontal
            ? new A2UiRowPanel { Orientation = Orientation.Horizontal, Classes = { "A2UiRow" } }
            : new StackPanel { Orientation = Orientation.Vertical, Classes = { "A2UiColumn" } };
        foreach (var child in children)
        {
            RenderContext.DetachFromParent(child);
            panel.Children.Add(child);
        }

        if (orientation == Orientation.Vertical)
        {
            panel.VerticalAlignment = MapMainAxis(justify);
            panel.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        else
        {
            panel.HorizontalAlignment = MapMainAxisH(justify);
            panel.VerticalAlignment = VerticalAlignment.Stretch;
        }

        ApplyCrossAxisAlignment(children, orientation, align);

        return panel;
    }

    /// <summary>
    /// Update an existing layout panel in place when the panel type matches.
    /// Returns true if updated in place, or false if the panel type changed and needs recreation.
    /// </summary>
    public static bool UpdateLayout(
        Control existing,
        Orientation orientation,
        List<Control> children,
        string? justify,
        string? align,
        double[]? weights = null
    )
    {
        bool hasWeights = weights?.Any(w => w > 0) == true;
        bool isDistributed = !hasWeights && IsDistributedJustify(justify);

        if (hasWeights)
        {
            if (existing is not Grid grid)
            {
                return false;
            }

            if (WeightedGridMatches(grid, orientation, children, weights!))
            {
                ApplyCrossAxisAlignment(children, orientation, align);
                return true;
            }

            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            PopulateWeightedGrid(grid, orientation, children, align, weights!);
            return true;
        }

        if (isDistributed)
        {
            if (existing is not Grid grid)
            {
                return false;
            }

            if (DistributedGridMatches(grid, orientation, children, justify!))
            {
                ApplyCrossAxisAlignment(children, orientation, align);
                return true;
            }

            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            PopulateDistributedGrid(grid, orientation, children, justify!, align);
            return true;
        }

        bool panelTypeMatches = orientation == Orientation.Horizontal
            ? existing is A2UiRowPanel
            : existing.GetType() == typeof(StackPanel);
        if (!panelTypeMatches || existing is not StackPanel panel || panel.Orientation != orientation)
        {
            return false;
        }

        UpdatePanelChildren(panel, children);

        if (orientation == Orientation.Vertical)
        {
            panel.VerticalAlignment = MapMainAxis(justify);
            panel.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        else
        {
            panel.HorizontalAlignment = MapMainAxisH(justify);
            panel.VerticalAlignment = VerticalAlignment.Stretch;
        }

        ApplyCrossAxisAlignment(children, orientation, align);
        return true;
    }

    internal static void UpdatePanelChildren(Panel panel, IReadOnlyList<Control> desired)
    {
        if (SequenceReferenceEqual(panel.Children, desired))
        {
            return;
        }

        if (panel.Children.Count == desired.Count && CanReplaceSlotsInPlace(panel, desired))
        {
            for (int i = 0; i < desired.Count; i++)
            {
                if (!ReferenceEquals(panel.Children[i], desired[i]))
                {
                    RenderContext.DetachFromParent(desired[i]);
                    panel.Children[i] = desired[i];
                }
            }

            return;
        }

        panel.Children.Clear();
        foreach (var child in desired)
        {
            RenderContext.DetachFromParent(child);
            panel.Children.Add(child);
        }
    }

    private static bool CanReplaceSlotsInPlace(Panel panel, IReadOnlyList<Control> desired)
    {
        for (int i = 0; i < desired.Count; i++)
        {
            if (!ReferenceEquals(panel.Children[i], desired[i]) && ReferenceEquals(desired[i].Parent, panel))
            {
                return false;
            }

            for (int j = i + 1; j < desired.Count; j++)
            {
                if (ReferenceEquals(desired[i], desired[j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    internal static bool SequenceReferenceEqual(global::Avalonia.Controls.Controls existing, IReadOnlyList<Control> desired)
    {
        if (existing.Count != desired.Count)
        {
            return false;
        }

        for (int i = 0; i < desired.Count; i++)
        {
            if (!ReferenceEquals(existing[i], desired[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsDistributedJustify(string? justify) =>
        justify is "spaceBetween" or "spaceAround" or "spaceEvenly";

    private static bool WeightedGridMatches(
        Grid grid,
        Orientation orientation,
        List<Control> children,
        double[] weights
    )
    {
        bool isHorizontal = orientation == Orientation.Horizontal;
        if (
            grid.Tag is not null
            || !grid.Classes.Contains(isHorizontal ? "A2UiWeightedRow" : "A2UiWeightedColumn")
            || !SequenceReferenceEqual(grid.Children, children)
        )
        {
            return false;
        }

        if (isHorizontal)
        {
            if (grid.RowDefinitions.Count != 0 || grid.ColumnDefinitions.Count != children.Count)
            {
                return false;
            }

            for (int i = 0; i < children.Count; i++)
            {
                double weight = i < weights.Length ? weights[i] : 0;
                GridLength expected = weight > 0 ? new GridLength(weight, GridUnitType.Star) : GridLength.Auto;
                if (grid.ColumnDefinitions[i].Width != expected || Grid.GetColumn(children[i]) != i)
                {
                    return false;
                }
            }

            return true;
        }

        if (grid.ColumnDefinitions.Count != 0 || grid.RowDefinitions.Count != children.Count)
        {
            return false;
        }

        for (int i = 0; i < children.Count; i++)
        {
            double weight = i < weights.Length ? weights[i] : 0;
            GridLength expected = weight > 0 ? new GridLength(weight, GridUnitType.Star) : GridLength.Auto;
            if (grid.RowDefinitions[i].Height != expected || Grid.GetRow(children[i]) != i)
            {
                return false;
            }
        }

        return true;
    }

    private static bool DistributedGridMatches(
        Grid grid,
        Orientation orientation,
        List<Control> children,
        string justify
    )
    {
        bool isHorizontal = orientation == Orientation.Horizontal;
        if (
            !string.Equals(grid.Tag as string, justify, StringComparison.Ordinal)
            || !grid.Classes.Contains(isHorizontal ? "A2UiDistributedRow" : "A2UiDistributedColumn")
            || !SequenceReferenceEqual(grid.Children, children)
        )
        {
            return false;
        }

        if (children.Count == 0)
        {
            return grid.ColumnDefinitions.Count == 0 && grid.RowDefinitions.Count == 0;
        }

        bool hasOuterSpacers = justify is "spaceAround" or "spaceEvenly";
        int expectedDefs = hasOuterSpacers ? (children.Count * 2) + 1 : (children.Count * 2) - 1;
        int firstOffset = hasOuterSpacers ? 1 : 0;

        if (isHorizontal)
        {
            if (grid.RowDefinitions.Count != 0 || grid.ColumnDefinitions.Count != expectedDefs)
            {
                return false;
            }

            for (int i = 0; i < children.Count; i++)
            {
                if (Grid.GetColumn(children[i]) != (i * 2) + firstOffset)
                {
                    return false;
                }
            }

            return true;
        }

        if (grid.ColumnDefinitions.Count != 0 || grid.RowDefinitions.Count != expectedDefs)
        {
            return false;
        }

        for (int i = 0; i < children.Count; i++)
        {
            if (Grid.GetRow(children[i]) != (i * 2) + firstOffset)
            {
                return false;
            }
        }

        return true;
    }

    private static Grid BuildWeightedGrid(
        Orientation orientation,
        List<Control> children,
        string? align,
        double[] weights
    )
    {
        var grid = new Grid();
        PopulateWeightedGrid(grid, orientation, children, align, weights);
        return grid;
    }

    private static void PopulateWeightedGrid(
        Grid grid,
        Orientation orientation,
        List<Control> children,
        string? align,
        double[] weights
    )
    {
        bool isHorizontal = orientation == Orientation.Horizontal;
        grid.Tag = null;
        grid.Classes.Set("A2UiWeightedRow", isHorizontal);
        grid.Classes.Set("A2UiWeightedColumn", !isHorizontal);
        grid.Classes.Set("A2UiDistributedRow", false);
        grid.Classes.Set("A2UiDistributedColumn", false);

        if (children.Count == 0)
        {
            return;
        }

        for (int i = 0; i < children.Count; i++)
        {
            double weight = i < weights.Length ? weights[i] : 0;
            var length = weight > 0 ? new GridLength(weight, GridUnitType.Star) : GridLength.Auto;

            if (isHorizontal)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(length));
            }
            else
            {
                grid.RowDefinitions.Add(new RowDefinition(length));
            }

            var child = children[i];
            if (isHorizontal)
            {
                Grid.SetColumn(child, i);
            }
            else
            {
                Grid.SetRow(child, i);
            }

            RenderContext.DetachFromParent(child);
            grid.Children.Add(child);
        }

        ApplyCrossAxisAlignment(children, orientation, align);
    }

    private static Grid BuildDistributedGrid(
        Orientation orientation,
        List<Control> children,
        string justify,
        string? align
    )
    {
        var grid = new Grid();
        PopulateDistributedGrid(grid, orientation, children, justify, align);
        return grid;
    }

    private static void PopulateDistributedGrid(
        Grid grid,
        Orientation orientation,
        List<Control> children,
        string justify,
        string? align
    )
    {
        bool isHorizontal = orientation == Orientation.Horizontal;
        grid.Tag = justify;
        grid.Classes.Set("A2UiWeightedRow", false);
        grid.Classes.Set("A2UiWeightedColumn", false);
        grid.Classes.Set("A2UiDistributedRow", isHorizontal);
        grid.Classes.Set("A2UiDistributedColumn", !isHorizontal);

        if (children.Count == 0)
        {
            return;
        }

        bool hasOuterSpacers = justify is "spaceAround" or "spaceEvenly";
        double outerStar = justify == "spaceAround" ? 0.5 : 1.0;
        int defIndex = 0;

        void AddDef(GridLength length)
        {
            if (isHorizontal)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(length));
            }
            else
            {
                grid.RowDefinitions.Add(new RowDefinition(length));
            }
        }

        if (hasOuterSpacers)
        {
            AddDef(new GridLength(outerStar, GridUnitType.Star));
            defIndex++;
        }

        for (int i = 0; i < children.Count; i++)
        {
            AddDef(GridLength.Auto);

            var child = children[i];
            if (isHorizontal)
            {
                Grid.SetColumn(child, defIndex);
            }
            else
            {
                Grid.SetRow(child, defIndex);
            }

            RenderContext.DetachFromParent(child);
            grid.Children.Add(child);
            defIndex++;

            if (i < children.Count - 1)
            {
                AddDef(new GridLength(1, GridUnitType.Star));
                defIndex++;
            }
        }

        if (hasOuterSpacers)
        {
            AddDef(new GridLength(outerStar, GridUnitType.Star));
        }

        ApplyCrossAxisAlignment(children, orientation, align);
    }

    private static void ApplyCrossAxisAlignment(List<Control> children, Orientation orientation, string? align)
    {
        if (align is null)
        {
            return;
        }

        foreach (var child in children)
        {
            if (orientation == Orientation.Horizontal)
            {
                child.VerticalAlignment = MapCrossAxisV(align);
            }
            else if (
                child is Slider
                || (child is Grid g && (g.Classes.Contains("A2UiWeightedRow") || g.Classes.Contains("A2UiDistributedRow")))
                || (child is StackPanel panel && CheckHelper.FindInner<Slider>(panel) is not null)
            )
            {
                // Keep horizontal weighted/distributed grids and slider fields full width inside aligned columns.
                child.HorizontalAlignment = HorizontalAlignment.Stretch;
            }
            else
            {
                child.HorizontalAlignment = MapCrossAxisH(align);
            }
        }
    }

    private static VerticalAlignment MapMainAxis(string? justify) =>
        justify switch
        {
            "start" => VerticalAlignment.Top,
            "center" => VerticalAlignment.Center,
            "end" => VerticalAlignment.Bottom,
            _ => VerticalAlignment.Stretch,
        };

    private static HorizontalAlignment MapMainAxisH(string? justify) =>
        justify switch
        {
            "start" => HorizontalAlignment.Left,
            "center" => HorizontalAlignment.Center,
            "end" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Stretch,
        };

    private static VerticalAlignment MapCrossAxisV(string? align) =>
        align switch
        {
            "start" => VerticalAlignment.Top,
            "center" => VerticalAlignment.Center,
            "end" => VerticalAlignment.Bottom,
            "stretch" => VerticalAlignment.Stretch,
            _ => VerticalAlignment.Stretch,
        };

    private static HorizontalAlignment MapCrossAxisH(string? align) =>
        align switch
        {
            "start" => HorizontalAlignment.Left,
            "center" => HorizontalAlignment.Center,
            "end" => HorizontalAlignment.Right,
            "stretch" => HorizontalAlignment.Stretch,
            _ => HorizontalAlignment.Stretch,
        };
}

/// <summary>
/// Horizontal <see cref="StackPanel"/> variant for A2UI <c>Row</c> layouts that constrains children
/// to finite available width (matching CSS Flexbox shrinking) so wrapping text and nested columns
/// wrap instead of overflowing and clipping at the right edge.
/// </summary>
internal sealed class A2UiRowPanel : StackPanel
{
    private const double Epsilon = 1e-6;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (this.Orientation != Orientation.Horizontal || double.IsInfinity(availableSize.Width))
        {
            return base.MeasureOverride(availableSize);
        }

        List<Control> visible = this.GetVisibleChildren();
        if (visible.Count == 0)
        {
            return default;
        }

        double spacing = this.Spacing;
        double totalSpacing = visible.Count > 1 ? spacing * (visible.Count - 1) : 0;
        double availableContentWidth = Math.Max(0, availableSize.Width - totalSpacing);

        double[] desiredWidths = new double[visible.Count];
        double totalDesired = 0;
        double maxHeight = 0;

        for (int i = 0; i < visible.Count; i++)
        {
            visible[i].Measure(new Size(availableContentWidth, availableSize.Height));
            double childWidth = visible[i].DesiredSize.Width;
            desiredWidths[i] = childWidth;
            totalDesired += childWidth;
            maxHeight = Math.Max(maxHeight, visible[i].DesiredSize.Height);
        }

        if (totalDesired <= availableContentWidth + Epsilon)
        {
            return new Size(Math.Min(availableSize.Width, totalDesired + totalSpacing), maxHeight);
        }

        double[] allocated = ComputeAllocatedWidths(desiredWidths, availableContentWidth);
        double totalAllocated = 0;
        maxHeight = 0;

        for (int i = 0; i < visible.Count; i++)
        {
            if (allocated[i] < desiredWidths[i] - Epsilon)
            {
                visible[i].Measure(new Size(allocated[i], availableSize.Height));
            }

            totalAllocated += allocated[i];
            maxHeight = Math.Max(maxHeight, visible[i].DesiredSize.Height);
        }

        return new Size(Math.Min(availableSize.Width, totalAllocated + totalSpacing), maxHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (this.Orientation != Orientation.Horizontal)
        {
            return base.ArrangeOverride(finalSize);
        }

        List<Control> visible = this.GetVisibleChildren();
        if (visible.Count == 0)
        {
            return finalSize;
        }

        double spacing = this.Spacing;
        double totalSpacing = visible.Count > 1 ? spacing * (visible.Count - 1) : 0;
        double availableContentWidth = Math.Max(0, finalSize.Width - totalSpacing);

        double[] desiredWidths = new double[visible.Count];
        double totalDesired = 0;
        for (int i = 0; i < visible.Count; i++)
        {
            desiredWidths[i] = visible[i].DesiredSize.Width;
            totalDesired += desiredWidths[i];
        }

        double[] widths = totalDesired <= availableContentWidth + Epsilon
            ? desiredWidths
            : ComputeAllocatedWidths(desiredWidths, availableContentWidth);

        double x = 0;
        for (int i = 0; i < visible.Count; i++)
        {
            double width = widths[i];
            visible[i].Arrange(new Rect(x, 0, width, finalSize.Height));
            x += width + spacing;
        }

        return finalSize;
    }

    private List<Control> GetVisibleChildren()
    {
        var visible = new List<Control>(this.Children.Count);
        foreach (Control child in this.Children)
        {
            if (child.IsVisible)
            {
                visible.Add(child);
            }
        }

        return visible;
    }

    private static double[] ComputeAllocatedWidths(double[] desiredWidths, double availableContentWidth)
    {
        int count = desiredWidths.Length;
        double[] allocated = new double[count];
        bool[] frozen = new bool[count];
        double remaining = availableContentWidth;
        int unfrozenCount = count;

        while (unfrozenCount > 0)
        {
            double fairShare = remaining / unfrozenCount;
            bool frozeAny = false;

            for (int i = 0; i < count; i++)
            {
                if (!frozen[i] && desiredWidths[i] <= fairShare)
                {
                    allocated[i] = desiredWidths[i];
                    remaining = Math.Max(0, remaining - desiredWidths[i]);
                    frozen[i] = true;
                    unfrozenCount--;
                    frozeAny = true;
                }
            }

            if (!frozeAny)
            {
                double share = Math.Max(0, remaining / unfrozenCount);
                for (int i = 0; i < count; i++)
                {
                    if (!frozen[i])
                    {
                        allocated[i] = share;
                    }
                }

                break;
            }
        }

        return allocated;
    }
}
