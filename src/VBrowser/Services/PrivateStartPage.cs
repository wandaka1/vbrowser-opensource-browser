namespace VBrowser.Services;

// Self-contained start page: no network requests or saved normal-browser preferences.
internal static class PrivateStartPage
{
    internal static string Html(byte[] logo) => """
        <!doctype html><html lang="en"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1">
        <meta name="color-scheme" content="dark"><title>New tab</title>
        <style>
        *{box-sizing:border-box}html,body{margin:0;min-height:100%;background:#11151e;color:#eef2fb;font-family:system-ui,'Segoe UI',sans-serif}
        body{min-height:100vh;display:grid;place-items:center;padding:40px 24px}
        main{width:min(100%,540px);text-align:center}img{width:68px;height:68px;object-fit:contain;margin-bottom:24px}
        .badge{display:block;width:fit-content;margin:0 auto 18px;padding:6px 12px;border:1px solid #394254;border-radius:30px;font-size:12px;color:#bbc9e1;letter-spacing:.03em}
        h1{font-size:clamp(26px,5vw,34px);font-weight:600;letter-spacing:-.04em;margin:0 0 14px}
        p{color:#aab5c9;font-size:14px;line-height:1.75;margin:0 auto;max-width:440px}
        .note{margin:30px 0 20px;padding:20px 24px;text-align:left;border:1px solid #2a3242;border-radius:16px;background:#181e2a}
        .note strong{display:block;color:#e4eaf7;font-size:14px;font-weight:500;margin-bottom:6px}
        footer{color:#8592aa;font-size:12px;line-height:1.7}footer span{display:block;margin-top:8px}
        @media(max-height:500px){body{padding:24px}img{width:44px;height:44px;margin-bottom:12px}.note{margin:16px 0;padding:14px}}
        </style></head><body><main>
        <img alt="VBrowser" src="data:image/png;base64,LOGO">
        <span class="badge">Private session</span><h1>A fresh start, every time.</h1>
        <p>Search or enter a website in the address bar above.</p>
        <div class="note"><strong>Your browsing stays in this session.</strong>
        <p>History, cookies and website data are discarded when you close the last private tab. Your regular browsing stays separate.</p></div>
        <footer>Websites and your network can still see your activity.
        <span>Downloaded files remain on your device. App installation is unavailable here.</span></footer>
        </main></body></html>
        """.Replace("LOGO",Convert.ToBase64String(logo));
}
