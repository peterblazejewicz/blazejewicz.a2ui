// Standalone static playground bootstrapper (no backend dependency).
Blazor.start({
    environment: "StandalonePlayground"
});

// The base address is "./", so a plain "#main" would leave a page that was opened by file name or with a query.
document.querySelector(".site-skip-link").href = `${window.location.href.split("#")[0]}#main`;
