import { setupLanguage, t } from './locale.js';
import { $, $$, api, escape as esc, icon, report, toast, values, dateText } from './common.js';

const settings = await api('/api/settings').catch(() => null);
setupLanguage(settings?.preferences?.language);
const passwordMinimumLength = settings?.passwordMinimumLength ?? 12;

const app = $('#admin-app');
const body = $('#admin-content');
const dialog = $('#admin-dialog');
const titles = { dashboard:'Tổng quan', accounts:'Tài khoản email', domains:'Tên miền', addresses:'Địa chỉ email', security:'Bảo mật và nhật ký' };
const descriptions = { dashboard:'Theo dõi tài khoản, lưu lượng thư và trạng thái dịch vụ.',
    accounts:'Tạo tài khoản, phân loại đơn vị và quản lý dung lượng hộp thư.',
    domains:'Quản lý tên miền thư và kiểm tra các bản ghi DNS.',
    addresses:'Quản lý alias, nhóm phân phối và chuyển tiếp.',
    security:'Theo dõi xác thực, quyền chi tiết và hàng đợi gửi.' };
const allowed = new Set(app.dataset.permissions.split(','));
let current = [...allowed].find(key => key.startsWith('admin.'))?.split('.')[1] ?? 'dashboard';
let generation = 0;
let accountPage = 1;
let accountQuery = '';
let submit;

for (const item of $$('[data-admin]')) item.hidden = !allowed.has('admin.' + item.dataset.admin);
$('#admin-menu').onclick = () => app.classList.toggle('nav-open');
$('#admin-nav').onclick = event => {
    const target = event.target.closest('[data-admin]')?.dataset.admin;
    if (target) render(target);
};

const cell = content => '<td>' + content + '</td>';
const row = cells => '<tr>' + cells.map(cell).join('') + '</tr>';
const table = (headers, rows) => '<div class="data-wrap"><table class="data-table"><thead><tr>' +
    headers.map(x => '<th>' + esc(x) + '</th>').join('') + '</tr></thead><tbody>' + rows.join('') + '</tbody></table></div>';
const chip = (text, state = '') => '<span class="pill ' + state + '">' + esc(text) + '</span>';
const metric = (name, value, glyph) => '<div class="metric"><span class="metric-icon">' + icon(glyph) +
    '</span><p>' + esc(name) + '</p><strong>' + esc(value ?? '—') + '</strong></div>';
const line = (name, content) => '<div class="admin-line"><span>' + esc(name) + '</span>' + content + '</div>';

function openDialog(title, fields, action, label = t('Lưu thay đổi')) {
    $('#admin-dialog-title').textContent = title;
    $('#admin-fields').innerHTML = fields;
    $('#admin-dialog-actions').innerHTML = action ? '<button class="primary">' + esc(label) + '</button>' : '';
    submit = action;
    if (!dialog.open) dialog.showModal();
}
$('#admin-form').onsubmit = async event => {
    event.preventDefault();
    if (!submit) return;
    const button = $('#admin-dialog-actions button');
    if (button.disabled) return;
    button.disabled = true;
    try {
        const stay = await submit(event.currentTarget);
        if (!stay) {
            dialog.close();
            await render(current);
        }
    } catch (error) { report(error); }
    finally { button.disabled = false; }
};

async function render(view) {
    if (!allowed.has('admin.' + view)) return;
    current = view;
    const token = ++generation;
    app.classList.remove('nav-open');
    $('#admin-title').textContent = t(titles[view]);
    $('#admin-crumb').textContent = t(titles[view]);
    $('#admin-description').textContent = t(descriptions[view]);
    $$('[data-admin]').forEach(button => button.classList.toggle('active',button.dataset.admin === view));
    body.innerHTML = '<div class="admin-panel muted">' + t('Đang tải…') + '</div>';
    const panel = document.createElement('div');
    try {
        await ({ dashboard,accounts,domains,addresses,security })[view](panel);
        if (generation === token) body.replaceChildren(panel);
    } catch (error) {
        if (generation === token) body.textContent = error.message;
    }
}

