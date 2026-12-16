/* Keep each payroll tab mounted: switching tabs never destroys an editor. */
(() => {
    'use strict';
    const scripts = new Map();
    async function loadScript(src) {
        const url = new URL(src, location.origin);
        if (url.origin !== location.origin || [...document.scripts].some(s => s.src === url.href)) return;
        if (!scripts.has(url.href)) scripts.set(url.href, new Promise((resolve, reject) => {
            const node = document.createElement('script'); node.src = url.href;
            node.onload = resolve; node.onerror = () => { scripts.delete(url.href); node.remove(); reject(new Error('Không tải được thành phần giao diện.')); };
            document.body.append(node);
        }));
        await scripts.get(url.href);
    }
    document.querySelectorAll('[data-module-workspace]').forEach(root => {
        const primary = root.querySelector('[data-workspace-primary]'), tabs = root.querySelector('.ui-workspace-tabs');
        const panels = new Map(); let request;
        const notice = document.createElement('div'); notice.setAttribute('role', 'status'); tabs.after(notice);
        async function load(panel, url) {
            const response = await fetch(url, { cache: 'no-store', headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (!response.ok || response.redirected) throw new Error('Không tải được nội dung. Kiểm tra quyền và phiên đăng nhập.');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const content = page.querySelector('[data-workspace-primary]');
            if (!content) throw new Error('Không đọc được nội dung. Mở liên kết trực tiếp để tiếp tục.');
            window.PageMessages?.take(page);
            for (const style of page.querySelectorAll('link[rel="stylesheet"]')) {
                const href = new URL(style.getAttribute('href'), location.origin).href;
                if (new URL(href).origin === location.origin && ![...document.styleSheets].some(s => s.href === href)) { style.href = href; document.head.append(style); }
            }
            const files = [...page.querySelectorAll('script[src]')].map(s => s.getAttribute('src')).filter(s => /\/js\/(?:payroll-(?:batch|setup|settlement)|salary-inline)\.js/.test(s));
            panel.replaceChildren(...content.childNodes); panel.dataset.workspaceUrl = url;
            panel.workspaceRefresh = async (refreshUrl = panel.dataset.workspaceUrl) => {
                const next = document.createElement('section'); next.dataset.workspacePanel = '';
                await load(next, refreshUrl);
                panels.set(panel.dataset.workspaceKey, next); next.dataset.workspaceKey = panel.dataset.workspaceKey;
                panel.replaceWith(next); panel = next;
            };
            for (const src of files) await loadScript(src);
            window.AppForms?.mount(panel);
            window.LookupSelect?.mount(panel);
        }
        root.addEventListener('click', async event => {
            const link = event.target.closest('[data-workspace-link]');
            if (!link || !tabs.contains(link) || event.ctrlKey || event.metaKey || event.shiftKey) return;
            // The original tab is always kept in the DOM, including its draft values.
            event.preventDefault();
            const url = new URL(link.href);
            for (const name of ['month','year','branchId']) {
                const field = primary.querySelector('[name="' + name + '"]');
                if(field) url.searchParams.set(name, field.value);
            }
            const key = url.pathname + url.search;
            notice.textContent = 'Đang tải…';
            try {
                const ticket = request = {};
                const original = link.getAttribute('aria-current') === 'page';
                let panel = original ? primary : panels.get(key);
                if (!panel) {
                    panel = document.createElement('section'); panel.dataset.workspacePanel = ''; panel.dataset.workspaceKey = key;
                    await load(panel, url.href); panels.set(key, panel); root.append(panel);
                }
                if (request !== ticket) return;
                primary.hidden = panel !== primary; panels.forEach(p => p.hidden = p !== panel);
                tabs.querySelectorAll('.nav-link').forEach(a => { a.classList.toggle('active', a === link); a.setAttribute('aria-selected', String(a === link)); });
                notice.textContent = ''; notice.className = '';
            } catch (error) { notice.textContent = error.message; notice.className = 'alert alert-danger'; }
        });
        root.addEventListener('submit', async event => {
            const form = event.target, panel = form.closest('[data-workspace-panel]');
            if (!panel || form.method.toLowerCase() !== 'get') return;
            event.preventDefault(); event.stopImmediatePropagation();
            const drafts = [...panel.querySelectorAll('.payroll-amount,.salary-inline-value')].some(input => input.value !== input.defaultValue);
            if (drafts && !confirm('Bạn có thay đổi chưa lưu. Đổi bộ lọc và bỏ các thay đổi này?')) return;
            const url = new URL(form.getAttribute('action') || panel.dataset.workspaceUrl, location.origin);
            new FormData(form).forEach((value, key) => url.searchParams.set(key, value));
            try { await panel.workspaceRefresh(url.href); } catch (error) { notice.textContent = error.message; }
        }, true);
    });
})();
