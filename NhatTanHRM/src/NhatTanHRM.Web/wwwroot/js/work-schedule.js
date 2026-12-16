(() => {
    const board = document.querySelector('#scheduleBoard');
    if (!board) return;
    const find = (selector) => board.querySelector(selector);
    const filters = find('#scheduleFilters');
    const form = find('#scheduleForm');
    const modalNode = find('#scheduleModal');
    const modal = bootstrap.Modal.getOrCreateInstance(modalNode);
    const grid = find('.schedule-grid');
    const probationGrid = find('#probationScheduleGrid');
    const grids = [grid, probationGrid].filter(Boolean);
    const branchKey = person => (person.isProbation ? 'probation:' : 'employees:') + person.branchId;
    const captureScroll = () => ({left: grid.scrollLeft, top: grid.scrollTop,
        probationLeft: probationGrid?.scrollLeft ?? 0, probationTop: probationGrid?.scrollTop ?? 0});
    const drafts = new Map();
    const rowsByEmployee = new Map();
    const leavesByEmployee = new Map();
    const overtimeByEmployee = new Map();
    const employeeRows = new Map();
    const visibleCounts = new Map();
    const collapsedBranches = new Set();
    let renderedDates = [];
    let savingDraft = false;
    let customRange = false;
    let activePicker;
    const hasDrafts = () => drafts.size > 0;
    const exportButton = find('#scheduleExportExcel');
    let exporting = false;
    exportButton?.addEventListener('click', async () => {
        if (exporting || !data.start) return;
        const snapshot = {
            start: data.start, end: data.end, groupByBranch: data.groupByBranch,
            sections: grids.map((targetGrid, index) => ({
                name: index === 0 ? 'Lịch nhân viên' : 'Lịch thử việc',
                rows: data.people.filter(person => Boolean(person.isProbation) === (targetGrid === probationGrid))
                    .filter(person => employeeRows.has(person.id) && !employeeRows.get(person.id).hidden)
                    .map(person => ({name: person.name, code: person.code, branch: person.branchName,
                        days: [...employeeRows.get(person.id).cells].slice(1).map(cell =>
                            [...cell.querySelectorAll('.schedule-bar')].map(bar => {
                                const label = bar.querySelector('.schedule-bar-label')?.textContent || '';
                                const time = bar.querySelector('.schedule-bar-time')?.textContent || '';
                                const draft = bar.title.includes('Chưa lưu') ? ' · Chưa lưu' :
                                    bar.title.includes('Bản nháp') || bar.title.includes('bản nháp') ? ' · Bản nháp' : '';
                                return label + ' · ' + time + draft;
                            }).join('\n'))}))
            }))
        };
        exporting = true;
        exportButton.disabled = true;
        try {
            const response = await fetch(exportButton.dataset.url, {method: 'POST',
                headers: {'Content-Type': 'application/json', 'RequestVerificationToken': token},
                body: JSON.stringify(snapshot)});
            if (response.redirected || !response.ok) {
                const body = await response.json().catch(() => null);
                throw new Error(body?.message || 'Không thể xuất lịch. Vui lòng kiểm tra phiên đăng nhập và quyền xem lịch.');
            }
            const blob = await response.blob();
            const url = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = url;
            link.download = 'LichLamViec_' + snapshot.start.replaceAll('-', '') + '_' + snapshot.end.replaceAll('-', '') + '.xlsx';
            document.body.append(link);
            link.click();
            link.remove();
            setTimeout(() => URL.revokeObjectURL(url), 60000);
        } catch (error) {
            setStatus(find('#scheduleStatus'), error.message, 'danger');
        } finally {
            exporting = false;
            exportButton.disabled = grids.some(node => node.getAttribute('aria-busy') === 'true') || !data.start;
        }
    });
    const eligiblePeople = () => data.people.filter(person => person.branchId != null);
    const editor = createWorkShiftEditor(form.querySelector('[data-shift-editor]'));
    const token = find('[name=__RequestVerificationToken]').value;
    const weekdays = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'];
    const dateText = (date) => [date.getFullYear(), String(date.getMonth() + 1).padStart(2, '0'),
        String(date.getDate()).padStart(2, '0')].join('-');
    const parse = (date) => new Date(date + 'T12:00:00');
    const today = dateText(new Date());
    const canEditDay = (employee, day) => !data.editPermissions || data.editPermissions.planBranchIds.includes(employee.branchId) ||
        day < data.editPermissions.today && data.editPermissions.pastEditBranchIds.includes(employee.branchId);
    const plusDays = (date, days) => { const value = parse(date); value.setDate(value.getDate() + days); return dateText(value); };
    const shortDate = (date) => parse(date).toLocaleDateString('vi-VN');
    const shiftTimes = (configuration) => configuration.periods.map(p =>
        p.start + (p.startDay ? ' +' + p.startDay : '') + '–' + p.end + (p.endDay ? ' +' + p.endDay : '')).join(' / ');
    const labels = {assign: 'Phân ca', dispatch: 'Điều động', edit: 'Chỉnh sửa ca', off: 'Đánh dấu ngày nghỉ',
        copy: 'Sao chép lịch', publish: 'Sắp xếp lịch', lock: 'Khóa lịch', delete: 'Xóa lịch'};
    const statusLabels = ['Chưa sắp xếp', 'Đã sắp xếp', 'Đã khóa'];
    let data = {people: [], schedules: [], shifts: []};
    form.elements.shiftId.lookupReload = async () => {
        const params = new URLSearchParams();
        for (const name of ['branchId','keyword','start','end']) if (filters.elements[name].value) params.set(name,filters.elements[name].value);
        const result = await request(board.dataset.grid + '?' + params);
        data.shifts = result.shifts;
        const select = form.elements.shiftId, selected = select.value;
        const branchId = currentMode?.branchId;
        select.replaceChildren(new Option('Tự thiết lập ca',''));
        for (const shift of data.shifts.filter(s => !s.branchIds.length || s.branchIds.includes(branchId)))
            select.add(new Option(shift.code + ' · ' + JSON.parse(shift.configuration).name,shift.id));
        select.value = selected;
    };
    let mode;
    let impactTimer;
    let impactVersion = 0;
    let loadVersion = 0;
    let saving = false;
    let modalReady = false;
    const viewport = window.visualViewport;
    let stateTimer;
    let keywordTimer;
    const stateFields = ['branchId', 'keyword', 'view', 'start', 'end'];

    function saveViewState() {
        if (!data.start) return;
        history.replaceState({...history.state, scheduleBoard: {
            path: location.pathname, scroll: captureScroll(),
            collapsed: [...collapsedBranches], customRange,
            pageTop: window.scrollY
        }}, '', location.href);
    }

    function restoreFilters() {
        const params = new URL(location.href).searchParams;
        if (params.has('branchId')) {
            const value = params.get('branchId');
            filters.elements.branchId.value = [...filters.elements.branchId.options].some(option => option.value === value) ? value : '';
        }
        filters.elements.keyword.value = params.get('keyword') || '';
        const view = params.get('view');
        if (['day', 'week', 'month'].includes(view)) filters.elements.view.value = view;
        chooseCurrentPeriod();
        const validDate = value => /^\d{4}-\d{2}-\d{2}$/.test(value || '') && Number.isFinite(parse(value).getTime()) && dateText(parse(value)) === value;
        const start = params.get('start'), end = params.get('end');
        if (validDate(start) && validDate(end) && start >= '1900-01-08' && end <= '9998-12-24' && end >= start && (parse(end) - parse(start)) / 86400000 <= 365) {
            filters.elements.start.value = start;
            filters.elements.end.value = end;
        }
        customRange = params.get('customRange') === 'true';
    }

    function saveFilterUrl(values) {
        const url = new URL(location.href);
        for (const [name, value] of values) {
            if (value || name === 'branchId') url.searchParams.set(name, value);
            else url.searchParams.delete(name);
        }
        if (customRange) url.searchParams.set('customRange', 'true');
        else url.searchParams.delete('customRange');
        history.replaceState(history.state, '', url);
        saveViewState();
    }

    function element(tag, parent, className, text) {
        const node = document.createElement(tag);
        if (className) node.className = className;
        if (text !== undefined) node.textContent = text;
        parent.append(node);
        return node;
    }

    function setStatus(node, message, style = 'info') {
        const loading = style === 'loading';
        node.className = message ? 'schedule-message alert alert-' + (loading ? 'info' : style) : '';
        node.textContent = message;
        if (loading)
            element('span', node, 'spinner-border spinner-border-sm order-first').setAttribute('aria-hidden', 'true');
    }

    function choosePeriod(anchor, move = 0) {
        const date = parse(anchor);
        let start;
        let end;
        if (filters.elements.view.value === 'day') {
            start = end = plusDays(anchor, move);
        } else if (filters.elements.view.value === 'month') {
            const startDay = parse(plusDays(today, -1)).getDate();
            const monthAnchor = offset => {
                const month = date.getMonth() + offset;
                const lastDay = new Date(date.getFullYear(), month + 1, 0).getDate();
                return dateText(new Date(date.getFullYear(), month, Math.min(startDay, lastDay)));
            };
            start = monthAnchor(move);
            end = plusDays(monthAnchor(move + 1), -1);
        } else {
            start = plusDays(anchor, move * 7);
            end = plusDays(start, 6);
        }
        filters.elements.start.value = start;
        filters.elements.end.value = end;
    }

    function chooseCurrentPeriod() {
        choosePeriod(filters.elements.view.value === 'day' ? today : plusDays(today, -1));
    }

    async function request(url, command) {
        const response = await fetch(url, command && {
            method: 'POST', headers: {'Content-Type': 'application/json', 'RequestVerificationToken': token},
            body: JSON.stringify(command)
        });
        const body = await response.json().catch(() => null);
        if (response.status === 403 || response.redirected && /\/Account\/AccessDenied(?:[/?#]|$)/i.test(response.url))
            throw new Error('Bạn không có quyền thực hiện thao tác hoặc dữ liệu nằm ngoài phạm vi được giao (HTTP 403).');
        if (response.status === 401 || response.redirected)
            throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại rồi mở lại lịch.');
        if (!response.ok)
            throw new Error(body?.message || 'Không thể tải dữ liệu từ máy chủ (HTTP ' + response.status + '). Vui lòng thử lại.');
        if (body === null)
            throw new Error('Máy chủ trả về dữ liệu không hợp lệ. Vui lòng tải lại trang.');
        return body;
    }

    function syncView() {
        grids.forEach(node => node.dataset.view = filters.elements.view.value);
        for (const button of board.querySelectorAll('[data-offset]'))
            button.setAttribute('aria-label', (grid.dataset.view === 'day' ? 'Ngày' : 'Kỳ') +
                (button.dataset.offset === '-1' ? ' trước' : ' sau'));
    }

    function validRange() {
        const {start, end} = filters.elements;
        end.setCustomValidity(end.value < start.value ? 'Ngày kết thúc phải từ ngày bắt đầu trở đi.' : '');
        return filters.reportValidity();
    }
    async function load(success = '', scroll) {
        if (savingDraft || !validRange()) return;
        clearTimeout(keywordTimer);
        if (filters.elements.view.value === 'day' && filters.elements.start.value !== filters.elements.end.value)
            find('#scheduleViewWeek').checked = true;
        const version = ++loadVersion;
        syncView();
        const params = new URLSearchParams();
        const filterValues = stateFields.map(name => [name, filters.elements[name].value]);
        for (const name of ['branchId', 'keyword', 'start', 'end']) {
            const value = filters.elements[name].value;
            if (value) params.set(name, value);
        }
        closePicker();
        rootOperations(false);
        grids.forEach(node => node.setAttribute('aria-busy', 'true'));
        setStatus(find('#scheduleStatus'), 'Đang tải lịch…', 'loading');
        try {
            const result = await request(board.dataset.grid + '?' + params);
            if (version !== loadVersion) return;
            data = result;
            const pastHint=find('#schedulePastEditHint');if(pastHint)pastHint.hidden=!data.editPermissions?.pastEditBranchIds?.length;
            data.start = params.get('start');
            data.end = params.get('end');
            data.groupByBranch = !params.has('branchId');
            render();
            document.dispatchEvent(new CustomEvent('schedule:loaded'));
            if (scroll) {
                grid.scrollLeft = scroll.left;
                grid.scrollTop = scroll.top;
                if (probationGrid) { probationGrid.scrollLeft = scroll.probationLeft ?? scroll.left; probationGrid.scrollTop = scroll.probationTop ?? 0; }
            } else {
                grid.scrollLeft = grid.scrollTop = 0;
                if (probationGrid) probationGrid.scrollLeft = probationGrid.scrollTop = 0;
            }
            rootOperations(true);
            setStatus(find('#scheduleStatus'), success, 'success');
            saveFilterUrl(filterValues);
            return true;
        } catch (error) {
            if (version === loadVersion)
                setStatus(find('#scheduleStatus'), error.message, 'danger');
        } finally {
            if (version === loadVersion) grids.forEach(node => node.setAttribute('aria-busy', 'false'));
        }
    }

    function rootOperations(enabled) {
        if (exportButton) exportButton.disabled = !enabled || exporting || !data.start;
        const hasEmployees = eligiblePeople().length > 0;
        board.querySelectorAll('[data-operation]').forEach(button => {
            button.disabled = !enabled || (!hasEmployees && button.dataset.operation !== 'copy');
        });
        grids.forEach(node => node.inert = !enabled || !data.people.some(person => Boolean(person.isProbation) === (node === probationGrid)));
        find('#scheduleSaveDraft').disabled = savingDraft || !hasDrafts();
    }

    function minute(time, day = 0) {
        const [hours, minutes] = time.split(':').map(Number);
        return day * 1440 + hours * 60 + minutes;
    }

    function timeText(value) {
        return String(Math.floor(value / 60)).padStart(2, '0') + ':' + String(value % 60).padStart(2, '0');
    }

    function recordKey(date, schedule) {
        return schedule?.id ? 'id:' + schedule.id : 'new:' + date;
    }

    function showStats() {
        const changes = [...drafts.values()].flatMap(rows => [...rows.values()]);
        const created = changes.filter(change => !change.edit.scheduleId).length;
        const removed = changes.filter(change => change.edit.scheduleId && !change.shift && !change.edit.dayOff).length;
        const stats = find('#scheduleStats');
        stats.replaceChildren();
        const total = [...visibleCounts.values()].reduce((sum, count) => sum + count, 0);
        for (const [label, value] of [['Nhân viên', data.people.length], ['Lịch đã chọn', total],
            ['Tạo mới', created], ['Thay đổi', changes.length - created - removed], ['Xóa', removed]]) {
            const metric = element('span', stats, 'schedule-metric', label + ': ');
            element('strong', metric, '', value.toLocaleString('vi-VN'));
        }
        find('#scheduleSaveDraft').textContent = created === changes.length ? 'Lưu lịch nháp' : 'Lưu thay đổi nháp';
        find('#scheduleSaveDraft').disabled = savingDraft || !changes.length;
        find('#scheduleCancelDraft').disabled = savingDraft || !changes.length;
    }

    function stage(employee, date, schedule, value) {
        const key = recordKey(date, schedule);
        let changes = drafts.get(employee.id);
        if (!changes) drafts.set(employee.id, changes = new Map());
        const original = changes.get(key)?.original ?? (schedule?.id ? schedule : null);
        const shift = data.shifts.find(item => String(item.id) === value);
        if (value === 'undo' || (!original && !shift && value !== 'off') ||
            (original?.isDayOff && value === 'off')) {
            changes.delete(key);
        } else {
            changes.set(key, {
                original, shift,
                edit: {employeeId: employee.id, branchId: employee.branchId, date,
                    scheduleId: original?.id, version: original?.version, shiftId: shift?.id,
                    shiftUpdatedAtUtc: shift?.updatedAtUtc, dayOff: value === 'off'}
            });
        }
        if (!changes.size) drafts.delete(employee.id);
        setStatus(find('#scheduleBatchStatus'), '');
        renderEmployee(employee);
        showStats();
    }

    function editedSchedules(employee) {
        const changes = drafts.get(employee.id);
        const schedules = (rowsByEmployee.get(employee.id) || []).filter(row =>
            !changes?.has(recordKey(row.workDate, row)));
        for (const {edit, shift, original} of changes?.values() || []) {
            if (!shift && !edit.dayOff) continue;
            schedules.push({...original, employeeId: employee.id, workDate: edit.date, isDayOff: edit.dayOff,
                configuration: shift?.configuration, status: original?.status ?? 0, staged: true});
        }
        return schedules;
    }

    function closePicker(restoreFocus = false) {
        if (!activePicker) return;
        const {menu, trigger} = activePicker;
        activePicker = undefined;
        menu.remove();
        trigger.setAttribute('aria-expanded', 'false');
        if (restoreFocus && trigger.isConnected) trigger.focus({preventScroll: true});
    }

    function positionPicker() {
        if (!activePicker) return;
        const {menu, trigger} = activePicker;
        const anchor = trigger.getBoundingClientRect();
        const cellBounds = trigger.closest('td').getBoundingClientRect();
        const gridBounds = (trigger.closest('.schedule-grid') || grid).getBoundingClientRect();
        const viewportWidth = document.documentElement.clientWidth;
        const viewportHeight = document.documentElement.clientHeight;
        if (!trigger.isConnected || anchor.bottom <= Math.max(0, gridBounds.top) ||
            anchor.top >= Math.min(viewportHeight, gridBounds.bottom) ||
            anchor.right <= gridBounds.left || anchor.left >= gridBounds.right) {
            closePicker();
            return;
        }

        const margin = 8;
        const gap = 5;
        const width = Math.min(264, viewportWidth - margin * 2);
        menu.style.width = width + 'px';
        const below = viewportHeight - anchor.bottom - gap - margin;
        const above = anchor.top - gap - margin;
        const idealHeight = Math.min(menu.scrollHeight + 2, 320);
        const openAbove = below < idealHeight && above > below;
        menu.style.maxHeight = Math.max(0, Math.min(320, openAbove ? above : below)) + 'px';
        const centeredLeft = cellBounds.left + (cellBounds.width - width) / 2;
        menu.style.left = Math.max(margin, Math.min(centeredLeft, viewportWidth - width - margin)) + 'px';
        menu.style.top = (openAbove ? anchor.top - gap - menu.offsetHeight : anchor.bottom + gap) + 'px';
    }

    function showPicker(trigger, employee, day, schedule, toggle = true) {
        if (toggle && activePicker?.trigger === trigger) {
            closePicker(true);
            return;
        }
        closePicker();
        if (employee.branchId == null || schedule?.status === 2) return;

        const key = recordKey(day, schedule);
        const changes = drafts.get(employee.id);
        const draft = changes?.get(key);
        const cell = trigger.closest('td');
        const menu = element('div', document.body, 'schedule-picker-menu');
        menu.setAttribute('role', 'menu');
        menu.setAttribute('aria-label', 'Chọn ca cho ' + employee.name + ', ' + shortDate(day));
        activePicker = {menu, trigger};
        trigger.setAttribute('aria-expanded', 'true');

        function choose(value) {
            const index = cell.cellIndex;
            closePicker();
            if (value === 'add') {
                showPicker(trigger, employee, renderedDates[index - 1], undefined, false);
                return;
            }
            if (value === 'advanced') {
                if (schedule)
                    open('edit', employee, schedule.workDate, schedule);
                else
                    open('assign', employee, day, undefined, cell.querySelector('button.schedule-bar') ? 'append' : 'skip');
                return;
            }
            if (value === 'dispatch') {
                open('dispatch', employee, renderedDates[index - 1], undefined, 'append');
                return;
            }
            if (value === 'undo-day') {
                for (const [id, change] of changes)
                    if (change.edit.date === day) changes.delete(id);
                if (!changes.size) drafts.delete(employee.id);
                renderEmployee(employee);
                showStats();
            } else {
                stage(employee, day, schedule, value);
            }
            const updatedCell = employeeRows.get(employee.id).cells[index];
            (updatedCell?.querySelector('button.schedule-bar') || updatedCell?.querySelector('button'))?.focus({preventScroll: true});
        }

        function option(label, value, color, time) {
            const button = element('button', menu, 'schedule-picker-item' + (value === '' ? ' schedule-picker-remove' : ''));
            button.type = 'button';
            button.setAttribute('role', 'menuitem');
            button.tabIndex = -1;
            if (color) {
                const swatch = element('span', button, 'schedule-picker-swatch');
                swatch.style.backgroundColor = color;
                swatch.setAttribute('aria-hidden', 'true');
            }
            const content = element('span', button);
            element('span', content, 'schedule-picker-label', label);
            if (time) element('small', content, 'schedule-picker-time', time);
            button.addEventListener('click', () => choose(value));
        }

        for (const shift of data.shifts) {
            if (!shift.branchIds.length || shift.branchIds.includes(employee.branchId)) {
                const config = JSON.parse(shift.configuration);
                option(config.name, String(shift.id), config.color, shiftTimes(config));
            }
        }
        option('Nghỉ', 'off', '#64748b');
        option('Điều động', 'dispatch', '#1754ab');
        if (schedule) option('Bỏ ca', '');
        if (draft) option('Hoàn tác thay đổi', 'undo');
        if (!schedule && [...changes?.values() || []].some(change => change.edit.date === day))
            option('Hoàn tác ngày này', 'undo-day');
        if (schedule) option('Thêm ca khác trong ngày', 'add');
        if (!schedule || (schedule.id && !schedule.staged)) option('Lựa chọn nâng cao', 'advanced');

        const options = [...menu.querySelectorAll('button')];
        menu.addEventListener('keydown', event => {
            if (event.key === 'Tab') {
                closePicker(true);
                return;
            }
            const index = options.indexOf(document.activeElement);
            const next = {ArrowDown: (index + 1) % options.length,
                ArrowUp: (index - 1 + options.length) % options.length, Home: 0, End: options.length - 1}[event.key];
            if (next !== undefined) {
                event.preventDefault();
                options[next].focus();
            }
        });
        positionPicker();
        if (activePicker) options[0].focus({preventScroll: true});
    }
    function timelineSegments(employee) {
        const byDay = new Map();
        const leaves = leavesByEmployee.get(employee.id) ?? [];
        const leavesByDay = new Map();
        for (const leave of leaves) {
            if (!leavesByDay.has(leave.day)) leavesByDay.set(leave.day, []);
            leavesByDay.get(leave.day).push(leave);
        }
        function add(day, segment) {
            if (day < data.start || day > data.end) return;
            if (!byDay.has(day)) byDay.set(day, []);
            byDay.get(day).push(segment);
        }
        function addWork(day, segment) {
            const masks = leavesByDay.get(day) ?? [];
            let start = segment.start;
            let clipped = false;
            for (const leave of masks) {
                if (leave.endMinute <= start) continue;
                if (leave.startMinute >= segment.end) break;
                clipped = true;
                if (start < leave.startMinute)
                    add(day, {...segment, start, end: leave.startMinute, title: segment.label});
                start = Math.max(start, leave.endMinute);
                if (start >= segment.end) return;
            }
            add(day, clipped ? {...segment, start, title: segment.label} : segment);
        }
        for (const schedule of editedSchedules(employee)) {
            if (schedule.isDayOff) {
                addWork(schedule.workDate, {schedule, start: 0, end: 1440, label: schedule.isDraft ? 'Nghỉ · nháp' : 'Nghỉ', color: '#475569', title: schedule.isDraft ? 'Ngày nghỉ · bản nháp chưa công khai' : 'Ngày nghỉ'});
                continue;
            }
            const configuration = JSON.parse(schedule.configuration);
            const breaks = configuration.periods.flatMap(period => period.breaks || [])
                .map(pause => 'Nghỉ ' + shiftTimes({periods: [pause]}));
            const label = configuration.isDispatch ? 'Điều động · ' + schedule.branchName : configuration.name;
            const title = [label, shiftTimes(configuration), ...breaks,
                schedule.staged ? 'Chưa lưu' : schedule.isDraft ? 'Bản nháp · chưa công khai' : statusLabels[schedule.status], schedule.note]
                .filter(Boolean).join(' · ');
            for (const period of configuration.periods) {
                const start = minute(period.start, period.startDay);
                let end = minute(period.end, period.endDay);
                if (end < start) end += 1440;
                const firstOffset = (Date.parse(data.start) - Date.parse(schedule.workDate)) / 86400000;
                const lastOffset = (Date.parse(data.end) - Date.parse(schedule.workDate)) / 86400000;
                for (let offset = Math.max(firstOffset, Math.floor(start / 1440));
                    offset <= lastOffset && offset * 1440 < end; offset++) {
                    const day = plusDays(schedule.workDate, offset);
                    addWork(day, {schedule, start: Math.max(0, start - offset * 1440),
                        end: Math.min(1440, end - offset * 1440), label,
                        color: configuration.color, title, isDispatch: configuration.isDispatch});
                }
            }
        }
        for (const leave of leaves)
            add(leave.day, {leave: true, start: leave.startMinute, end: leave.endMinute,
                label: leave.name || 'Nghỉ phép', title: (leave.name || 'Nghỉ phép') + ' · Đã duyệt', color: '#7e22ce'});
        for (const overtime of overtimeByEmployee.get(employee.id) ?? [])
            add(overtime.day, {overtime: true, start: overtime.startMinute, end: overtime.endMinute,
                label: 'Tăng ca', title: 'Tăng ca · Đã duyệt', color: '#15803d'});
        return byDay;
    }

    function renderEmployee(employee) {
        const row = employeeRows.get(employee.id);
        while (row.cells.length > 1) row.deleteCell(-1);
        const byDay = timelineSegments(employee);
        const shown = new Set();
        const pending = drafts.get(employee.id);
        const pendingDays = new Set([...pending?.values() || []].map(change => change.edit.date));
        for (const day of renderedDates) {
            const weekend = [0, 6].includes(parse(day).getDay());
            const cell = element('td', row, 'schedule-day-cell ' + (day === today ? 'today' : weekend ? 'weekend' : ''));
            const segments = byDay.get(day) || [];
            const requestLabels = segments.filter(segment => segment.leave || segment.overtime).map(segment =>
                segment.label + ' · ' + timeText(segment.start) + '–' + timeText(segment.end));
            if (requestLabels.length) cell.title = requestLabels.join('\n');
            const changed = pendingDays.has(day) || segments.some(segment => segment.schedule?.staged);
            if (changed) cell.classList.add('schedule-pending');
            const track = element('div', cell, 'schedule-track');
            if (employee.branchId != null) {
                const add = element('button', track, 'schedule-cell-button' + (segments.length ? '' : ' schedule-cell-empty'));
                add.type = 'button';
                add.disabled = !canEditDay(employee, day);
                add.setAttribute('aria-label', 'Chọn ca cho ' + employee.name + ', ' + shortDate(day));
                if (!segments.length) {
                    element('i', add, 'bi bi-plus-lg').setAttribute('aria-hidden', 'true');
                    element('span', add, '', 'Chọn ca làm việc');
                }
                add.setAttribute('aria-haspopup', 'menu');
                add.setAttribute('aria-expanded', 'false');
                add.addEventListener('click', () => showPicker(add, employee, day));
            }
            const laneEnds = [];
            for (const segment of segments.sort((left, right) => left.start - right.start)) {
                let lane = laneEnds.findIndex(end => end <= segment.start);
                if (lane < 0) lane = laneEnds.length;
                laneEnds[lane] = segment.end;
                if (segment.schedule) shown.add(recordKey(segment.schedule.workDate, segment.schedule));
                const marker = segment.leave || segment.overtime;
                const bar = element(marker ? 'span' : 'button', track, marker ? 'schedule-bar schedule-request-period' : 'schedule-bar');
                if (lane) bar.style.setProperty('--schedule-lane', lane);
                bar.style.left = (segment.start / 1440 * 100) + '%';
                bar.style.width = ((segment.end - segment.start) / 1440 * 100) + '%';
                if (segment.color) bar.style.setProperty('--shift-color', segment.color);
                const time = segment.leave && segment.start === 0 && segment.end === 1440
                    ? 'Cả ngày' : timeText(segment.start) + '–' + timeText(segment.end);
                element('span', bar, 'schedule-bar-label', segment.label);
                element('span', bar, 'schedule-bar-time', time);
                bar.title = segment.title + ' · ' + time;
                bar.setAttribute('aria-label', bar.title);
                if (marker) {
                    bar.setAttribute('role', 'img');
                    continue;
                }
                bar.type = 'button';
                bar.disabled = !canEditDay(employee, segment.schedule.workDate);
                if (segment.schedule.status !== 2 && !segment.isDispatch) {
                    bar.setAttribute('aria-haspopup', 'menu');
                    bar.setAttribute('aria-expanded', 'false');
                }
                bar.addEventListener('click', () => {
                    if (segment.schedule.status === 2 || segment.isDispatch)
                        open('edit', employee, segment.schedule.workDate, segment.schedule);
                    else showPicker(bar, employee, segment.schedule.workDate, segment.schedule);
                });
            }
            if (laneEnds.length > 1) track.style.setProperty('--schedule-lanes', laneEnds.length);
        }
        visibleCounts.set(employee.id, shown.size);
    }

    function branchHeading(parent, employee, count) {
        const branchId = branchKey(employee);
        const group = element('tr', parent, 'schedule-branch-row');
        const heading = element('th', group);
        heading.colSpan = renderedDates.length + 1;
        const toggle = element('button', heading, 'schedule-branch-toggle');
        toggle.type = 'button';
        const icon = element('i', toggle, 'bi bi-chevron-down');
        icon.setAttribute('aria-hidden', 'true');
        element('span', toggle, '', employee.branchName);
        element('span', toggle, 'schedule-branch-count', count + ' nhân viên');
        const rows = [];
        toggle.setAttribute('aria-expanded', String(!collapsedBranches.has(branchId)));
        toggle.addEventListener('click', () => {
            const collapse = !collapsedBranches.has(branchId);
            if (collapse) collapsedBranches.add(branchId);
            else collapsedBranches.delete(branchId);
            toggle.setAttribute('aria-expanded', String(!collapse));
            if (collapse) closePicker();
            for (const row of rows) row.hidden = collapse;
            saveViewState();
        });
        return rows;
    }

    function renderIdentity(heading, employee) {
        const identity = element('div', heading, 'schedule-identity');
        const initials = Array.from(employee.name.trim().split(/\s+/).at(-1) || employee.code)[0];
        const avatar = element('span', identity, 'schedule-avatar', initials?.toLocaleUpperCase('vi-VN'));
        avatar.setAttribute('aria-hidden', 'true');
        if (employee.avatarPath?.startsWith('/uploads/employees/') || employee.avatarPath?.startsWith('/Employee/RecruitmentFile/')) {
            const image = element('img', avatar);
            image.alt = '';
            image.loading = 'lazy';
            image.addEventListener('error', () => image.remove(), {once: true});
            image.src = board.dataset.assets + employee.avatarPath.slice(1);
        }
        const name = element('div', identity, 'schedule-identity-text');
        element('div', name, 'schedule-person-name', employee.name).title = employee.name;
        element('small', name, 'schedule-person-code', employee.code);
        if (employee.isProbation) element('small', name, 'text-warning-emphasis', 'Thử việc' +
            (employee.probationStart ? ' từ ' + shortDate(employee.probationStart) : '') +
            (employee.probationEnd ? ' đến ' + shortDate(employee.probationEnd) : ''));
    }

    function render() {
        closePicker();
        renderedDates = [];
        for (let day = data.start; day && day <= data.end; day = plusDays(day, 1)) renderedDates.push(day);
        employeeRows.clear();
        visibleCounts.clear();
        rowsByEmployee.clear();
        leavesByEmployee.clear();
        overtimeByEmployee.clear();
        for (const row of data.schedules) {
            if (!rowsByEmployee.has(row.employeeId)) rowsByEmployee.set(row.employeeId, []);
            rowsByEmployee.get(row.employeeId).push(row);
        }
        for (const leave of data.leaves ?? []) {
            if (!leavesByEmployee.has(leave.employeeId)) leavesByEmployee.set(leave.employeeId, []);
            leavesByEmployee.get(leave.employeeId).push(leave);
        }
        for (const leaves of leavesByEmployee.values())
            leaves.sort((left, right) => left.startMinute - right.startMinute);
        for (const overtime of data.overtime ?? []) {
            if (!overtimeByEmployee.has(overtime.employeeId)) overtimeByEmployee.set(overtime.employeeId, []);
            overtimeByEmployee.get(overtime.employeeId).push(overtime);
        }
        for (const targetGrid of grids) {
        const people = data.people.filter(person => Boolean(person.isProbation) === (targetGrid === probationGrid));
        const head = targetGrid.querySelector('thead');
        const body = targetGrid.querySelector('tbody');
        head.replaceChildren();
        body.replaceChildren();
        const row = element('tr', head);
        const employeeHeading = element('th', row);
        employeeHeading.scope = 'col';
        employeeHeading.append('Nhân viên');
        const every = grid.dataset.view === 'day' ? 1 : grid.dataset.view === 'week' ? 6 : 24;
        for (const day of renderedDates) {
            const weekday = parse(day).getDay();
            const cell = element('th', row, day === today ? 'today' : [0, 6].includes(weekday) ? 'weekend' : '');
            cell.scope = 'col';
            const heading = element('div', cell, 'schedule-date-heading', weekdays[weekday] + ' ' + shortDate(day).split('/').slice(0, 2).join('/'));
            if (day === today) {
                cell.setAttribute('aria-current', 'date');
                element('span', heading, 'schedule-today-label', 'Hôm nay');
            }
            if (every < 24) {
                const scale = element('div', cell, 'schedule-scale');
                for (let hour = 0; hour <= 24; hour += every) {
                    const tick = element('span', scale, '', every === 1 ? timeText(hour * 60) : String(hour).padStart(2, '0') + 'h');
                    tick.style.setProperty('--tick-position', (hour / 24 * 100) + '%');
                }
            }
        }
        const branchCounts = new Map();
        for (const employee of people)
            branchCounts.set(employee.branchId, (branchCounts.get(employee.branchId) || 0) + 1);
        let branchId;
        let branchRows;
        const fragment = document.createDocumentFragment();
        for (const employee of people) {
            if (data.groupByBranch && branchId !== employee.branchId) {
                branchId = employee.branchId;
                branchRows = branchHeading(fragment, employee, branchCounts.get(branchId));
            }
            const employeeRow = element('tr', fragment, 'schedule-employee-row');
            branchRows?.push(employeeRow);
            employeeRow.hidden = data.groupByBranch && collapsedBranches.has(branchKey(employee));
            employeeRows.set(employee.id, employeeRow);
            const heading = element('th', employeeRow);
            heading.scope = 'row';
            renderIdentity(heading, employee);
            renderEmployee(employee);
        }
        body.append(fragment);
        if (!people.length) {
            const cell = element('td', element('tr', body, 'schedule-empty-row'));
            cell.colSpan = renderedDates.length + 1;
            const empty = element('div', cell, 'schedule-empty-state');
            element('i', empty, 'bi bi-calendar-x').setAttribute('aria-hidden', 'true');
            element('strong', empty, '', targetGrid === probationGrid ? 'Không có nhân viên thử việc phù hợp' : 'Không có nhân viên phù hợp');
            element('span', empty, '', 'Thử đổi chi nhánh hoặc từ khóa tìm kiếm.');
        }
        }
        if (find('#probationScheduleCount')) find('#probationScheduleCount').textContent = data.people.filter(person => person.isProbation).length;
        showStats();
    }
    function setPanel(panel, visible) {
        const node = form.querySelector('[data-panel=' + panel + ']');
        node.hidden = !visible;
        node.querySelectorAll('input,select,button,textarea').forEach(control => control.disabled = !visible);
    }

    function invalidate() {
        clearTimeout(impactTimer);
        const version = ++impactVersion;
        find('#scheduleWarnings').replaceChildren();
        find('#scheduleImpact').textContent = '';
        impactTimer = setTimeout(async () => {
            if (!modalNode.classList.contains('show') || saving || mode.copyLoading ||
                mode.schedule?.status === 2 || !form.matches(':valid')) return;
            try {
                const result = await request(board.dataset.plan, buildCommand());
                if (version === impactVersion) showImpact(result);
            } catch (error) {
                if (version === impactVersion) find('#scheduleImpact').textContent = error.message;
            }
        }, 400);
    }

    function toggleCopyTarget() {
        const target = form.elements.copyTarget.value;
        for (const [type, id, name] of [['person', '#copyTargetEmployee', 'targetEmployeeId'],
            ['branch', '#copyTargetBranch', 'copyBranchId']]) {
            const visible = mode.operation === 'copy' && target === type;
            find(id).hidden = !visible;
            form.elements[name].disabled = !visible;
        }
    }

    async function loadCopyPeople(currentMode) {
        currentMode.copyLoading = true;
        find('#scheduleSave').disabled = true;
        setStatus(find('#scheduleModalStatus'), 'Đang tải danh sách nhân viên…', 'loading');
        try {
            const people = await request(board.dataset.copyPeople);
            if (mode !== currentMode) return;
            const source = form.elements.sourceEmployeeId;
            const target = form.elements.targetEmployeeId;
            source.replaceChildren(new Option('Lịch riêng của từng người nhận', ''));
            target.replaceChildren(new Option('Chọn nhân viên', ''));
            for (const person of people) {
                const label = person.branch + ' · ' + person.code + ' · ' + person.name;
                source.add(new Option(label, person.id));
                target.add(new Option(label, person.id));
            }
            setStatus(find('#scheduleModalStatus'), '');
        } catch (error) {
            if (mode !== currentMode) return;
            setStatus(find('#scheduleModalStatus'), error.message, 'danger');
            return;
        }
        currentMode.copyLoading = false;
        find('#scheduleSave').disabled = false;
        invalidate();
    }

    function applyPanels() {
        const {operation, schedule, employee} = mode;
        const isDispatch = operation === 'dispatch';
        const assignment = operation === 'assign' || isDispatch || (operation === 'edit' && !schedule?.isDayOff);
        const building = ['assign', 'off', 'copy'].includes(operation);
        setPanel('dispatch', isDispatch);
        setPanel('assignment', assignment);
        setPanel('shiftTemplates', assignment && !isDispatch && !mode.editingDispatch);
        setPanel('repeat', ['assign', 'off', 'dispatch'].includes(operation));
        setPanel('weekdays', !form.querySelector('[data-panel=repeat]').hidden && form.elements.repeat.value === 'days');
        const singleDispatch = isDispatch && employee && form.elements.repeat.value === 'none';
        setPanel('range', !schedule && (isDispatch || !employee || form.elements.repeat.value !== 'none' || mode.copyItem));
        const endDate = form.elements.end;
        endDate.closest('label').hidden = Boolean(singleDispatch);
        if (singleDispatch) endDate.disabled = true;
        setPanel('copy', operation === 'copy');
        toggleCopyTarget();
        find('#scheduleRangeStart').textContent = operation === 'copy' ? 'Sao chép sang ngày' : 'Từ ngày';
        find('#scheduleRangeEnd').textContent = operation === 'copy' ? 'Đến ngày đích' : 'Đến ngày';
        setPanel('scope', Boolean(schedule?.seriesId));
        setPanel('policy', building);
        const locked = schedule?.status === 2;
        find('#scheduleCopyItem').hidden = !schedule || operation !== 'edit' || mode.editingDispatch;
        find('#scheduleDeleteItem').hidden = !schedule || operation === 'delete' || locked;
        const save = find('#scheduleSave');
        save.disabled = Boolean(locked);
        save.textContent = operation === 'delete' ? 'Xóa' : 'Lưu';
        save.classList.toggle('btn-danger', operation === 'delete');
        save.classList.toggle('btn-primary', operation !== 'delete');
        if (locked) setStatus(find('#scheduleModalStatus'), mode.editingDispatch ? 'Lịch đã khóa.' :
            'Lịch đã khóa. Có thể sao chép sang ngày khác.', 'warning');
    }

    async function open(operation, employee, date, schedule, policy = 'skip', copyItem = false) {
        if (savingDraft) return;
        if (hasDrafts()) {
            if (operation !== 'assign' && operation !== 'dispatch') {
                setStatus(find('#scheduleBatchStatus'), 'Hãy lưu hoặc hủy thay đổi tạm trước khi dùng thao tác nâng cao.', 'warning');
                return;
            }
            if (!window.confirm('Lưu các thay đổi tạm và tiếp tục thêm lịch?')) return;
            if (!await saveDrafts()) return;
            if (employee) {
                employee = data.people.find(person => person.id === employee.id);
                if (!employee) {
                    setStatus(find('#scheduleStatus'), 'Nhân viên không còn trong bảng lịch hiện tại.', 'warning');
                    return;
                }
            }
        }
        const selectedPeople = employee ? [employee.id] : eligiblePeople().map(person => person.id);
        const selectedIds = new Set(selectedPeople);
        const branches = new Set(data.people.filter(person => selectedIds.has(person.id)).map(person => person.branchId));
        if (operation !== 'copy' && branches.size !== 1) {
            setStatus(find('#scheduleStatus'), 'Chọn một chi nhánh để thao tác hàng loạt.', 'warning');
            return;
        }
        const [homeBranchId] = branches;
        const branchId = schedule?.branchId ?? homeBranchId;
        form.reset();
        invalidate();
        setStatus(find('#scheduleModalStatus'), '');
        const scroll = captureScroll();
        const configuration = schedule?.configuration ? JSON.parse(schedule.configuration) : undefined;
        const editingDispatch = Boolean(configuration?.isDispatch);
        mode = {operation, employee, date, schedule, selectedPeople, copyItem, scroll, branchId, editingDispatch};
        find('#scheduleModalTitle').textContent = operation === 'edit' && editingDispatch ? 'Chỉnh sửa điều động' : labels[operation];
        find('#scheduleSelection').textContent = operation === 'copy' ? 'Chọn lịch nguồn, khoảng ngày và người nhận.' :
            employee ? [employee.name, shortDate(date), editingDispatch ? schedule.branchName : null, schedule?.isDraft ? 'Bản nháp · chưa công khai' : statusLabels[schedule?.status]]
            .filter(Boolean).join(' · ') :
            selectedPeople.length + ' nhân viên · ' + shortDate(data.start) + ' – ' + shortDate(data.end);
        form.elements.start.value = copyItem ? plusDays(date, 1) : date || data.start;
        form.elements.end.value = copyItem ? form.elements.start.value : date || data.end;
        form.elements.sourceStart.value = plusDays(form.elements.start.value, -7);
        form.elements.sourceEnd.value = plusDays(form.elements.end.value, -7);
        if (operation === 'copy') {
            const tomorrow = plusDays(today, 1);
            form.elements.sourceStart.value = today;
            form.elements.sourceEnd.value = today;
            form.elements.start.value = tomorrow;
            form.elements.end.value = tomorrow;
            form.elements.sourceEmployeeId.replaceChildren();
            form.elements.targetEmployeeId.replaceChildren();
            const branch = filters.elements.branchId.value;
            form.elements.copyTarget.value = 'all';
            form.elements.copyBranchId.value = branch;
        }
        form.elements.policy.value = policy;
        form.elements.note.value = schedule?.note || '';
        if (operation === 'dispatch') {
            for (const option of form.elements.supportBranchId.options) {
                option.hidden = Number(option.value) === homeBranchId;
                option.disabled = option.hidden;
            }
        }
        const shiftSelect = form.elements.shiftId; shiftSelect.dataset.lookupBranch = branchId;
        shiftSelect.replaceChildren(new Option('Tự thiết lập ca', ''));
        const shifts = data.shifts.filter(shift => !shift.branchIds.length || shift.branchIds.includes(branchId));
        for (const shift of shifts)
            shiftSelect.add(new Option(shift.code + ' · ' + JSON.parse(shift.configuration).name, shift.id));
        if (schedule?.workShiftId && !shifts.some(shift => shift.id === schedule.workShiftId))
            shiftSelect.add(new Option('Ca mẫu gốc', schedule.workShiftId));
        shiftSelect.value = schedule?.workShiftId || '';
        form.querySelector('[data-shift-editor]').toggleAttribute('data-dispatch-editor', operation === 'dispatch' || editingDispatch);
        editor.set(configuration, form.elements.start.value);
        if (operation === 'dispatch')
            editor.set({...editor.get(), name: 'Điều động'});
        applyPanels();
        modal.show();
        if (operation === 'copy') loadCopyPeople(mode);
    }

    function buildCommand() {
        const {operation, employee, schedule, selectedPeople, copyItem} = mode;
        const repeat = form.elements.repeat.value;
        const start = form.elements.start.value;
        const end = operation === 'dispatch' && employee && repeat === 'none' ? null : form.elements.end.value || null;
        if (!schedule && (!start || ((repeat !== 'none' || !employee || copyItem) && !end)))
            throw new Error('Chọn ngày bắt đầu và ngày kết thúc.');
        const days = [...form.querySelectorAll('[name=days]:checked')].map(input => Number(input.value));
        if (repeat === 'days' && !days.length) throw new Error('Chọn ít nhất một thứ.');
        const copy = operation === 'copy';
        const dispatch = operation === 'dispatch';
        const sourceStart = form.elements.sourceStart.value || null;
        const sourceEnd = form.elements.sourceEnd.value || null;
        if (copy && (!sourceStart || !sourceEnd || sourceEnd < sourceStart || end < start))
            throw new Error('Kiểm tra ngày bắt đầu và ngày kết thúc của lịch nguồn và lịch đích.');
        return {
            operation: dispatch ? 'assign' : operation,
            branchId: copy ? Number(form.elements.copyBranchId.value) || 0 : mode.branchId,
            supportBranchId: dispatch ? Number(form.elements.supportBranchId.value) : null,
            scheduleId: schedule?.id, scope: form.elements.scope.value,
            employeeIds: copy ? [] : selectedPeople, start, end,
            repeat: repeat !== 'none' ? repeat : (employee && !copyItem ? 'none' : 'range'),
            interval: Number(form.elements.interval.value), days, policy: form.elements.policy.value,
            shiftId: Number(form.elements.shiftId.value) || null,
            configuration: form.querySelector('[data-panel=assignment]').hidden ? null : editor.get(),
            note: form.elements.note.value.trim() || null,
            sourceStart, sourceEnd,
            copyTarget: copy ? form.elements.copyTarget.value : null,
            sourceEmployeeId: copy ? Number(form.elements.sourceEmployeeId.value) || null : null,
            targetEmployeeId: copy ? Number(form.elements.targetEmployeeId.value) || null : null
        };
    }

    function showImpact(body) {
        const rows = body.changes.map(change => change.after || change.before);
        const shifts = rows.filter(row => !row.isDayOff).length;
        find('#scheduleImpact').textContent = new Set(rows.map(row => row.workDate)).size +
            ' ngày · ' + new Set(rows.map(row => row.employeeId)).size + ' nhân viên · ' + shifts +
            ' ca · ' + rows.length + ' thay đổi';
        const warnings = find('#scheduleWarnings');
        warnings.replaceChildren();
        if (body.warnings.length) {
            const details = element('details', warnings, 'text-danger');
            element('summary', details, '', body.warnings.length + ' cảnh báo khi áp dụng');
            const list = element('ul', details, 'mb-0');
            for (const warning of body.warnings) element('li', list, '', warning);
        }
    }

    filters.addEventListener('submit', event => {
        event.preventDefault();
        if (filters.elements.start.value !== data.start || filters.elements.end.value !== data.end)
            customRange = true;
        load();
    });
    for (const input of [filters.elements.start, filters.elements.end]) {
        input.addEventListener('input', () => {
            customRange = true;
            filters.elements.end.setCustomValidity('');
        });
        input.addEventListener('change', () => {
            customRange = true;
            const {start, end} = filters.elements;
            if (start.validity.valid && end.validity.valid && start.value && end.value && end.value >= start.value)
                load();
        });
    }
    filters.elements.branchId.addEventListener('change', () => load());
    filters.elements.keyword.addEventListener('input', event => {
        clearTimeout(keywordTimer);
        if (!event.isComposing) keywordTimer = setTimeout(() => load(), 350);
    });
    filters.elements.keyword.addEventListener('compositionend', () => {
        clearTimeout(keywordTimer);
        keywordTimer = setTimeout(() => load(), 350);
    });
    for (const button of filters.querySelectorAll('[name=view]')) {
        button.addEventListener('change', () => {
            customRange = false;
            if (filters.elements.view.value === 'day')
                choosePeriod(data.start ? plusDays(data.start, 1) : today);
            else
                chooseCurrentPeriod();
            load();
        });
    }
    find('#scheduleToday').addEventListener('click', () => {
        customRange = false;
        chooseCurrentPeriod();
        load();
    });
    board.querySelectorAll('[data-offset]').forEach(button => button.addEventListener('click', () => {
        const direction = Number(button.dataset.offset);
        const {start, end} = filters.elements;
        if (customRange && validRange()) {
            const length = Math.round((parse(end.value) - parse(start.value)) / 86400000) + 1;
            start.value = plusDays(start.value, direction * length);
            end.value = plusDays(end.value, direction * length);
        } else {
            choosePeriod(start.value || today, direction);
        }
        load();
    }));
    const warnBeforeUnload = event => {
        saveViewState();
        if (!hasDrafts()) return;
        event.preventDefault();
        event.returnValue = '';
    };
    window.addEventListener('beforeunload', warnBeforeUnload);
    window.addEventListener('pagehide', saveViewState);
    window.addEventListener('scroll', () => {
        clearTimeout(stateTimer);
        stateTimer = setTimeout(saveViewState, 150);
    }, {capture: true, passive: true});
    document.addEventListener('pointerdown', event => {
        if (activePicker && !activePicker.menu.contains(event.target) && !activePicker.trigger.contains(event.target))
            closePicker();
    });
    document.addEventListener('keydown', event => {
        if (activePicker && event.key === 'Escape') {
            event.preventDefault();
            closePicker(true);
        }
    });
    window.addEventListener('resize', positionPicker);
    window.addEventListener('scroll', event => {
        if (activePicker && (!(event.target instanceof Node) || !activePicker.menu.contains(event.target)))
            positionPicker();
    }, true);
    find('#scheduleCancelDraft').addEventListener('click', () => {
        if (savingDraft || !hasDrafts() || !window.confirm('Hủy tất cả thay đổi chưa lưu?')) return;
        drafts.clear();
        const scroll = grids.map(node => [node.scrollLeft, node.scrollTop]);
        render();
        grids.forEach((node, index) => [node.scrollLeft, node.scrollTop] = scroll[index]);
        setStatus(find('#scheduleBatchStatus'), '');
    });
    async function saveDrafts(confirmSave = false) {
        const edits = [...drafts.values()].flatMap(rows => [...rows.values()].map(change => change.edit));
        if (savingDraft || !edits.length ||
            (confirmSave && !window.confirm('Lưu ' + edits.length + ' thay đổi lịch làm việc?'))) return false;
        const scroll = captureScroll();
        savingDraft = true;
        loadVersion++;
        grids.forEach(node => { node.inert = true; node.setAttribute('aria-busy', 'true'); });
        filters.inert = true;
        rootOperations(false);
        showStats();
        const status = find('#scheduleBatchStatus');
        setStatus(status, 'Đang lưu thay đổi…', 'loading');
        try {
            const result = await request(board.dataset.batch, edits);
            drafts.clear();
            savingDraft = false;
            const reloaded = await load(result.message, scroll);
            setStatus(status, result.message, 'success');
            return reloaded === true;
        } catch (error) {
            setStatus(status, error.message, 'danger');
            rootOperations(true);
            return false;
        } finally {
            savingDraft = false;
            filters.inert = false;
            grids.forEach(node => node.setAttribute('aria-busy', 'false'));
            showStats();
        }
    }
    find('#scheduleSaveDraft').addEventListener('click', () => saveDrafts(true));
    board.querySelectorAll('[data-operation]').forEach(button => button.addEventListener('click', () => open(button.dataset.operation)));
    form.addEventListener('input', invalidate);
    form.addEventListener('click', event => {
        if (event.target.closest('[data-shift-editor] button')) invalidate();
    });
    form.elements.repeat.addEventListener('change', applyPanels);
    form.elements.start.addEventListener('change', () => {
        if (form.elements.start.value && !form.querySelector('[data-panel=assignment]').hidden)
            editor.setDate(form.elements.start.value);
    });
    form.elements.copyTarget.addEventListener('change', () => {
        toggleCopyTarget();
        invalidate();
    });
    const resetShift = () => {
        const shift = data.shifts.find(shift => shift.id === Number(form.elements.shiftId.value));
        editor.set(shift ? JSON.parse(shift.configuration) : !form.elements.shiftId.value ? undefined :
            JSON.parse(mode.schedule.configuration));
        invalidate();
    };
    form.elements.shiftId.addEventListener('change', resetShift);
    find('#scheduleReset').addEventListener('click', resetShift);
    find('#schedulePreviousWeek').addEventListener('click', () => {
        form.elements.sourceStart.value = plusDays(form.elements.start.value, -7);
        form.elements.sourceEnd.value = plusDays(form.elements.end.value, -7);
        invalidate();
    });
    find('#scheduleDeleteItem').addEventListener('click', () => open('delete', mode.employee, mode.date, mode.schedule));
    find('#scheduleCopyItem').addEventListener('click', () => {
        const {schedule, employee, date} = mode;
        open(schedule.isDayOff ? 'off' : 'assign', employee, date, undefined, 'skip', true);
        if (schedule.configuration) editor.set(JSON.parse(schedule.configuration));
        if ([...form.elements.shiftId.options].some(option => Number(option.value) === schedule.workShiftId))
            form.elements.shiftId.value = schedule.workShiftId;
        form.elements.note.value = schedule.note || '';
        invalidate();
    });
    find('#scheduleSaveShift').addEventListener('click', async () => {
        const code = window.prompt('Nhập mã ca mẫu mới');
        if (!code?.trim()) return;
        const button = find('#scheduleSaveShift');
        const currentMode = mode;
        button.disabled = true;
        try {
            const result = await request(board.dataset.shiftSave,
                {code, branchId: currentMode.branchId, configuration: editor.get()});
            if (mode !== currentMode) return;
            data.shifts.push({...result, branchIds: [currentMode.branchId]});
            form.elements.shiftId.add(new Option(result.code + ' · ' + JSON.parse(result.configuration).name, result.id));
            form.elements.shiftId.value = result.id;
            invalidate();
            setStatus(find('#scheduleModalStatus'), 'Đã lưu ca mẫu.', 'success');
        } catch (error) {
            setStatus(find('#scheduleModalStatus'), error.message, 'danger');
        } finally {
            button.disabled = false;
        }
    });
    modalNode.addEventListener('hide.bs.modal', event => {
        if (saving) event.preventDefault();
        else modalReady = false;
    });
    function fitModalViewport() {
        if (!viewport || !modalNode.classList.contains('show')) return;
        modalNode.style.setProperty('--schedule-viewport-height', viewport.height + 'px');
        const active = document.activeElement;
        if (active?.matches('.modal-body input, .modal-body textarea, .modal-body select'))
            active.scrollIntoView({block: 'nearest'});
    }
    viewport?.addEventListener('resize', fitModalViewport);
    modalNode.addEventListener('shown.bs.modal', () => {
        modalReady = true;
        fitModalViewport();
        invalidate();
    });
    modalNode.addEventListener('hidden.bs.modal', () => {
        clearTimeout(impactTimer);
        impactVersion++;
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (!modalReady || saving || mode.copyLoading || mode.schedule?.status === 2) return;
        saving = true;
        clearTimeout(impactTimer);
        impactVersion++;
        form.inert = true;
        form.setAttribute('aria-busy', 'true');
        const status = find('#scheduleModalStatus');
        try {
            const command = buildCommand();
            setStatus(status, 'Đang kiểm tra lịch…');
            const plan = await request(board.dataset.plan, command);
            showImpact(plan);
            if (!plan.changes.length) {
                setStatus(status, 'Không có thay đổi để lưu.', 'warning');
                status.scrollIntoView({block: 'nearest'});
                return;
            }
            const destructive = plan.changes.some(change => change.after == null) || command.operation === 'lock';
            if (destructive && !window.confirm(labels[command.operation] + '? ' + find('#scheduleImpact').textContent)) {
                setStatus(status, '');
                return;
            }
            setStatus(status, 'Đang lưu lịch…');
            const result = await request(board.dataset.plan, {...command, confirmation: plan.confirmation});
            saving = false;
            form.inert = false;
            const scroll = mode.scroll;
            const closed = new Promise(resolve => modalNode.addEventListener('hidden.bs.modal', resolve, {once: true}));
            modal.hide();
            await closed;
            const message = result.message + (plan.warnings.length ? ' Có ' + plan.warnings.length + ' cảnh báo khi áp dụng.' : '');
            await load(message, scroll);
        } catch (error) {
            setStatus(status, error.message, 'danger');
            status.scrollIntoView({block: 'nearest'});
        } finally {
            saving = false;
            form.inert = false;
            form.removeAttribute('aria-busy');
        }
    });
    document.addEventListener('schedule:refresh', event => load(event.detail?.message || ''));
    const initialState = history.state?.scheduleBoard;
    if (initialState?.path === location.pathname && Array.isArray(initialState.collapsed))
        for (const key of initialState.collapsed) if (typeof key === 'string') collapsedBranches.add(key);
    restoreFilters();
    load('', initialState?.path === location.pathname ? initialState.scroll : undefined).then(loaded => {
        if (loaded && initialState?.path === location.pathname && Number.isFinite(initialState.pageTop))
            window.scrollTo(0, initialState.pageTop);
    });
})();
