(() => {
        document.addEventListener('click', event => {
            if (event.defaultPrevented) return;
            const row = event.target.closest('#branchTable tr[data-branch-edit-url]'); if (!row) return;
            if (event.target.closest('a, button, input, select, textarea')) return;
            if (window.RecordModal) window.RecordModal.open(row.dataset.branchEditUrl); else window.location.assign(row.dataset.branchEditUrl);
        });
        document.addEventListener('keydown', event => {
            const row = event.target.closest('#branchTable tr[data-branch-edit-url]'); if (!row) return;
            if (event.target !== row || !['Enter', ' '].includes(event.key)) return;
            event.preventDefault();
            if (window.RecordModal) window.RecordModal.open(row.dataset.branchEditUrl); else window.location.assign(row.dataset.branchEditUrl);
        });
})();