async function dashboard(panel) {
    const data = await api('/Admin/api/dashboard');
    const protocolStatus = status => {
        const labels = { simulated:'Mô phỏng', online:'TLS hoạt động', unconfigured:'Chưa cấu hình', unavailable:'Không khả dụng' };
        return chip(t(labels[status] ?? labels.unavailable), ['online','simulated'].includes(status) ? 'good' : 'warn');
    };
    const number = new Intl.NumberFormat(document.documentElement.lang);
    const size = data.used == null ? null : number.format(Math.round(data.used / 1048576 * 100) / 100) + ' MB';
    const max = Math.max(data.sent, data.scanned ?? 0, data.received ?? 0, data.spam ?? 0, 1);
    const charts = [[t('Thư đã gửi'),data.sent, '#dc2626'],[data.demo ? t('Thư nhận') : t('Thư Rspamd đã quét'),data.demo ? data.received : data.scanned,'#5679cb'],[t('Thư rác bị chặn'),data.spam,'#e69337']];
    panel.innerHTML = '<div class="admin-stats">' + metric(t('Tài khoản email'),data.total,'users') +
        metric(t('Đang hoạt động'),data.active,'check') + metric(t('Dung lượng đã dùng'),size,'disk') +
        metric(t('Tác vụ chờ gửi'),data.pending,'clock') + '</div><div class="admin-grid"><section class="admin-panel">' +
        '<h2>' + t('Lưu lượng thư') + '</h2><div class="chart-lines">' + charts.map(([label,count,color]) =>
            '<div><div class="chart-label"><span>' + esc(label) + '</span><strong>' + esc(count ?? '—') +
            '</strong></div><span class="chart-track"><i data-width="' + ((count ?? 0) / max * 100) + '" data-color="' + color + '"></i></span></div>'
        ).join('') + '</div></section><section class="admin-panel"><h2>' + t('Trạng thái dịch vụ') + '</h2>' +
        line(t('Máy chủ thư'),chip(t(data.status),data.status.includes('trực tuyến') ? 'good' : 'warn')) +
        line('IMAP',protocolStatus(data.imap)) + line('SMTP',protocolStatus(data.smtp)) +
        line(t('Môi trường'),chip(data.demo ? 'Demo' : 'Production')) +
        line(t('Cảnh báo gửi thư'),chip(data.alerts,data.alerts ? 'warn' : 'good')) +
        '</section></div>';
    $$('[data-width]',panel).forEach(bar => { bar.style.width = bar.dataset.width + '%'; bar.style.backgroundColor = bar.dataset.color; });
}

function accountFields(item) {
    return (item ? '' : '<label>Email<input type="email" name="email" required></label>') +
        '<label>' + t('Tên hiển thị') + '<input name="displayName" maxlength="120" value="' + esc(item?.displayName) + '" required></label>' +
        '<div class="form-grid"><label>' + t('Chi nhánh') + '<input name="branch" maxlength="100" value="' + esc(item?.branch) + '"></label>' +
        '<label>' + t('Phòng ban') + '<input name="department" maxlength="100" value="' + esc(item?.department) + '"></label></div>' +
        '<label>' + t('Dung lượng (MiB)') + '<input type="number" name="quotaMiB" min="1" max="1048576" value="' + (item?.quotaMiB ?? 1024) + '" required></label>' +
        (item ? '' : '<label>' + t('Mật khẩu ban đầu') + '<input type="password" name="password" minlength="' + passwordMinimumLength + '" maxlength="200" autocomplete="new-password" required></label>');
}

