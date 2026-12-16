(() => {
    'use strict';
    const board = document.querySelector('#scheduleBoard');
    const host = document.querySelector('#scheduleReviews');
    if (!board || !host) return;
    const labels = {1: 'Lịch nháp', 2: 'Chờ duyệt', 3: 'Đã duyệt · chưa công khai', 4: 'Đã công khai', 5: 'Đã trả lại / hủy'};
    const actions = {submit: 'Duyệt cấp 1', approve: 'Duyệt', reject: 'Trả lại chỉnh sửa', confirmDirect: 'Duyệt cấp 2', publish: 'Công khai lịch', discard: 'Hủy bản nháp', revise: 'Sửa', withdraw: 'Thu hồi lịch đã gửi'};
    const token = board.querySelector('[name="__RequestVerificationToken"]').value;
    let version = 0;
    const expanded = new Set(Array.isArray(window.history.state?.scheduleReviewDetails) ? window.history.state.scheduleReviewDetails : []);
    function rememberDetails(node, key) {
        node.open = expanded.has(key);
        node.addEventListener('toggle', () => {
            if (!node.isConnected) return;
            if (node.open) expanded.add(key); else expanded.delete(key);
            window.history.replaceState({...window.history.state, scheduleReviewDetails: [...expanded]}, '', location.href);
        });
    }
    function element(tag, text, css) {
        const node = document.createElement(tag);
        if (text !== undefined) node.textContent = text;
        if (css) node.className = css;
        return node;
    }
    function describe(row) {
        if (!row) return 'Không có lịch';
        if (row.isDayOff) return 'Ngày nghỉ';
        let name = row.workShiftId ? 'Ca #' + row.workShiftId : 'Ca tùy chỉnh';
        try { name = JSON.parse(row.configuration)?.name || name; } catch { /* Older rows retain their shift identifier. */ }
        return name + (row.note ? ' · ' + row.note : '');
    }
    async function load() {
        const current = ++version;
        const branch = document.querySelector('#scheduleFilters [name=branchId]').value;
        try {
            const response = await fetch(board.dataset.reviews + (branch ? '?branchId=' + encodeURIComponent(branch) : ''), {headers: {'X-Requested-With': 'XMLHttpRequest'}});
            if (!response.ok || response.redirected) throw new Error('Không tải được trạng thái duyệt lịch.');
            const rows = await response.json();
            if (current !== version) return;
            host.replaceChildren();
            const completed = rows.filter(row => row.status === 4 || row.status === 5 && row.actions.length === 0);
            const pending = rows.length - completed.length;
            const summary = document.querySelector('#scheduleReviewSummary');
            if (summary) summary.textContent = pending ? `· ${pending} đợt cần theo dõi` : '· Không có lịch chờ xử lý';
            let history;
            if (completed.length) {
                history = element('details', undefined, 'schedule-review-history');
                rememberDetails(history, 'history');
                history.append(element('summary', `Lịch sử đã xử lý (${completed.length})`, 'small text-muted'));
            }
            if (!rows.length) host.append(element('p', 'Chưa có bản nháp hoặc lịch gửi duyệt.', 'text-muted mb-0'));
            for (const row of rows) {
                const card = element('article', undefined, 'schedule-review-row border rounded p-2 mb-2');
                const header = element('div', undefined, 'd-flex flex-wrap justify-content-between gap-2');
                const title = element('div', undefined, 'd-flex flex-wrap align-items-center gap-2');
                title.append(element('strong', row.branchName + ' · #' + row.id));
                title.append(element('div', labels[row.status] + ' · ' + row.count + ' thay đổi' + (row.status === 2 ? ' · Cấp ' + row.step : ''), 'small text-muted'));
                header.append(title);
                const buttons = element('div', undefined, 'd-flex flex-wrap gap-2 align-items-start');
                for (const action of row.actions) {
                    const title = action === 'approve' ? 'Duyệt cấp ' + (row.step === 1 ? 1 : 2) : actions[action];
                    const button = element('button', title, 'btn btn-sm ' + (action === 'publish' ? 'btn-danger' : 'btn-outline-secondary'));
                    button.type = 'button';
                    button.addEventListener('click', async () => {
                        let note = null;
                        if (action === 'reject' || action === 'withdraw') {
                            note = window.prompt(action === 'reject' ? 'Lý do trả lịch để chi nhánh chỉnh sửa:' : 'Lý do thu hồi lịch đã gửi:');
                            if (!note?.trim()) return;
                        }
                        if (action === 'publish' && !window.confirm('Công khai toàn bộ ' + row.count + ' thay đổi lịch của ' + row.branchName + ' và tự gửi thông báo cho nhân viên liên quan?')) return;
                        if (action === 'discard' && !window.confirm('Hủy bản nháp này? Lịch đã công khai vẫn giữ nguyên.')) return;
                        for (const item of buttons.querySelectorAll('button')) item.disabled = true;
                        try {
                            const response = await fetch(board.dataset.reviewAction, {method: 'POST', headers: {'Content-Type': 'application/json', RequestVerificationToken: token}, body: JSON.stringify({id: row.id, rowVersion: row.rowVersion, action, note})});
                            const result = await response.json().catch(() => ({}));
                            if (!response.ok || response.redirected) throw new Error(result.message || 'Không thể xử lý lịch; kiểm tra quyền và tải lại.');
                            const status = document.querySelector('#scheduleStatus');
                            status.textContent = result.message;
                            document.dispatchEvent(new CustomEvent('schedule:refresh', {detail: {message: result.message}}));
                        } catch (error) {
                            const status = element('p', error.message, 'text-danger mt-2 mb-0');
                            status.setAttribute('role', 'alert');
                            card.append(status);
                            for (const item of buttons.querySelectorAll('button')) item.disabled = false;
                        }
                    });
                    buttons.append(button);
                }
                header.append(buttons); card.append(header);
                const details = element('details', undefined, 'mt-2');
                rememberDetails(details, 'review:' + row.id);
                details.append(element('summary', 'Đối chiếu thay đổi trước khi xử lý'));
                const table = element('table', undefined, 'table table-sm mt-2');
                const head = element('thead'); const tr = element('tr');
                for (const text of ['Nhân viên', 'Ngày', 'Lịch hiện tại', 'Lịch dự kiến']) tr.append(element('th', text));
                head.append(tr); table.append(head);
                const body = element('tbody');
                function appendChanges(changes) {
                    for (const change of changes) {
                        const tr = element('tr');
                        for (const text of [change.employeeName, (change.after || change.before).workDate, describe(change.before), describe(change.after)]) tr.append(element('td', text));
                        body.append(tr);
                    }
                }
                appendChanges(row.changes);
                table.append(body);
                const scroll = element('div', undefined, 'table-responsive'); scroll.append(table); details.append(scroll);
                if (row.count > row.changes.length) {
                    let page = 2;
                    const more = element('button', 'Xem tiếp thay đổi', 'btn btn-sm btn-outline-secondary'); more.type = 'button';
                    more.addEventListener('click', async () => {
                        more.disabled = true;
                        try {
                            const query = new URLSearchParams({id: row.id, page, rowVersion: row.rowVersion});
                            const response = await fetch(board.dataset.reviewChanges + '?' + query);
                            const result = await response.json();
                            if (!response.ok || response.redirected) throw new Error(result.message || 'Không tải được thay đổi.');
                            appendChanges(result); page++;
                            more.hidden = body.childElementCount >= row.count || result.length === 0;
                        } catch (error) { details.append(element('p', error.message, 'text-danger')); }
                        finally { more.disabled = false; }
                    });
                    details.append(more);
                }
                card.append(details);
                if (completed.includes(row)) history.append(card);
                else host.append(card);
            }
            if (history) host.append(history);
        } catch (error) { if (current === version) host.replaceChildren(element('p', error.message, 'text-danger')); }
    }
    document.addEventListener('schedule:loaded', load);
})();
