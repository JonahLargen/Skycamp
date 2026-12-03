// Dragging runs in the browser and tells the server only where the card was dropped.
export function connect(root, board) {
    const controller = new AbortController();
    const listen = (type, handler) => root.addEventListener(type, handler, { signal: controller.signal });
    let card = null;

    const clear = () => {
        root.querySelectorAll('[data-drop]').forEach(element => element.removeAttribute('data-drop'));
        root.querySelectorAll('[data-over]').forEach(element => element.removeAttribute('data-over'));
    };

    const place = event => {
        const column = event.target.closest('[data-column-id]');

        if (!card || !column || (column.dataset.full && !column.contains(card))) {
            return null;
        }

        const list = column.querySelector('[data-cards]');
        const others = [...list.children].filter(item => !item.contains(card));
        const next = others.findIndex(item => {
            const box = item.getBoundingClientRect();
            return event.clientY < box.top + box.height / 2;
        });

        return { column, list, next: others[next], index: next < 0 ? others.length : next };
    };

    listen('dragstart', event => {
        card = event.target.closest('[data-card-id]');
        card?.classList.add('dragging');
        event.dataTransfer.effectAllowed = 'move';
        event.dataTransfer.setData('text/plain', card?.textContent.trim() ?? '');
    });

    listen('dragover', event => {
        const target = place(event);
        clear();

        if (target) {
            event.preventDefault();
            target.column.setAttribute('data-over', 'true');
            (target.next ?? target.list).setAttribute('data-drop', target.next ? 'before' : 'end');
        }
    });

    listen('drop', event => {
        const target = place(event);

        if (target) {
            event.preventDefault();
            board.invokeMethodAsync('DropAsync', card.dataset.cardId, target.column.dataset.columnId, target.index);
        }
    });

    listen('dragend', () => {
        card?.classList.remove('dragging');
        card = null;
        clear();
    });

    root.dataset.ready = 'true';

    return { dispose: () => controller.abort() };
}

// A moved card is a new element in its column.
export function focusCard(root, cardId) {
    root.querySelector(`[data-card-id="${cardId}"] [popovertarget]`)?.focus();
}