async function accounts(panel) {
    const data = await api('/Admin/api/accounts?' + new URLSearchParams({q:accountQuery,page:accountPage}));
    panel.innerHTML = '<section class="admin-panel"><div class="section-toolbar"><input id="admin-search" type="search" placeholder="' + t('Tìm tài khoản') + '" aria-label="' + t('Tìm tài khoản') + '" value="' + esc(accountQuery) +
        '"><div class="toolbar-space"></div><button class="secondary" id="account-import">' + icon('plus') + t('Nhập Excel') + '</button>' +
        '<a class="secondary" href="/Admin/api/accounts/export">' + icon('down') + t('Xuất Excel') + '</a><button class="primary" id="account-new">' + icon('plus') + t('Tạo tài khoản') + '</button></div>' +
        table([t('Tài khoản'),t('Chi nhánh / Phòng ban'),t('Dung lượng'),t('Trạng thái'),t('Thao tác')],data.items.map(item => row([
            '<strong>' + esc(item.displayName) + '</strong><br><span class="muted">' + esc(item.email) + '</span>',
            esc([item.branch,item.department].filter(Boolean).join(' / ')), esc(item.quotaMiB) + ' MiB',
            chip(item.disabled ? t('Đã khóa') : t('Hoạt động'), item.disabled ? 'warn' : 'good'),
            '<button class="icon-button" aria-label="' + t('Sửa tài khoản') + '" title="' + t('Sửa') + '" data-id="' + esc(item.id) + '" data-command="edit">' + icon('write') + '</button>' +
            '<button class="icon-button" aria-label="' + t('Khóa hoặc mở tài khoản') + '" title="' + (item.disabled ? t('Mở khóa') : t('Khóa')) + '" data-id="' + esc(item.id) + '" data-command="state">' + icon('shield') + '</button>' +
            '<button class="icon-button" aria-label="' + t('Đặt lại mật khẩu') + '" title="' + t('Đặt lại mật khẩu') + '" data-id="' + esc(item.id) + '" data-command="password">' + icon('settings') + '</button>' +
            '<button class="icon-button" aria-label="' + t('Đồng bộ Mailcow') + '" title="' + t('Đồng bộ Mailcow') + '" data-id="' + esc(item.id) + '" data-command="sync">' + icon('refresh') + '</button>'
        ]))) + '<div class="section-toolbar"><span class="toolbar-space"></span><button class="icon-button" id="accounts-prev" aria-label="' + t('Trang trước') + '" ' +
        (accountPage === 1 ? 'disabled' : '') + '>' + icon('chevron-left') + '</button><span>Trang ' + accountPage +
        '</span><button class="icon-button" id="accounts-next" aria-label="Trang sau" ' + (data.more ? '' : 'disabled') + '>' + icon('chevron-right') + '</button></div></section>';
    $('#admin-search',panel).onchange = event => { accountQuery = event.target.value; accountPage = 1; render('accounts'); };
    $('#accounts-prev',panel).onclick = () => { accountPage--; render('accounts'); };
    $('#accounts-next',panel).onclick = () => { accountPage++; render('accounts'); };
    $('#account-new',panel).onclick = () => openDialog(t('Tạo tài khoản'),accountFields(), async form => {
        const input = values(form);
        await api('/Admin/api/accounts','POST',{...input,quotaMiB:Number(input.quotaMiB)});
        toast('Đã tạo tài khoản.');
    },t('Tạo tài khoản'));
    $('#account-import',panel).onclick = () => openDialog(t('Nhập tài khoản từ Excel'),'<p class="muted">' + t('Dùng các cột Email, DisplayName, Branch, Department, QuotaMiB và Password. Tối đa 100 tài khoản mỗi lần.') + '</p>' +
        '<input type="file" name="file" accept=".xlsx" required aria-label="' + t('Tệp Excel') + '">',async form => {
        const result = await api('/Admin/api/accounts/import','POST',new FormData(form));
        openDialog(t('Kết quả nhập Excel'),table([t('Dòng'),t('Trạng thái')],result.map(item => row([esc(item.row),esc(t(item.status))]))),null);
        return true;
    },t('Nhập tài khoản'));
    panel.onclick = event => {
        const button = event.target.closest('[data-id]');
        if (!button) return;
        const item = data.items.find(x => x.id === button.dataset.id);
        const path = '/Admin/api/accounts/' + encodeURIComponent(item.id);
        const command = button.dataset.command;
        if (command === 'edit') openDialog(t('Cập nhật tài khoản'),accountFields(item),async form => {
            const input = values(form);
            await api(path,'PUT',{...input,quotaMiB:Number(input.quotaMiB)});
            toast('Đã cập nhật tài khoản.');
        });
        if (command === 'password') openDialog(t('Đặt lại mật khẩu'),'<p>' + esc(item.email) + '</p><label>' + t('Mật khẩu mới') + '<input type="password" name="password" minlength="' + passwordMinimumLength + '" maxlength="200" autocomplete="new-password" required></label>',
            async form => { await api(path + '/password','POST',values(form)); toast('Đã đặt lại mật khẩu.'); });
        if (command === 'state') openDialog(item.disabled ? t('Mở khóa tài khoản') : t('Khóa tài khoản'),'<p>' + esc(item.email) + '</p>',
            async () => { await api(path + '/state','POST',{disabled:!item.disabled}); toast('Đã cập nhật trạng thái.'); },item.disabled ? 'Mở khóa' : 'Khóa');
        if (command === 'sync') api(path + '/sync','POST',{}).then(() => { toast('Đã đối chiếu trạng thái.'); return render('accounts'); }).catch(report);
    };
}

