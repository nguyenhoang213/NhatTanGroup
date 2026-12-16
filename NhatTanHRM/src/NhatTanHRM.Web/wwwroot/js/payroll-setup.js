window.AppForms.register("payroll-setup", scope => {
    'use strict';
    const $ = (selector, root = scope) => root.querySelector(selector);
    const $$ = (selector, root = scope) => [...root.querySelectorAll(selector)];
    const numberNames = new Set(['id', 'group', 'source', 'defaultValue', 'roundingDigits', 'sortOrder', 'shortfall', 'excess', 'excessFactor', 'employeeId', 'expectedVersionId', 'templateVersionId', 'monthlySalary', 'requiredDays', 'salaryAdjustment', 'totalRoundingDigits']);
    const decimalNames = new Set(['defaultValue', 'excessFactor', 'monthlySalary', 'requiredDays', 'salaryAdjustment']);
    const salaryValue = input => input.value.replace(/,/g, '');
    function setupSalaryAmount(input) {
        input.type = 'text';
        input.inputMode = 'decimal';
        function format() {
            const position = input.selectionStart ?? input.value.length;
            const before = input.value.slice(0, position).replace(/,/g, '').length;
            const raw = salaryValue(input);
            const valid = raw === '' || /^(?:\d+(?:\.\d*)?|\.\d+)$/.test(raw);
            input.setCustomValidity(valid ? '' : 'Nhập số tiền không âm; dấu phẩy phân cách hàng nghìn, dấu chấm cho phần thập phân.');
            if (!valid || raw === '') return;
            const [integer, fraction] = raw.split('.');
            const grouped = (integer || '0').replace(/\B(?=(\d{3})+(?!\d))/g, ',');
            input.value = grouped + (fraction === undefined ? '' : '.' + fraction);
            let caret = 0, count = 0;
            const target = before + (integer === '' ? 1 : 0);
            while (caret < input.value.length && count < target) {
                if (input.value[caret] !== ',') count++;
                caret++;
            }
            input.setSelectionRange(caret, caret);
        }
        input.addEventListener('beforeinput', event => {
            const caret = input.selectionStart;
            if (caret !== input.selectionEnd) return;
            if (event.inputType === 'deleteContentBackward' && input.value[caret - 1] === ',') input.setSelectionRange(caret - 1, caret - 1);
            if (event.inputType === 'deleteContentForward' && input.value[caret] === ',') input.setSelectionRange(caret + 1, caret + 1);
        });
        input.addEventListener('input', format);
        format();
    }
    function read(form) {
        const data = {};
        for (const input of form.elements) {
            if (!input.name || input.name === '__RequestVerificationToken') continue;
            const value = input.id === 'salary-amount' ? salaryValue(input) : input.value;
            data[input.name] = input.type === 'checkbox' ? input.checked : decimalNames.has(input.name) ? value || null : numberNames.has(input.name) ? value === '' ? null : Number(value) : value || null;
        }
        return data;
    }
    function fill(form, data) {
        for (const input of form.elements) {
            if (!input.name || input.name === '__RequestVerificationToken') continue;
            if (input.type === 'checkbox') input.checked = !!data[input.name];
            else input.value = data[input.name] ?? '';
        }
    }
    async function post(url, data, form) {
        const token = $('input[name="__RequestVerificationToken"]', form)?.value;
        let response;
        try { response = await fetch(url, { method: 'POST', cache: 'no-store', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token }, body: JSON.stringify(data) }); }
        catch { throw new Error('Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.'); }
        if (response.redirected || response.status === 401) throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại trước khi lưu.');
        let body;
        try { body = await response.json(); } catch { throw new Error(response.status === 403 ? 'Bạn không có quyền thực hiện thao tác này.' : 'Máy chủ không trả dữ liệu hợp lệ.'); }
        if (!response.ok) throw new Error(body.message + (body.errors ? '\n' + Object.values(body.errors).flat().join('\n') : ''));
        return body;
    }
    async function save(form, action, successText = 'Đã lưu thành công.') {
        if (!form.reportValidity() || form.dataset.saving === 'true' || form.dataset.saved === 'true') return;
        const error = $('.payroll-error', form), status = $('.payroll-status', form), buttons = $$('button[type="submit"]', form);
        error?.classList.add('d-none'); if (status) status.textContent = 'Đang lưu…';
        form.dataset.saving = 'true'; buttons.forEach(b => b.disabled = true);
        try { await action(); if (status && successText !== null) status.textContent = successText; }
        catch (e) { if (error) { error.textContent = e.message; error.classList.remove('d-none'); } if (status) status.textContent = e.persisted ? 'Đã lưu; chưa tải lại được bảng.' : 'Chưa lưu được.'; }
        finally { form.dataset.saving = 'false'; buttons.forEach(b => b.disabled = form.dataset.saved === 'true'); }
    }
    const componentForm = $('#component-form');
    if (componentForm) {
        const modal = bootstrap.Modal.getOrCreateInstance($('#component-modal'));
        $('#component-new')?.addEventListener('click', event => {
            if (event.currentTarget.matches('a[href]')) return;
            fill(componentForm, { id: 0, group: 1, source: 2, unit: 'đồng', required: true, showOnPayslip: true, isActive: true, sortOrder: 0 });
            $('#component-code').readOnly = false; $('.payroll-error', componentForm).classList.add('d-none'); modal.show();
        });
        $$('.component-edit').forEach(button => button.addEventListener('click', () => {
            fill(componentForm, JSON.parse(button.dataset.component)); $('#component-code').readOnly = true;
            $('.payroll-error', componentForm).classList.add('d-none'); modal.show();
        }));
        componentForm.addEventListener('submit', e => { e.preventDefault(); save(componentForm, async () => { await post('/PayrollComponents/Save', read(componentForm), componentForm); if (scope.workspaceRefresh) { modal.hide(); await scope.workspaceRefresh(); } else location.reload(); }); });
    }
    const templateForm = $('#template-form');
    if (templateForm) {
        const components = JSON.parse($('#component-data').textContent).map(c => ({ ...c, id: Number(c.id), group: Number(c.group), source: Number(c.source) })), state = JSON.parse($('#template-data').textContent);
        const lines = (state.lines || []).map(l => ({ ...l, componentId: Number(l.componentId), source: Number(l.source), roundingDigits: l.roundingDigits === null ? null : Number(l.roundingDigits) })), tbody = $('#template-lines');
        const sourceNames = { 0: 'Cố định trong mẫu', 1: 'Thiết lập theo nhân viên', 2: 'Nhập thủ công theo kỳ', 5: 'Công thức' };
        const groupNames = ['Dữ liệu đầu vào', 'Thu nhập', 'Khấu trừ', 'Biến trung gian'];
        function renderLines() {
            tbody.replaceChildren();
            lines.forEach((line, index) => {
                const component = components.find(c => c.id === line.componentId); if (!component) return;
                const tr = document.createElement('tr'), code = document.createElement('td');
                code.textContent = component.code + ' / ' + groupNames[component.group]; tr.append(code);
                function cell(control) { const td = document.createElement('td'); td.append(control); tr.append(td); return td; }
                function input(key, type = 'text') { const i = document.createElement('input'); i.type = type; i.className = 'form-control form-control-sm'; i.value = line[key] ?? ''; i.setAttribute('aria-label', component.name + ' ' + key); i.addEventListener('input', () => line[key] = key === 'defaultValue' ? i.value || null : type === 'number' ? i.value === '' ? null : Number(i.value) : i.value); return i; }
                cell(input('displayName'));
                const select = document.createElement('select'); select.className = 'form-select form-select-sm'; select.setAttribute('aria-label', 'Phương thức ' + component.name);
                Object.entries(sourceNames).forEach(([value, label]) => select.add(new Option(label, value, false, Number(value) === line.source)));
                select.addEventListener('change', () => { line.source = Number(select.value); if (line.source !== 5) { line.formula = null; renderLines(); } }); cell(select);
                const formula = document.createElement('textarea'); formula.className = 'form-control form-control-sm payroll-formula'; formula.maxLength = 2048;
                formula.value = line.formula || ''; formula.setAttribute('aria-label', 'Công thức ' + component.name); formula.addEventListener('input', () => line.formula = formula.value || null);
                formula.addEventListener('focus', () => { activeFormula = formula; $('#preview-formula').value = formula.value; });
                const expressionCell = cell(formula); const defaultInput = input('defaultValue', 'number'); defaultInput.step = 'any'; defaultInput.placeholder = 'Giá trị mặc định'; expressionCell.append(defaultInput);
                const round = input('roundingDigits', 'number'); round.min = '0'; round.max = '12'; cell(round);
                const flags = document.createElement('div');
                [['showInTable', 'Bảng lương'], ['showOnPayslip', 'Phiếu lương'], ['required', 'Bắt buộc']].forEach(([key, text]) => {
                    const label = document.createElement('label'); label.className = 'd-block text-nowrap'; const box = document.createElement('input'); box.type = 'checkbox'; box.className = 'form-check-input me-1'; box.checked = !!line[key]; box.addEventListener('change', () => line[key] = box.checked); label.append(box, document.createTextNode(text)); flags.append(label);
                }); cell(flags);
                const actions = document.createElement('div'); actions.className = 'd-flex gap-1';
                [['↑', -1], ['↓', 1], ['Bỏ', 0]].forEach(([text, delta]) => { const button = document.createElement('button'); button.type = 'button'; button.className = 'btn btn-sm btn-outline-secondary'; button.textContent = text; button.setAttribute('aria-label', text + ' ' + component.name); button.addEventListener('click', () => { if (delta === 0) lines.splice(index, 1); else if (lines[index + delta]) [lines[index], lines[index + delta]] = [lines[index + delta], lines[index]]; renderLines(); }); actions.append(button); }); cell(actions);
                tbody.append(tr);
            });
        }
        $('#template-component').addEventListener('lookup-created', event => {
            for (const c of event.detail.catalogs?.['component-data'] || []) {
                if (!components.some(old => Number(old.id) === Number(c.id))) components.push({ ...c, id: Number(c.id), group: Number(c.group), source: Number(c.source) });
            }
        });
        let activeFormula = $('#custom-base');
        $$('.payroll-formula').forEach(input => input.addEventListener('focus', () => { activeFormula = input; $('#preview-formula').value = input.value; }));
        $('#template-add').addEventListener('click', () => {
            const c = components.find(c => c.id === Number($('#template-component').value)); if (!c || lines.some(l => l.componentId === c.id)) return;
            lines.push({ componentId: c.id, displayName: c.name, source: c.source, formula: c.formula, defaultValue: c.defaultValue, roundingDigits: c.roundingDigits, required: c.required, showOnPayslip: c.showOnPayslip, showInTable: true }); renderLines();
        });
        const variables = $('#formula-variable'); components.forEach(c => variables.add(new Option(c.code + ' — ' + c.name, c.code)));
        $('#variable-search').addEventListener('input', e => [...variables.options].forEach(o => o.hidden = !o.text.toLowerCase().includes(e.target.value.toLowerCase())));
        function insert(text) { const input = activeFormula || $('#preview-formula'); input.setRangeText(text, input.selectionStart, input.selectionEnd, 'end'); input.dispatchEvent(new Event('input')); $('#preview-formula').value = input.value; input.focus(); }
        $('#formula-insert').addEventListener('click', () => insert(variables.value));
        $('#function-insert').addEventListener('click', () => insert($('#formula-function').value + '()'));
        $('#formula-prepare').addEventListener('click', () => {
            const names = [...new Set($('#preview-formula').value.match(/\b[A-Z][A-Z0-9_]*\b/g) || [])].filter(name => !['IF', 'AND', 'OR', 'NOT', 'MIN', 'MAX', 'ROUND', 'ROUNDUP', 'ROUNDDOWN', 'ABS', 'SUM', 'LOOKUP'].includes(name));
            const old = Object.fromEntries($$('#formula-inputs input').map(i => [i.dataset.code, i.value])); $('#formula-inputs').replaceChildren();
            names.forEach(name => { const div = document.createElement('div'); div.className = 'col-md-4'; const label = document.createElement('label'); label.className = 'form-label'; label.textContent = name; const input = document.createElement('input'); input.type = 'number'; input.step = 'any'; input.className = 'form-control'; input.id = 'test-' + name; input.dataset.code = name; input.value = old[name] ?? ''; label.htmlFor = input.id; div.append(label, input); $('#formula-inputs').append(div); });
        });
        $('#formula-preview').addEventListener('click', async () => {
            const button = $('#formula-preview'), result = $('#formula-result'); button.disabled = true; result.textContent = 'Đang kiểm tra…';
            try { const values = {}; $$('#formula-inputs input').filter(i => i.value !== '').forEach(i => values[i.dataset.code] = i.value); const body = await post('/PayrollTemplates/Preview', { formula: $('#preview-formula').value, values }, templateForm); result.textContent = 'Kết quả: ' + new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 12 }).format(body.result); }
            catch (e) { result.textContent = e.message; } finally { button.disabled = false; }
        });
        templateForm.addEventListener('submit', e => { e.preventDefault(); save(templateForm, async () => { const data = read(templateForm); data.lines = lines.map((l, i) => ({ ...l, sortOrder: i })); const saved = await post('/PayrollTemplates/Save', data, templateForm); if (scope.matches?.('[data-record-fragment]')) await window.RecordModal.saved(scope, '/PayrollTemplates/Details/' + saved.id); else location.assign('/PayrollTemplates'); }); });
        renderLines();
    }
    const salaryModal = $('#salary-modal');
    if (salaryModal) {
        const modal = bootstrap.Modal.getOrCreateInstance(salaryModal); let pendingDetail;
        const body = $('#salary-detail-body');
        async function refreshGrid() {
            const response = await fetch(scope.dataset.workspaceUrl || location.href, { cache: 'no-store' }); if (!response.ok || response.redirected) throw new Error('Đã lưu nhưng chưa tải lại được bảng. Làm mới trang để kiểm tra.');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html'), replacement = $('#salary-grid', page); if (!replacement) throw new Error('Đã lưu; cần đăng nhập lại để tải bảng.');
            const old = $('#salary-grid'), scrolls = $$('.table-responsive', old).map(el => el.scrollLeft); old.replaceWith(replacement); $$('.table-responsive', replacement).forEach((el, i) => el.scrollLeft = scrolls[i] || 0);
        }
        async function refreshSavedGrid() {
            try { await refreshGrid(); }
            catch (error) { error.persisted = true; throw error; }
        }
        async function loadSalaryDetail(employeeId, readOnly = false, show = true) {
            pendingDetail?.abort(); const controller = new AbortController(); pendingDetail = controller;
            body.replaceChildren(); const loading = document.createElement('div'); loading.className = 'text-center py-5'; loading.setAttribute('role', 'status'); loading.textContent = 'Đang tải cấu hình lương…'; body.append(loading); if (show) modal.show();
            try { const response = await fetch('/SalarySettings/Detail?employeeId=' + encodeURIComponent(employeeId) + (readOnly ? '&readOnly=true' : ''), { cache: 'no-store', signal: controller.signal }); if (!response.ok || response.redirected) throw new Error('Không tải được chi tiết. Kiểm tra quyền và phiên đăng nhập.'); const html = await response.text(); if (controller !== pendingDetail) return; body.innerHTML = html; setupSalaryForm(); }
            catch (error) { if (error.name !== 'AbortError') body.textContent = error.message; }
        }
        scope.addEventListener('click', async e => {
            const button = e.target.closest('.salary-detail'); if (!button || $('#salary-form')?.dataset.saving === 'true') return;
            await loadSalaryDetail(button.dataset.employeeId);
        });
        salaryModal.addEventListener('hidden.bs.modal', () => { pendingDetail?.abort(); pendingDetail = null; body.replaceChildren(); });
        function setupSalaryForm() {
            const form = $('#salary-form'); if (!form) return;
            const data = JSON.parse($('#salary-detail-data').textContent), personalDrafts = new Map();
            function parameters() {
                $$('#salary-personal-fields input').forEach(i => personalDrafts.set(i.dataset.code, i.value));
                const template = data.templates.find(t => Number(t.id) === Number($('#salary-template-version').value)), container = $('#salary-personal-fields'); container.replaceChildren();
                template?.components.forEach(c => { const div = document.createElement('div'); div.className = 'col-md-4'; const label = document.createElement('label'); label.className = 'form-label'; label.textContent = c.displayName + ' (' + c.unit + ')'; const input = document.createElement('input'); input.type = 'number'; input.step = 'any'; input.className = 'form-control text-end'; input.dataset.code = c.code; input.id = 'personal-' + c.code; input.required = c.required; input.value = personalDrafts.get(c.code) ?? data.parameters?.[c.code] ?? c.defaultValue ?? ''; label.htmlFor = input.id; div.append(label, input); container.append(div); });
            }
            $('#salary-template-version').addEventListener('change', parameters); parameters();
            $('#salary-template-version').addEventListener('lookup-created', event => {
                for (const template of event.detail.catalogs?.['salary-detail-data']?.templates || []) {
                    if (!data.templates.some(t => Number(t.id) === Number(template.id))) data.templates.push(template);
                }
            });
            setupSalaryAmount($('#salary-amount'));
            function rate() { const amount = Number(salaryValue($('#salary-amount'))), days = Number($('#salary-required').value); $('#salary-rate').value = days > 0 && $('#salary-amount').validity.valid ? new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 6 }).format(amount / days) : ''; }
            $('#salary-amount').addEventListener('input', rate); $('#salary-required').addEventListener('input', rate);
            rate();
            form.addEventListener('submit', e => { e.preventDefault(); save(form, async () => {
                const data = read(form); data.parameters = {}; $$('#salary-personal-fields input').filter(i => i.value !== '').forEach(i => data.parameters[i.dataset.code] = i.value);
                await post('/SalarySettings/Save', data, form); form.dataset.saved = 'true';
                if (form.isConnected && salaryModal.classList.contains('show')) await loadSalaryDetail(data.employeeId, true, false);
                try { await refreshSavedGrid(); }
                catch (error) {
                    // The editor has been replaced with read-only details. Its status/error nodes
                    // are detached, so retain the committed-save acknowledgement in the visible modal.
                    if (!form.isConnected && salaryModal.classList.contains('show')) {
                        const notice = document.createElement('div');
                        notice.className = 'alert alert-warning'; notice.setAttribute('role', 'status');
                        notice.dataset.salarySaveStatus = 'true';
                        notice.textContent = 'Đã lưu; chưa tải lại được bảng. Làm mới trang để kiểm tra.';
                        body.prepend(notice);
                    }
                    throw error;
                }
            }); });
        }
        scope.addEventListener('change', e => { if (e.target.matches('.salary-select-group')) $$('.salary-select', e.target.closest('table')).forEach(c => c.checked = e.target.checked); });
        $$('.salary-page').forEach(a => { const url = new URL(location.href); url.searchParams.set('page', a.dataset.page); a.href = url.href; });
        const exportLink = $('#salary-export');
        if (exportLink) { const url = new URL('/SalarySettings/Export', location.origin); new URL(location.href).searchParams.forEach((value, key) => { if (key !== 'page') url.searchParams.set(key, value); }); exportLink.href = url.href; }
        const importForm = $('#salary-import-form'), confirmImport = $('#salary-import-confirm'); let importToken = null, importRevision = 0;
        $('#salary-import-file')?.addEventListener('change', () => { importRevision++; importToken = null; confirmImport.disabled = true; $('#salary-import-preview').replaceChildren(); });
        importForm?.addEventListener('submit', e => {
            e.preventDefault(); save(importForm, async () => {
                importToken = null; confirmImport.disabled = true;
                const revision = importRevision;
                let response;
                try { response = await fetch('/SalarySettings/ImportPreview', { method: 'POST', cache: 'no-store', body: new FormData(importForm) }); }
                catch { throw new Error('Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.'); }
                if (response.redirected || response.status === 401) throw new Error('Phiên đăng nhập hết hạn. Đăng nhập lại trước khi nhập file.');
                let result; try { result = await response.json(); } catch { throw new Error('Không đọc được kết quả xem trước; kiểm tra quyền và file.'); }
                if (!response.ok) throw new Error(result.message || 'Không kiểm tra được file.');
                if (revision !== importRevision) throw new Error('File đã thay đổi trong lúc kiểm tra. Xem trước lại file mới.');
                const table = document.createElement('table'); table.className = 'table table-sm';
                const header = document.createElement('tr'); ['Dòng', 'Mã NV', 'Lương tháng', 'Công yêu cầu', 'Mẫu', 'Hiệu lực', 'Kết quả kiểm tra'].forEach(text => { const th = document.createElement('th'); th.textContent = text; header.append(th); });
                const thead = document.createElement('thead'); thead.append(header); table.append(thead); const tbody = document.createElement('tbody');
                result.rows.forEach(row => { const tr = document.createElement('tr'); [row.row, row.employeeCode, row.monthlySalary, row.requiredDays, row.templateCode + ' / v' + row.templateVersion, row.effectiveFrom, row.errors.length ? row.errors.join('; ') : 'Hợp lệ'].forEach(text => { const td = document.createElement('td'); td.textContent = text ?? 'Chưa nhập'; tr.append(td); }); if (row.errors.length) tr.className = 'table-danger'; tbody.append(tr); });
                table.append(tbody); $('#salary-import-preview').replaceChildren(table); importToken = result.token; confirmImport.disabled = !result.valid;
                $('.payroll-status', importForm).textContent = result.valid ? 'Đã kiểm tra. Chưa lưu dữ liệu.' : 'Có lỗi; sửa file và xem trước lại.';
            }, null);
        });
        confirmImport?.addEventListener('click', () => {
            if (!importToken) return;
            save(importForm, async () => { confirmImport.disabled = true; try { await post('/SalarySettings/ImportConfirm', { token: importToken }, importForm); importToken = null; await refreshSavedGrid(); bootstrap.Modal.getOrCreateInstance($('#salary-import-modal')).hide(); } finally { confirmImport.disabled = !importToken; } });
        });
        const bulk = $('#salary-bulk-form'), bulkModal = bootstrap.Modal.getOrCreateInstance($('#salary-bulk-modal')); let bulkSelection = [], requestId;
        $('#salary-bulk-open')?.addEventListener('click', () => { bulkSelection = $$('.salary-select:checked').map(i => ({ id: Number(i.value), version: i.dataset.version ? Number(i.dataset.version) : null })); if (!bulkSelection.length) { alert('Chọn ít nhất một nhân viên.'); return; } requestId = crypto.randomUUID(); $('#salary-bulk-count').textContent = 'Đã chọn ' + bulkSelection.length + ' nhân viên.'; $('.payroll-error', bulk).classList.add('d-none'); bulkModal.show(); });
        bulk.addEventListener('submit', e => { e.preventDefault(); save(bulk, async () => { const data = read(bulk); data.requestId = requestId; data.employeeIds = bulkSelection.map(i => i.id); data.expectedVersions = Object.fromEntries(bulkSelection.map(i => [i.id, i.version])); await post('/SalarySettings/Bulk', data, bulk); await refreshSavedGrid(); bulkModal.hide(); }); });
    }
});
