(() => {
    const page = document.querySelector('.wm-page[data-space]');
    if (!page) return;
    const storageKey = key => `wm-group:${page.dataset.userId}:${page.dataset.space}:${page.querySelector('#wmTableOptions')?.dataset.workspaceId || ''}:${page.dataset.groupBy}:${key}`;
    function restoreGroups() {
        for (const group of page.querySelectorAll('[data-display-group]')) {
            try {
                const saved = localStorage.getItem(storageKey(group.dataset.displayGroup));
                if (saved !== null) group.open = saved === 'open';
            } catch { /* Storage can be disabled; AJAX still retains the current state. */ }
        }
        const select = page.querySelector('[data-personal-grouping]');
        if (select) select.value = page.dataset.groupBy;
    }
    page.addEventListener('toggle', event => {
        const group = event.target;
        if (!group.matches('[data-display-group]')) return;
        try { localStorage.setItem(storageKey(group.dataset.displayGroup), group.open ? 'open' : 'closed'); } catch {}
    }, true);
    restoreGroups();
    document.addEventListener('work-list-refreshed', restoreGroups);
    let busy = false;
    page.addEventListener('change', async event => {
        const select = event.target.closest('[data-personal-grouping]');
        if (!select || busy) return;
        const previous = page.dataset.groupBy;
        const options = page.querySelector('#wmTableOptions');
        const message = page.querySelector('.wm-grouping-message');
        const url = new URL(page.dataset.listUrl || location.href, location.origin);
        url.searchParams.set('groupBy', select.value);
        url.searchParams.set('page', '1');
        busy = true; select.disabled = true;
        if (message) { message.textContent = ''; message.classList.add('visually-hidden'); }
        try {
            if (options?.dataset.canSave === 'true') {
                // Merge only grouping into the existing saved filters. Changing grouping must not save a search term.
                const filters = JSON.parse(options.dataset.filters || '{}');
                filters.groupBy = select.value;
                const data = new FormData();
                data.set('__RequestVerificationToken', page.querySelector('#wmKanbanToken input').value);
                data.set('tab', options.dataset.tab); data.set('view', options.dataset.view);
                data.set('workspaceId', options.dataset.workspaceId || ''); data.set('rowVersion', options.dataset.version || '');
                data.set('filterJson', JSON.stringify(filters)); data.set('columnsJson', options.dataset.columns);
                const response = await fetch(options.dataset.saveUrl, {method:'POST', body:data, credentials:'same-origin'});
                if (!response.ok || response.redirected) throw new Error(response.status === 409 ? 'Tùy chọn vừa thay đổi ở phiên khác. Hãy tải lại trang.' : 'Không lưu được cách phân nhóm. Vui lòng thử lại.');
                options.dataset.version = (await response.json()).rowVersion;
                options.dataset.filters = JSON.stringify(filters);
            }
            await window.refreshWorkList(url, true);
        } catch (error) {
            select.value = previous;
            if (message) { message.textContent = error.message; message.classList.remove('visually-hidden'); }
        } finally { busy = false; select.disabled = false; }
    });
})();