async function domains(panel) {
    const items = await api('/Admin/api/domains');
    panel.innerHTML = '<section class="admin-panel"><div class="section-toolbar"><h2>' + t('Tên miền email') + '</h2><div class="toolbar-space"></div>' +
        '<button class="primary" id="add-domain">' + icon('plus') + t('Thêm tên miền') + '</button></div>' +
        table([t('Tên miền'),t('Mô tả'),t('Kiểm tra')],items.map(item => row([
            esc(item.key),esc(item.value),'<button class="secondary" data-dns="' + esc(item.key) + '">' + t('Kiểm tra DNS và TLS') + '</button>'
        ]))) + '</section>';
    $('#add-domain',panel).onclick = () => openDialog(t('Thêm tên miền'),'<label>' + t('Tên miền') + '<input name="key" required></label><label>' + t('Mô tả') + '<input name="value" maxlength="250"></label><label class="inline-check"><input name="type" type="checkbox" value="provision"> ' + t('Tạo trên Mailcow nếu dùng Production') + '</label>',
        async form => { await api('/Admin/api/domains','POST',values(form)); toast('Đã lưu tên miền.'); });
    panel.onclick = event => {
        const domain = event.target.closest('[data-dns]')?.dataset.dns;
        if (!domain) return;
        openDialog(t('Kiểm tra') + ' ' + domain,'<label>DKIM selector<input name="selector" value="dkim" maxlength="63"></label>',async form => {
            const results = await api('/Admin/api/domains/check?' + new URLSearchParams({domain,...values(form)}));
            openDialog(t('Kết quả kiểm tra') + ' ' + domain,table([t('Bản ghi'),t('Kết quả'),t('Chi tiết')],results.map(x =>
                row([esc(x.record),chip(x.ok ? t('Đạt') : t('Cần kiểm tra'),x.ok ? 'good' : 'warn'),esc(x.detail)]))),null);
            return true;
        },t('Kiểm tra'));
    };
}

async function addresses(panel) {
    const items = await api('/Admin/api/addresses');
    const names = {alias:'Alias',group:t('Nhóm phân phối'),forward:t('Chuyển tiếp'),shared:t('Hộp thư dùng chung')};
    panel.innerHTML = '<section class="admin-panel"><div class="section-toolbar"><h2>' + t('Địa chỉ email') + '</h2><div class="toolbar-space"></div>' +
        '<button class="primary" id="new-address">' + icon('plus') + t('Thêm địa chỉ') + '</button></div>' +
        table([t('Địa chỉ'),t('Loại'),t('Địa chỉ đích / Thành viên'),''],items.map(item => {
            const [type,target] = item.value.split('|');
            return row([esc(item.key),esc(names[type]),esc(target),'<button class="icon-button" data-address="' + esc(item.key) + '" title="' + t('Chỉnh sửa') + '" aria-label="' + t('Chỉnh sửa') + '">' + icon('write') + '</button>']);
        })) + '</section>';
    function edit(item) {
        const [type,target] = item?.value.split('|') ?? [];
        openDialog(item ? t('Cập nhật địa chỉ email') : t('Thêm địa chỉ email'),
            '<label>' + t('Địa chỉ') + '<input name="key" type="email" value="' + esc(item?.key) + '" ' + (item ? 'readonly' : '') + ' required></label>' +
            '<label>' + t('Loại') + '<select name="type">' + Object.entries(names).filter(([key]) => !item || key === type)
                .map(([key,label]) => '<option value="' + key + '">' + label + '</option>').join('') +
            '</select></label><label>' + t('Địa chỉ đích hoặc thành viên') + '<input name="value" value="' + esc(target) +
            '" placeholder="' + t('Phân cách địa chỉ bằng dấu phẩy') + '" required></label>',
            async form => { await api('/Admin/api/addresses','POST',values(form)); toast('Đã lưu địa chỉ.'); });
    }
    $('#new-address',panel).onclick = () => edit();
    panel.onclick = event => {
        const address = event.target.closest('[data-address]')?.dataset.address;
        if (address) edit(items.find(item => item.key === address));
    };
}

