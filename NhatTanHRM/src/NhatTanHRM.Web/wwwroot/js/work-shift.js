window.AppForms.register("work-shift", scope => {
    const randomColor = previous => {
        const colors = ['#dc2626', '#2563eb', '#16a34a', '#9333ea', '#ea580c', '#0891b2', '#c026d3', '#4f46e5', '#0d9488', '#ca8a04', '#e11d48', '#475569']
            .filter(color => color !== previous?.toLowerCase());
        return colors[Math.floor(Math.random() * colors.length)];
    };
    const period = () => ({start: '', end: '', startDay: 0, endDay: 0, checkIn: true, checkOut: true, breaks: []});
    const empty = () => ({
        name: '',
        description: '',
        color: '#dc2626',
        workCredit: 1,

        lateMinutes: 0,
        earlyMinutes: 0,

        checkInBefore: 60,
        checkInAfter: 120,

        checkOutBefore: 120,
        checkOutAfter: 120,

        periods: [period()]
    });    const minute = (time, day) => {
        if (!time) return NaN;
        const [hours, minutes] = time.split(':').map(Number);
        return Number(day) * 1440 + hours * 60 + minutes;
    };
    const duration = (item) => minute(item.end, item.endDay) - minute(item.start, item.startDay);
    const input = (parent, title, type, value, properties = {}) => {
        const label = document.createElement('label');
        label.className = type === 'checkbox' ? 'form-check-label d-inline-flex gap-2 align-items-center' : 'form-label mb-0';
        const field = document.createElement('input');
        field.type = type;
        field.className = type === 'checkbox' ? 'form-check-input mt-0' : 'form-control form-control-sm';
        if (type === 'checkbox') field.checked = value;
        else field.value = value ?? '';
        Object.assign(field, properties);
        if (type === 'checkbox') label.append(field, title);
        else label.append(title, field);
        parent.append(label);
        return field;
    };
    const container = (parent, className) => {
        const element = document.createElement('div');
        element.className = className;
        parent.append(element);
        return element;
    };
    const button = (parent, title, action) => {
        const element = document.createElement('button');
        element.type = 'button';
        element.className = 'btn btn-sm btn-outline-secondary';
        element.textContent = title;
        element.addEventListener('click', action);
        parent.append(element);
        return element;
    };

    let timeFieldId = 0;
    function addTimePicker(field) {
        field.addEventListener('input', () => {
            if (/^[0-9]{4}$/.test(field.value))
                field.value = field.value.slice(0, 2) + ':' + field.value.slice(2);
        });
        const label = field.parentElement;
        const wrapper = document.createElement('div');
        label.before(wrapper);
        wrapper.append(label);
        field.id = 'work-shift-time-' + ++timeFieldId;
        label.htmlFor = field.id;

        const group = container(wrapper, 'input-group input-group-sm');
        group.append(field);
        field.dataset.bsToggle = 'dropdown';
        field.dataset.bsAutoClose = 'outside';
        field.dataset.timePicker = '';
        field.autocomplete = 'off';
        field.setAttribute('aria-expanded', 'false');
        field.addEventListener('keydown', event => {
            if (event.key === 'ArrowDown') {
                event.preventDefault();
                bootstrap.Dropdown.getOrCreateInstance(field).show();
                hours.focus();
            }
        });

        const menu = container(group, 'dropdown-menu p-2');
        const controls = container(menu, 'd-flex align-items-center gap-2');
        function selectTimePart(name) {
            const select = document.createElement('select');
            select.className = 'form-select form-select-sm';
            select.setAttribute('aria-label', name);
            controls.append(select);
            return select;
        }
        const hours = selectTimePart('Giờ (00–23)');
        const minutes = selectTimePart('Phút (00–59)');
        const updateTime = () => {
            if (!hours.value) hours.value = '00';
            if (!minutes.value) minutes.value = '00';
            field.value = hours.value + ':' + minutes.value;
            field.dispatchEvent(new Event('input', {bubbles: true}));
        };
        hours.addEventListener('change', updateTime);
        minutes.addEventListener('change', updateTime);
        field.addEventListener('show.bs.dropdown', () => {
            if (!hours.options.length) {
                hours.add(new Option('Giờ', ''));
                minutes.add(new Option('Phút', ''));
                hours.options[0].disabled = true;
                minutes.options[0].disabled = true;
                for (let hour = 0; hour < 24; hour++) hours.add(new Option(String(hour).padStart(2, '0')));
                for (let minute = 0; minute < 60; minute++) minutes.add(new Option(String(minute).padStart(2, '0')));
            }
            const [hour, minute] = field.checkValidity() && field.value ? field.value.split(':') : ['', ''];
            hours.value = hour;
            minutes.value = minute;
        });
    }

    window.createWorkShiftEditor = (root, initial) => {
        const controls = [];
        const shiftForm = root.closest('[data-shift-form]');
        let calendarDate;
        let config = structuredClone(initial ?? empty());
        if (!initial && shiftForm && !shiftForm.elements.Id?.value) config.color = randomColor();
        const read = () => {
            for (const control of controls) control();
            const result = structuredClone(config);
            if (shiftForm) {
                for (const item of result.periods) {
                    if (item.startDay === item.endDay && duration(item) < 0)
                        item.endDay++;
                    if (item.endDay <= item.startDay) continue;
                    for (const pause of item.breaks) {
                        if (pause.startDay !== item.startDay || pause.endDay !== item.startDay) continue;
                        const start = minute(item.start, item.startDay);
                        if (minute(pause.start, pause.startDay) < start) pause.startDay++;
                        if (minute(pause.end, pause.endDay) < start) pause.endDay++;
                    }
                }
            }
            return result;
        };
        const field = (parent, title, type, item, key, properties) => {
            const node = input(parent, title, type, item[key], properties);
            controls.push(() => {
                item[key] = type === 'checkbox' ? node.checked :
                    type === 'number' ? (node.value === '' && key === 'workCredit' ? null : Number(node.value)) : node.value;
            });
            return node;
        };
        const display = () => {
            const total = read().periods.reduce((sum, item) =>
                sum + duration(item) - item.breaks.reduce((minutes, pause) => minutes + (pause.paid ? 0 : duration(pause)), 0), 0);
            root.querySelector('output').textContent = Number.isFinite(total) && total >= 0 ? 'Dự kiến ' + Math.floor(total / 60) + ' giờ ' + (total % 60) + ' phút' : 'Kiểm tra giờ bắt đầu và kết thúc';
        };
        const change = (action) => {
            read();
            action();
            render();
        };
        const millisecondsPerDay = 86400000;
        const dateAtOffset = offset => new Date(Date.parse(calendarDate) + offset * millisecondsPerDay)
            .toISOString().slice(0, 10);
        const dateTime = (parent, title, item, key) => {
            const dayKey = key + 'Day';
            const value = item[key] ? dateAtOffset(item[dayKey]) + 'T' + item[key] : '';
            const node = input(parent, title, 'datetime-local', value, {
                required: true, min: calendarDate + 'T00:00',
                max: root.hasAttribute('data-dispatch-editor') ? '9999-12-31T23:59' : dateAtOffset(6) + 'T23:59'
            });
            node.setAttribute(key === 'start' ? 'data-date-start' : 'data-date-end', '');
            controls.push(() => {
                const [date, time] = node.value.split('T');
                item[key] = time || '';
                if (time) item[dayKey] = (Date.parse(date) - Date.parse(calendarDate)) / millisecondsPerDay;
            });
        };
        const times = (parent, item) => {
            if (calendarDate || !shiftForm) parent.dataset.dateRange = '';
            if (calendarDate) {
                dateTime(parent, 'Ngày giờ bắt đầu', item, 'start');
                dateTime(parent, 'Ngày giờ kết thúc', item, 'end');
                return;
            }
            const timeOptions = {
                required: true, placeholder: 'HH:mm', maxLength: 5,
                pattern: '(?:[01][0-9]|2[0-3]):[0-5][0-9]'
            };
            addTimePicker(field(parent, 'Giờ bắt đầu (24 giờ)', 'text', item, 'start', timeOptions));
            if (!shiftForm)
                field(parent, 'Ngày bắt đầu (+)', 'number', item, 'startDay', {min: 0, max: 6, required: true})
                    .setAttribute('data-date-start', '');
            addTimePicker(field(parent, 'Giờ kết thúc (24 giờ)', 'text', item, 'end', timeOptions));
            if (!shiftForm)
                field(parent, 'Ngày kết thúc (+)', 'number', item, 'endDay', {min: 0, max: 6, required: true})
                    .setAttribute('data-date-end', '');
        };
        function render() {
            for (const toggle of root.querySelectorAll('[data-time-picker]'))
                bootstrap.Dropdown.getInstance(toggle)?.dispose();
            root.replaceChildren();
            controls.length = 0;
            const general = container(root, 'd-flex flex-wrap align-items-end gap-2 mb-3');
            field(general, 'Tên ca', 'text', config, 'name', {required: true, maxLength: 100});
            field(general, 'Mô tả', 'text', config, 'description', {maxLength: 1000});
            const color = field(general, 'Màu', 'color', config, 'color');
            color.classList.add('form-control-color');
            const randomize = button(general, 'Màu ngẫu nhiên', () => {
                color.value = randomColor(color.value);
                config.color = color.value;
                color.dispatchEvent(new Event('input', { bubbles: true }));
                color.dispatchEvent(new Event('change', { bubbles: true }));
            });
            randomize.dataset.shiftRandomColor = '';
            field(general, 'Số công quy đổi', 'number', config, 'workCredit', {min: 0, max: 9999.99, step: 0.01});
            config.periods.forEach((item, index) => {
                const card = container(root, 'shift-period-card');
                const heading = document.createElement('strong');
                heading.textContent = 'Khung giờ ' + (index + 1);
                card.append(heading);
                const row = container(card, 'd-flex flex-wrap align-items-end gap-2 mt-1');
                times(row, item);
                const attendanceRow = container(
                    card,
                    'shift-attendance-options'
                );

                field(
                    attendanceRow,
                    'Yêu cầu chấm công vào',
                    'checkbox',
                    item,
                    'checkIn'
                );

                field(
                    attendanceRow,
                    'Yêu cầu chấm công ra',
                    'checkbox',
                    item,
                    'checkOut'
                );
                if (config.periods.length > 1)
                    button(row, 'Xóa khung giờ', () => change(() => config.periods.splice(index, 1)));
                item.breaks.forEach((pause, pauseIndex) => {
                    const pauseRow = container(card, 'shift-break-row');
                    pauseRow.append('Khoảng nghỉ');
                    times(pauseRow, pause);
                    field(pauseRow, 'Tính giờ làm', 'checkbox', pause, 'paid');
                    button(pauseRow, 'Xóa khoảng nghỉ', () => change(() => item.breaks.splice(pauseIndex, 1)));
                });
                button(container(card, 'mt-2'), 'Thêm khoảng nghỉ', () => change(() =>
                    item.breaks.push({ start: '', end: '', startDay: item.startDay, endDay: item.startDay, paid: false })));
            });
            const footer = container(root, 'd-flex flex-wrap align-items-center gap-3 mb-3');
            button(footer, 'Thêm khung giờ', () => change(() => config.periods.push(period())));
            footer.append(document.createElement('output'));

            // ========================================
            // QUY ĐỊNH CHẤM CÔNG
            // ========================================

            const attendance = container(
                root,
                'shift-attendance-card'
            );

            const attendanceHeading = document.createElement('h6');

            attendanceHeading.className = 'fw-bold mb-2';
            attendanceHeading.textContent = 'Quy định chấm công';

            attendance.append(attendanceHeading);

            const attendanceDescription = document.createElement('p');

            attendanceDescription.className = 'text-muted small mb-3';

            attendanceDescription.textContent =
                'Thiết lập khoảng thời gian nhận lượt chấm công ' +
                'và dung sai của ca làm việc. Đơn vị: phút.';

            attendance.append(attendanceDescription);

            const attendanceFields = container(
                attendance,
                'shift-attendance-grid'
            );

            const numberOptions = {
                min: 0,
                step: 1,
                required: true
            };

            const createGroup = (title, icon, description) => {
                const group = container(
                    attendanceFields,
                    'shift-rule-group'
                );

                const header = container(group, 'shift-rule-header');

                header.innerHTML = `
        <div class="shift-rule-icon">
            <i class="bi ${icon}"></i>
        </div>
        <div>
            <strong>${title}</strong>
            <small>${description}</small>
        </div>
    `;

                return group;
            };

            // NHÓM GIỜ ĐẾN

            const checkInGroup = createGroup(
                'Giờ đến',
                'bi-box-arrow-in-right',
                'Khoảng nhận chấm công vào'
            );

            field(
                checkInGroup,
                'Trước giờ bắt đầu (phút)',
                'number',
                config,
                'checkInBefore',
                numberOptions
            );

            field(
                checkInGroup,
                'Sau giờ bắt đầu (phút)',
                'number',
                config,
                'checkInAfter',
                numberOptions
            );

            // NHÓM GIỜ VỀ

            const checkOutGroup = createGroup(
                'Giờ về',
                'bi-box-arrow-right',
                'Khoảng nhận chấm công ra'
            );

            field(
                checkOutGroup,
                'Trước giờ kết thúc (phút)',
                'number',
                config,
                'checkOutBefore',
                numberOptions
            );

            field(
                checkOutGroup,
                'Sau giờ kết thúc (phút)',
                'number',
                config,
                'checkOutAfter',
                numberOptions
            );

            // NHÓM DUNG SAI

            const toleranceGroup = createGroup(
                'Dung sai',
                'bi-stopwatch',
                'Ngưỡng sai lệch thời gian'
            );

            field(
                toleranceGroup,
                'Đi muộn (phút)',
                'number',
                config,
                'lateMinutes',
                numberOptions
            );

            field(
                toleranceGroup,
                'Về sớm (phút)',
                'number',
                config,
                'earlyMinutes',
                numberOptions
            );
            display();
        }
        root.addEventListener('input', display);
        render();
        return {
            get: read,
            set(value = empty(), date = calendarDate) {
                config = structuredClone(value);
                calendarDate = date;
                render();
            },
            setDate(date) {
                if (date === calendarDate) return;
                read();
                calendarDate = date;
                render();
            }
        };
    };

    scope.querySelectorAll('[data-shift-form]').forEach(form => {
        const hidden = form.querySelector('[data-shift-configuration]');
        let configuration;
        try { configuration = JSON.parse(hidden.value); } catch { configuration = undefined; }
        const root = form.querySelector('[data-shift-editor]');
        const editor = window.createWorkShiftEditor(root, configuration?.periods?.length ? configuration : undefined);
        if (root.dataset.readonly === 'true')
            root.querySelectorAll('button').forEach(node => node.hidden = true);
        const selectAllBranches = form.querySelector('[data-select-all-branches]');
        if (selectAllBranches) {
            const branches = Array.from(form.querySelectorAll('input[type="checkbox"][name="BranchIds"]'));
            const allSelected = () => branches.length > 0 && branches.every(branch => branch.checked);
            const updateSelectAll = () => {
                selectAllBranches.disabled = branches.length === 0;
                selectAllBranches.textContent = allSelected() ? 'Bỏ chọn tất cả' : 'Chọn tất cả';
            };
            selectAllBranches.addEventListener('click', () => {
                const checked = !allSelected();
                branches.forEach(branch => branch.checked = checked);
                updateSelectAll();
            });
            branches.forEach(branch => branch.addEventListener('change', updateSelectAll));
            updateSelectAll();
        }
        form.addEventListener('submit', () => hidden.value = JSON.stringify(editor.get()));
    });
    scope.querySelectorAll('[data-confirm-delete]').forEach(form => form.addEventListener('submit', event => {
        if (!window.confirm(form.dataset.confirmDelete || 'Bạn có chắc muốn xóa ca này?')) event.preventDefault();
    }));
});
