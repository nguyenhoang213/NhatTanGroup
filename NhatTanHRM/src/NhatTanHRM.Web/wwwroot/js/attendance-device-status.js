(() => {
    const script = document.querySelector('script[data-status-url]');
    const cells = document.querySelectorAll('[data-isup-device-id]');
    if (!script || !cells.length) return;

    let pending = false;
    async function refresh() {
        if (pending || document.hidden) return;
        pending = true;
        try {
            const response = await fetch(script.dataset.statusUrl, {
                credentials: 'same-origin', cache: 'no-store', headers: { Accept: 'application/json' }
            });
            if (!response.ok) return;
            const statuses = new Map((await response.json()).map(item => [String(item.id), item]));
            for (const cell of cells) {
                const status = statuses.get(cell.dataset.isupDeviceId);
                if (!status || !status.configured && status.isActive !== false) continue;
                const badge = cell.querySelector('.badge');
                const time = cell.querySelector('.small');
                if (!badge || !time) continue;
                const online = status.isActive !== false && status.online;
                badge.classList.toggle('text-bg-success', online);
                badge.classList.toggle('text-bg-secondary', !online);
                badge.textContent = status.isActive === false ? 'Dừng hoạt động' : online ? 'Đang kết nối' : status.known ? 'Mất kết nối' : 'Chưa xác định';
                time.textContent = status.lastSeen;
            }
        } catch {
            // Keep the last known state until the next successful request.
        } finally {
            pending = false;
        }
    }

    document.addEventListener('visibilitychange', () => { if (!document.hidden) void refresh(); });
    window.setInterval(refresh, 15000);
    void refresh();
})();
