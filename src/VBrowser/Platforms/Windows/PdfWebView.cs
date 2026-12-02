namespace VBrowser.Platforms.Windows;

// PDFs use MAUI's standard WinUI WebView2 host. The website controller host is
// deliberately separate so its HWND layout changes cannot hide PDF rendering.
public sealed class PdfWebView : WebView { }
