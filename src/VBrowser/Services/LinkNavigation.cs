namespace VBrowser.Services;

// A search preference, not a blanket override of target=_blank or window.open.
internal static class LinkNavigation
{
    internal const string SearchScript = """
    (() => {
      if (window !== top || window.__vbrowserSearchLinks) return;
      if (!/(^|\.)bing\.com$/i.test(location.hostname) || location.pathname !== '/search') return;
      window.__vbrowserSearchLinks = true;
      document.addEventListener('click', e => {
        if (!e.isTrusted || e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        const a = e.composedPath().find(n => n instanceof HTMLAnchorElement);
        if (!a || !a.closest('#b_results .b_algo') || a.hasAttribute('download')) return;
        const u = new URL(a.href, location.href);
        if (u.protocol !== 'https:' && u.protocol !== 'http:') return;
        e.preventDefault(); e.stopImmediatePropagation();
        location.assign(u.href);
      }, true);
    })();
    """;
}
