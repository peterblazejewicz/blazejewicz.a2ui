using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Blazejewicz.A2Ui.Avalonia.Controls;
using Blazejewicz.A2Ui.Core;
using Blazejewicz.A2Ui.Core.Actions;
using Blazejewicz.A2Ui.Core.Bindings;
using Blazejewicz.A2Ui.Core.Children;
using Blazejewicz.A2Ui.Core.Components;
using Blazejewicz.A2Ui.Core.Surfaces;
using Blazejewicz.A2Ui.Core.Versioning;
using Xunit;

namespace Blazejewicz.A2Ui.Avalonia.Tests.E2E;

[Trait("Category", "NightlySkia")]
public sealed class AvaloniaSkiaFrameSmokeTests
{
    [AvaloniaFact]
    public void GalleryCardFormSurface_CapturesRenderedFrame_WhenSkiaDrawingIsEnabled()
    {
        var manager = new SurfaceManager();
        manager.Process(
            new A2UiOperation.CreateSurface
            {
                SurfaceId = "skia-smoke-card",
                CatalogId = A2UiProtocol.BasicCatalogIdV10,
                Version = A2UiProtocolVersion.V10,
            }
        );
        Surface surface = Assert.IsType<Surface>(manager.GetSurface("skia-smoke-card"));
        manager.Process(
            new A2UiOperation.UpdateComponents
            {
                SurfaceId = surface.SurfaceId,
                Components =
                [
                    new CardComponent
                    {
                        Id = "root",
                        Child = "card_col",
                    },
                    new ColumnComponent
                    {
                        Id = "card_col",
                        Children = ChildList.FromIds(["title_txt", "subtitle_txt", "email_input", "agree_box", "cta_btn"]),
                    },
                    new TextComponent
                    {
                        Id = "title_txt",
                        Variant = "body",
                        Text = DynamicValue.FromString("Newsletter Sign-Up"),
                    },
                    new TextComponent
                    {
                        Id = "subtitle_txt",
                        Variant = "caption",
                        Text = DynamicValue.FromString("Receive release notes and protocol updates."),
                    },
                    new TextFieldComponent
                    {
                        Id = "email_input",
                        Label = DynamicValue.FromString("Email address"),
                        Value = DynamicValue.FromPath("/email"),
                    },
                    new CheckBoxComponent
                    {
                        Id = "agree_box",
                        Label = DynamicValue.FromString("Send monthly summary"),
                        Value = DynamicValue.FromPath("/monthly"),
                    },
                    new ButtonComponent
                    {
                        Id = "cta_btn",
                        Variant = "primary",
                        Text = DynamicValue.FromString("Subscribe"),
                        Action = ComponentAction.FromEvent(new ActionEvent { Name = "subscribe" }),
                    },
                ],
            }
        );

        using var surfaceHost = new A2UiSurface { Surface = surface };
        var window = new Window { Width = 640, Height = 480, Content = surfaceHost };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            using WriteableBitmap? frame = window.CaptureRenderedFrame();
            if (frame is null)
            {
                Assert.Skip(
                    "Headless Skia drawing is disabled in TestApp "
                        + "(AvaloniaHeadlessPlatformOptions.UseHeadlessDrawing defaults to true without .UseSkia())."
                );
            }
            else
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
            }
        }
        finally
        {
            window.Close();
        }
    }
}
