using System.Runtime.InteropServices;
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

namespace Blazejewicz.A2Ui.Avalonia.VisualTests;

[Trait("Category", "Visual")]
public sealed class AvaloniaSkiaFrameSmokeTests
{
    [AvaloniaFact]
    public void GalleryCardFormSurface_CapturesNonBlankRenderedFrame_WithSkiaDrawingEnabled()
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
            Assert.NotNull(frame);
            Assert.True(frame.PixelSize.Width > 0);
            Assert.True(frame.PixelSize.Height > 0);
            Assert.True(HasNonUniformPixels(frame), "Captured Skia frame appears blank/uniform.");
        }
        finally
        {
            window.Close();
        }
    }

    internal static bool HasNonUniformPixels(WriteableBitmap bitmap)
    {
        using var fb = bitmap.Lock();
        int widthBytes = fb.Size.Width * 4;
        if (widthBytes < 4 || fb.Size.Height <= 0 || fb.RowBytes < widthBytes)
        {
            return false;
        }

        byte[] row = new byte[widthBytes];
        byte[] firstPixel = new byte[4];
        for (int y = 0; y < fb.Size.Height; y++)
        {
            Marshal.Copy(fb.Address + (y * fb.RowBytes), row, 0, widthBytes);
            if (y == 0)
            {
                Array.Copy(row, 0, firstPixel, 0, 4);
            }

            for (int x = 0; x < widthBytes; x += 4)
            {
                if (row[x] != firstPixel[0]
                    || row[x + 1] != firstPixel[1]
                    || row[x + 2] != firstPixel[2]
                    || row[x + 3] != firstPixel[3])
                {
                    return true;
                }
            }
        }

        return false;
    }
}