async function security(panel) {
    const data = await api('/Admin/api/security');
    panel.innerHTML = '<section class="admin-panel"><div class="section-toolbar"><h2>' + t('Quyền theo chức năng') + '</h2><div class="toolbar-space"></div>' +
        (app.dataset.assign === 'true' ? '<button class="secondary" id="roles">' + t('Đổi vai trò') + '</button><button class="primary" id="permissions">' + t('Cấp hoặc thu hồi quyền') + '</button>' : '') + '</div>' +
        table([t('Tài khoản'),t('Xác thực hai lớp')],data.users.map(user => row([esc(user.email),chip(user.twoFactorEnabled ? t('Đã bật') : t('Chưa bật'),user.twoFactorEnabled ? 'good' : '')]))) +
        '</section><section class="admin-panel"><div class="section-toolbar"><h2>' + t('Chính sách gửi và chống spam') + '</h2><div class="toolbar-space"></div>' +
        '<button class="secondary" id="mail-policy">' + t('Thiết lập chính sách hộp thư') + '</button></div>' +
        (data.postfix ? table([t('Mã hàng đợi Postfix'),t('Trạng thái'),t('Dung lượng (byte)')],data.postfix.map(x => row([esc(x.id),esc(x.state),esc(x.size)]))) : '') +
        '</section><section class="admin-panel"><h2>' + t('Cảnh báo đăng nhập') + '</h2>' +
        (data.alerts.length ? table([t('Tài khoản'),t('Lần thất bại trong giờ qua')],data.alerts.map(x => row([esc(x.account),esc(x.count)]))) :
            '<p class="muted">' + t('Chưa có tài khoản đạt ngưỡng 5 lần đăng nhập thất bại trong giờ qua.') + '</p>') +
        '</section><section class="admin-panel"><h2>' + t('Hàng đợi gửi thư') + '</h2>' +
        table([t('Mã tác vụ'),t('Thời điểm'),t('Trạng thái'),t('Ghi chú')],data.jobs.map(x => row([esc(x.id),esc(dateText(x.due,true)),esc(x.status),esc(t(x.note))]))) +
        '</section><section class="admin-panel"><h2>' + t('Nhật ký đăng nhập và quản trị') + '</h2>' +
        table([t('Thời điểm'),t('Người thực hiện'),t('Hoạt động'),t('Đối tượng')],data.logs.map(x => row([esc(dateText(x.at,true)),esc(x.actor),esc(x.action),esc(x.target)]))) + '</section>';
    $('#mail-policy',panel).onclick = () => openDialog(t('Chính sách hộp thư'),
        '<label>' + t('Tài khoản') + '<select name="id">' + data.users.map(user => '<option value="' + esc(user.id) + '">' + esc(user.email) + '</option>').join('') + '</select></label>' +
        '<label>' + t('Thao tác') + '<select name="action"><option value="rate">' + t('Giới hạn gửi') + '</option><option value="block">' + t('Chặn người gửi') + '</option><option value="allow">' + t('Cho phép người gửi') + '</option></select></label>' +
        '<label>' + t('Email người gửi') + '<input name="sender" type="email"></label><label>' + t('Số thư (0 để bỏ giới hạn)') + '<input name="limit" type="number" min="0" max="100000" value="0"></label>' +
        '<label>' + t('Đơn vị') + '<select name="frame"><option value="m">' + t('Mỗi phút') + '</option><option value="h">' + t('Mỗi giờ') + '</option><option value="d">' + t('Mỗi ngày') + '</option></select></label>',
        async form => {
            const input = values(form);
            await api('/Admin/api/security/mail-policy','POST',{...input,limit:Number(input.limit)});
            toast('Đã áp dụng chính sách.');
        });
    const roles = $('#roles',panel);
    if (roles) roles.onclick = () => openDialog(t('Đổi vai trò'),'<label>' + t('Tài khoản') + '<select name="id">' +
        data.users.map(user => '<option value="' + esc(user.id) + '">' + esc(user.email) + '</option>').join('') +
        '</select></label><label>' + t('Vai trò') + '<select name="role"><option value="Employee">Employee</option><option value="MailAdmin">MailAdmin</option></select></label>',
        async form => { await api('/Admin/api/security/role','POST',values(form)); toast('Đã cập nhật vai trò.'); });
    const permissions = $('#permissions',panel);
    if (permissions) permissions.onclick = () => openDialog(t('Quyền quản trị'),'<label>' + t('Tài khoản') + '<select name="id">' +
        data.users.map(user => '<option value="' + esc(user.id) + '">' + esc(user.email) + '</option>').join('') +
        '</select></label><label>' + t('Quyền') + '<select name="permission">' + data.permissions.map(x => '<option value="' + esc(x) + '">' + esc(t(titles[x.split('.')[1]])) + '</option>').join('') +
        '</select></label><label>' + t('Thao tác') + '<select name="grant"><option value="true">' + t('Cấp quyền') + '</option><option value="false">' + t('Thu hồi quyền') + '</option></select></label>',
        async form => {
            const input = values(form);
            await api('/Admin/api/security/permission','POST',{...input,grant:input.grant === 'true'});
            toast('Đã lưu phân quyền.');
        });
}

render(current);
