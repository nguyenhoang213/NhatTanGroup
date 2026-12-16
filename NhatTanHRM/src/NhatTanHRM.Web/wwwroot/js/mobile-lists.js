(() => {
    const mobile = matchMedia('(max-width: 767.98px)');
    function prepare(table) {
        const headers = table.tHead?.rows[0]?.cells;
        if (!headers || table.tHead.rows.length !== 1) return;
        const labels = Array.from(headers, th => th.textContent.trim() || 'Thao tác');
        function label(row) {
            if (row.cells.length !== labels.length) return;
            Array.from(row.cells).forEach((cell, i) => {
                cell.dataset.mobileLabel = labels[i];
                if (/^stt$/iu.test(labels[i])) cell.dataset.mobileOrdinal = '';
                if (/^(họ và tên|họ tên|tên đăng nhập)$/iu.test(labels[i])) cell.dataset.mobileIdentity = '';
                if (/^(mã nhân viên|mã nv)$/iu.test(labels[i])) cell.dataset.mobileCode = '';
                if (/^trạng thái$/iu.test(labels[i])) cell.dataset.mobileStatus = '';
            });
        }
        for (const body of table.tBodies) {
            Array.from(body.rows).forEach(label);
            new MutationObserver(changes => {
                for (const change of changes)
                    for (const node of change.addedNodes)
                        if (node instanceof HTMLTableRowElement) label(node);
            }).observe(body, { childList: true });
        }
        table.classList.add('mobile-cards-ready');
    }
    function init() {
        if (mobile.matches)
            document.querySelectorAll('[data-mobile-list]:not(.mobile-cards-ready)').forEach(prepare);
    }
    mobile.addEventListener('change', init);
    document.addEventListener('mobile-lists:refresh', init);
    init();
})();
