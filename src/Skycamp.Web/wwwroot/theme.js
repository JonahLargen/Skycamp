// Loaded in the head so that the theme is known before the first paint.
(() => {
    const storageKey = 'skycamp.theme';
    const darkScheme = window.matchMedia('(prefers-color-scheme: dark)');

    const read = () => {
        try {
            return localStorage.getItem(storageKey) ?? 'system';
        } catch {
            return 'system';
        }
    };

    const apply = mode => {
        if (mode === 'system') {
            document.documentElement.removeAttribute('data-theme');
        } else {
            document.documentElement.dataset.theme = mode;
        }

        const resolved = mode === 'system' ? (darkScheme.matches ? 'dark' : 'light') : mode;
        document.querySelector('fluent-design-theme')?.setAttribute('mode', resolved);
    };

    window.skycampTheme = {
        get: read,
        set: mode => {
            try {
                localStorage.setItem(storageKey, mode);
            } catch {
                // Without storage the choice lasts until the next load.
            }

            apply(mode);
        }
    };

    apply(read());
    darkScheme.addEventListener('change', () => apply(read()));
    document.addEventListener('DOMContentLoaded', () => apply(read()));
})();
