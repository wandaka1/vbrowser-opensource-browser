namespace VBrowser;

internal sealed class InstallAppGlyph : Microsoft.Maui.Graphics.IDrawable
{
    internal bool OpenApp { get; set; }
    internal bool Busy { get; set; }
    public void Draw(Microsoft.Maui.Graphics.ICanvas canvas, Microsoft.Maui.Graphics.RectF bounds)
    {
        canvas.StrokeColor = canvas.FillColor = Services.BrowserTheme.Color("TextSecondary");
        canvas.StrokeSize = 1.5f;
        canvas.StrokeLineCap = Microsoft.Maui.Graphics.LineCap.Round;
        canvas.StrokeLineJoin = Microsoft.Maui.Graphics.LineJoin.Round;
        canvas.DrawRoundedRectangle(1.5f, 2.5f, 17, 12, 2);
        canvas.DrawLine(10, 14.5f, 10, 18);
        canvas.DrawLine(7, 18, 13, 18);
        if (Busy) {
            foreach (var x in new[] { 6f, 9.5f, 13f }) canvas.FillCircle(x, 8.5f, .8f);
        } else if (OpenApp) {
            canvas.DrawLine(7, 11, 13, 5);
            canvas.DrawLine(8, 5, 13, 5);
            canvas.DrawLine(13, 5, 13, 10);
        } else {
            canvas.DrawLine(10, 5, 10, 11);
            canvas.DrawLine(7, 8, 10, 11);
            canvas.DrawLine(13, 8, 10, 11);
        }
    }
}
