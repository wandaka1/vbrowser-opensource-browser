using Android.Graphics;
using View = Microsoft.Maui.Controls.WebView;

namespace VBrowser.Platforms.Android;

// Small, memory-only page previews. Never write browsing screenshots to disk.
internal sealed class TabPreviewCache
{
    internal sealed record Preview(byte[]? Image, byte[]? Icon, long Used);
    readonly Dictionary<View, Preview> entries = [];
    long sequence;
    internal Preview? Get(View view) => entries.GetValueOrDefault(view);
    internal void Remove(View view) => entries.Remove(view);
    internal void Clear() => entries.Clear();

    internal void SetIcon(View view, Bitmap? icon)
    {
        if (icon is null) return;
        try {
            using var stream = new MemoryStream();
            if (Math.Max(icon.Width, icon.Height) > 64) {
                var scale = 64d / Math.Max(icon.Width, icon.Height);
                using var small = Bitmap.CreateScaledBitmap(icon, Math.Max(1, (int)(icon.Width * scale)), Math.Max(1, (int)(icon.Height * scale)), true);
                small?.Compress(Bitmap.CompressFormat.Png!, 100, stream);
            } else icon.Compress(Bitmap.CompressFormat.Png!, 100, stream);
            entries[view] = new(Get(view)?.Image, stream.ToArray(), ++sequence);
            Trim();
        } catch (Exception) { /* Missing or late favicons use the brand fallback. */ }
    }

    void Trim()
    {
        while (entries.Count > 24 || entries.Values.Sum(value => (value.Image?.Length ?? 0) + (value.Icon?.Length ?? 0)) > 4 * 1024 * 1024)
            entries.Remove(entries.MinBy(pair => pair.Value.Used).Key);
    }
}
