(() => {
    const oneYear = 60 * 60 * 24 * 365;

    const setCookie = (name, value) => {
        document.cookie = `${name}=${encodeURIComponent(value)}; path=/; max-age=${oneYear}; samesite=lax`;
    };

    const timeZone = () => Intl.DateTimeFormat().resolvedOptions().timeZone;

    window.skycamp = {
        timeZone,
        rememberWorkspace: id => setCookie('skycamp.workspace', id),
        // Fluent focuses the first focusable element of a dialog when it opens, so this waits for the next frame. Someone
        // who already went to a field keeps it.
        focusDialog: () => requestAnimationFrame(() => {
            if (!document.activeElement?.matches('fluent-dialog :is(input, select, textarea)')) {
                document.querySelector('fluent-dialog:last-of-type [autofocus]')?.focus();
            }
        }),
        focusHeading: () => {
            const heading = document.querySelector('h1');
            heading?.setAttribute('tabindex', '-1');
            heading?.focus();
        },
        focusInvalid: () => document.querySelector('[aria-invalid="true"]')?.focus(),
        copy: async text => {
            try {
                await navigator.clipboard.writeText(text);
                return true;
            } catch {
                return false;
            }
        }
    };

    // Lets the server render dates in the zone of the browser.
    setCookie('skycamp.timezone', timeZone());

    document.addEventListener('click', event => {
        const skipLink = event.target.closest('[data-skip-link]');

        if (skipLink) {
            event.preventDefault();
            document.getElementById('main').focus();
        }

        event.target.closest('[role^="menuitem"], [data-drawer] a')?.closest('[popover]')?.hidePopover();
    });

    const menuItems = menu => [...menu.querySelectorAll('[role^="menuitem"]:not(:disabled)')];

    const position = menu => {
        const trigger = document.querySelector(`[popovertarget="${menu.id}"]`).getBoundingClientRect();
        const size = menu.getBoundingClientRect();
        const gap = 4;
        const left = menu.dataset.menu === 'end' ? trigger.right - size.width : trigger.left;
        const fitsBelow = trigger.bottom + gap + size.height <= window.innerHeight;

        menu.style.left = `${Math.max(gap, Math.min(left, window.innerWidth - size.width - gap))}px`;
        menu.style.top = `${Math.max(gap, fitsBelow ? trigger.bottom + gap : trigger.top - gap - size.height)}px`;
    };

    // The toggle event does not bubble.
    document.addEventListener('toggle', event => {
        const menu = event.target;

        if (menu.matches?.('[data-menu]') && event.newState === 'open') {
            position(menu);
            menuItems(menu)[0]?.focus();
        }
    }, true);

    const closeMenus = () => document.querySelectorAll('[data-menu]:popover-open').forEach(menu => menu.hidePopover());
    window.addEventListener('resize', closeMenus);

    document.addEventListener('keydown', event => {
        const menu = event.target.closest?.('[data-menu]');

        if (!menu) {
            return;
        }

        const items = menuItems(menu);
        const current = items.indexOf(document.activeElement);
        const next = {
            ArrowDown: (current + 1) % items.length,
            ArrowUp: (current - 1 + items.length) % items.length,
            Home: 0,
            End: items.length - 1
        }[event.key];

        if (next !== undefined) {
            event.preventDefault();
            items[next]?.focus();
        } else if (event.key === 'Tab') {
            menu.hidePopover();
        }
    });
})();
