const dialog = document.getElementById('components-reconnect-modal');

dialog.addEventListener('components-reconnect-state-changed', event => {
    switch (event.detail.state) {
        case 'show':
            dialog.showModal();
            break;
        case 'hide':
            dialog.close();
            break;
        case 'failed':
            document.addEventListener('visibilitychange', retryWhenVisible);
            break;
        case 'rejected':
            location.reload();
            break;
    }
});

dialog.addEventListener('cancel', event => event.preventDefault());

dialog.addEventListener('click', event => {
    switch (event.target.dataset.reconnect) {
        case 'retry':
            retry();
            break;
        case 'reload':
            location.reload();
            break;
        case 'resume':
            resume();
            break;
    }
});

async function retry() {
    document.removeEventListener('visibilitychange', retryWhenVisible);

    try {
        // False means that the server was reached but no longer has the circuit.
        if (!await Blazor.reconnect() && !await Blazor.resumeCircuit()) {
            location.reload();
        }
    } catch {
        document.addEventListener('visibilitychange', retryWhenVisible);
    }
}

async function resume() {
    if (!await Blazor.resumeCircuit()) {
        location.reload();
    }
}

async function retryWhenVisible() {
    if (document.visibilityState === 'visible') {
        await retry();
    }
}
