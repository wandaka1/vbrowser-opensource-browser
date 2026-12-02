namespace VBrowser;

internal sealed class ZoomGlyph : Microsoft.Maui.Graphics.IDrawable
{
    public void Draw(Microsoft.Maui.Graphics.ICanvas canvas, Microsoft.Maui.Graphics.RectF bounds)
    {
        canvas.StrokeColor = Services.BrowserTheme.Color("TextSecondary");
        canvas.StrokeSize = 1.5f;
        canvas.DrawEllipse(2, 1, 9, 9);
        canvas.DrawLine(10, 9, 14, 14);
    }
}
