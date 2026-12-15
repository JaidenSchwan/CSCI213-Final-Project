(() => {
    const key = "greenlawn-theme";
    const system = window.matchMedia("(prefers-color-scheme: dark)");
    let preference;
    try {
        preference = localStorage.getItem(key);
    } catch {
        // Storage may be blocked. Keep the selection for this page.
    }

    function applyTheme() {
        const dark = preference === "dark" || (preference !== "light" && system.matches);
        document.documentElement.dataset.bsTheme = dark ? "dark" : "light";
        document.getElementById("theme-toggle")?.setAttribute("aria-pressed", String(dark));
    }

    // Set the palette before styles load, then sync the button after Blazor navigation.
    applyTheme();
    system.addEventListener("change", applyTheme);
    document.addEventListener("DOMContentLoaded", () => {
        applyTheme();
        window.Blazor?.addEventListener("enhancedload", applyTheme);
    });
    document.addEventListener("click", event => {
        if (!event.target.closest("#theme-toggle")) return;
        preference = document.documentElement.dataset.bsTheme === "dark" ? "light" : "dark";
        applyTheme();
        try {
            localStorage.setItem(key, preference);
        } catch {
            // The toggle still works without persistent storage.
        }
    });
})();
