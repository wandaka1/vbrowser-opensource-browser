namespace VBrowser;

// Indeterminate feedback tied to navigation, without implying a download percentage.
sealed class LoadingRing : Microsoft.Maui.Graphics.IDrawable
{
    public void Draw(Microsoft.Maui.Graphics.ICanvas canvas, Microsoft.Maui.Graphics.RectF dirtyRect)
    {
        canvas.StrokeSize = 2;
        canvas.StrokeLineCap = Microsoft.Maui.Graphics.LineCap.Round;
        string[] colors = ["#168BFF", "#7765EF", "#EA5C98"];
        for (var i = 0; i < colors.Length; i++)
        {
            canvas.StrokeColor = Microsoft.Maui.Graphics.Color.FromArgb(colors[i]);
            canvas.DrawArc(2, 2, 20, 20, i * 100, i * 100 + 76, false, false);
        }
    }
}
