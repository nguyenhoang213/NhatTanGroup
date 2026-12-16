import { $, api, escape as esc, icon, report, toast, dateText, values } from './common.js';
import { t } from './locale.js';

function table(headers, rows) {
    return '<div class="data-wrap"><table class="data-table"><thead><tr>' + headers.map(x => '<th>' + esc(x) + '</th>').join('') +
        '</tr></thead><tbody>' + rows.join('') + '</tbody></table></div>';
}

function row(cells) { return '<tr>' + cells.map(value => '<td>' + value + '</td>').join('') + '</tr>'; }
function formError(action) { return event => { event.preventDefault(); action(event.currentTarget).catch(report); }; }

export async function renderContacts(root, context) {
    root.innerHTML = '<div class="section-toolbar"><h2>' + t('Liên hệ') + '</h2><div class="toolbar-space"></div><input type="search" id="contact-search" aria-label="' + t('Tìm liên hệ') + '" placeholder="' + t('Tên, email hoặc đơn vị') + '"></div>' +
        '<div id="contact-results"></div><div class="settings-block"><h3>' + t('Thêm liên hệ cá nhân') + '</h3><form id="contact-add">' +
        '<input name="name" placeholder="' + t('Tên liên hệ') + '" aria-label="' + t('Tên liên hệ') + '" maxlength="120" required>' +
        '<input name="email" type="email" placeholder="Email" aria-label="Email" required>' +
        '<input name="group" placeholder="' + t('Nhóm') + '" aria-label="' + t('Nhóm') + '" maxlength="100"><button class="primary">' + t('Thêm') + '</button></form></div>';
    let request;
    async function load() {
        request?.abort();
        request = new AbortController();
        const contacts = await api('/api/contacts?q=' + encodeURIComponent($('#contact-search',root).value),'GET',undefined,request.signal);
        $('#contact-results',root).innerHTML = table([t('Tên'),'Email',t('Nhóm'),t('Chi nhánh'),t('Phòng ban'),''], contacts.map(item => row([
            esc(item.name), '<button class="secondary" data-contact="' + esc(item.email) + '">' + esc(item.email) + '</button>',
            esc(item.id ? item.group || t('Cá nhân') : t('Công ty')), esc(item.branch), esc(item.department),
            item.id ? '<button class="icon-button" data-remove-contact="' + item.id + '" aria-label="' + t('Xóa liên hệ') + '">' + icon('trash') + '</button>' : ''
        ])));
    }
    let timer;
    $('#contact-search',root).oninput = () => { clearTimeout(timer); timer = setTimeout(() => load().catch(report),220); };
    $('#contact-add',root).onsubmit = formError(async form => {
        await api('/api/contacts','POST',values(form));
        form.reset();
        await load();
        toast('Đã thêm liên hệ.');
    });
    root.onclick = event => {
        const button = event.target.closest('[data-contact],[data-remove-contact]');
        if (button?.dataset.contact) context.compose({to:button.dataset.contact});
        if (button?.dataset.removeContact) api('/api/contacts/' + button.dataset.removeContact,'DELETE').then(load).catch(report);
    };
    await load();
}

export async function renderJobs(root) {
    const jobs = await api('/api/jobs');
    const statuses = {Queued:t('Chờ gửi'),Sending:t('Đang gửi'),Sent:t('Đã gửi'),Unknown:t('Cần đối soát'),Failed:t('Thất bại'),Cancelled:t('Đã hủy')};
    root.innerHTML = '<div class="section-toolbar"><h2>' + t('Hàng đợi gửi') + '</h2><div class="toolbar-space"></div><button class="secondary" id="reload-jobs">' + t('Làm mới') + '</button></div>' +
        (jobs.length ? table([t('Thời điểm'),t('Trạng thái'),t('Ghi chú'),''],jobs.map(job => row([
            esc(dateText(job.due,true)), '<span class="pill">' + esc(statuses[job.status] ?? job.status) + '</span>', esc(t(job.note)),
            job.status === 'Queued' ? '<button class="secondary" data-cancel-job="' + esc(job.id) + '">' + t('Hủy hẹn giờ') + '</button>' : ''
        ]))) : '<div class="empty">' + icon('clock') + t('Chưa có thư trong hàng đợi.') + '</div>');
    $('#reload-jobs',root).onclick = () => renderJobs(root).catch(report);
    root.onclick = event => {
        const id = event.target.closest('[data-cancel-job]')?.dataset.cancelJob;
        if (id) api('/api/jobs/' + id + '/cancel','POST',{}).then(() => renderJobs(root)).catch(report);
    };
}

export async function renderSettings(root, context) {
    const settings = await api('/api/settings');
    const options = (value, list) => list.map(([key,label]) => '<option value="' + key + '" ' + (value === key ? 'selected' : '') + '>' + label + '</option>').join('');
    root.innerHTML = '<h2>' + t('Thông tin tài khoản') + '</h2><p class="muted">' + esc(settings.email) + ' · ' + esc(settings.branch) + ' · ' + esc(settings.department) + '</p>' +
        '<form class="settings-form" id="preferences"><label>' + t('Tên hiển thị') + '<input name="displayName" maxlength="120" required value="' + esc(settings.displayName) + '"></label>' +
        '<label>' + t('Chữ ký email') + ' <span class="muted">' + t('Có thể dùng HTML cơ bản.') + '</span><textarea name="signature" maxlength="10000">' + esc(settings.signature) + '</textarea></label>' +
        '<div class="form-grid"><label>' + t('Giao diện') + '<select name="theme">' + options(settings.theme,[['light',t('Sáng')],['dark',t('Tối')]]) + '</select></label>' +
        '<label>' + t('Chế độ đọc thư') + '<select name="readingMode">' + options(settings.readingMode,[['page',t('Toàn trang')],['split',t('Chia khung')]]) + '</select></label></div>' +
        '<label>' + t('Ngôn ngữ') + '<select name="language">' +
        options(settings.preferences.language ?? 'vi',[['vi','Tiếng Việt'],['en','English']]) + '</select></label>' +
        '<label class="inline-check"><input name="notifications" type="checkbox" ' + (settings.notifications ? 'checked' : '') + '> ' + t('Thông báo thư mới trong ứng dụng') + '</label>' +
        (settings.mailSettings ? '<label>' + t('Trả lời khi vắng mặt') + '<textarea name="away" maxlength="2000" placeholder="' + t('Để trống để tắt') + '">' + esc(settings.preferences.away) + '</textarea></label>' +
        '<label>' + t('Chuyển tiếp email') + '<input name="forward" type="email" value="' + esc(settings.preferences.forward) + '"></label>' : '') +
        '<button class="primary">' + t('Lưu cài đặt') + '</button></form>' +
        '<div class="settings-block"><h3>' + t('Ảnh đại diện') + '</h3><form id="avatar-form"><input type="file" name="file" accept="image/png,image/jpeg" required aria-label="' + t('Chọn ảnh đại diện') + '"><button class="secondary">' + t('Tải ảnh lên') + '</button></form></div>' +
        '<div class="settings-block"><h3>' + t('Đổi mật khẩu') + '</h3><form id="password-form"><input name="current" type="password" placeholder="' + t('Mật khẩu hiện tại') + '" aria-label="' + t('Mật khẩu hiện tại') + '" autocomplete="current-password" required>' +
        '<input name="newPassword" type="password" placeholder="' + t('Mật khẩu mới') + '" aria-label="' + t('Mật khẩu mới') + '" minlength="' + (settings.passwordMinimumLength ?? 12) + '" maxlength="200" autocomplete="new-password" required><button class="secondary">' + t('Đổi mật khẩu') + '</button></form></div>' +
        '<div class="settings-block"><h3>' + t('Xác thực hai lớp') + '</h3><p class="muted">' + (settings.twoFactorEnabled ? t('Đã bật') : t('Chưa bật')) + '</p>' +
        (settings.twoFactorEnabled ? '' : '<button class="secondary" id="totp-key">' + t('Lấy khóa TOTP') + '</button><p id="totp-secret" hidden></p>') +
        '<form id="totp-form"><input name="code" inputmode="numeric" placeholder="' + t('Mã xác thực') + '" aria-label="' + t('Mã xác thực') + '" required>' +
        '<button class="secondary">' + (settings.twoFactorEnabled ? t('Tắt xác thực hai lớp') : t('Xác nhận bật hai lớp')) + '</button></form></div>' +
        '<div class="settings-block"><h3>' + t('Phiên đăng nhập') + '</h3><div id="session-list"></div><button class="secondary" id="revoke-sessions">' + t('Đăng xuất các phiên khác') + '</button></div>' +
        (settings.mailSettings ? '<div class="settings-block"><h3>' + t('Bộ lọc và chặn người gửi') + '</h3>' +
            table([t('Người gửi'),t('Tiêu đề chứa'),t('Hành động'),''],settings.rules.map(rule => row([
                esc(rule.sender), esc(rule.subject), esc(({spam:t('Thư rác'),archive:t('Lưu trữ'),important:t('Đánh dấu quan trọng')})[rule.target]),
                '<button class="icon-button" aria-label="' + t('Xóa bộ lọc') + '" data-remove-rule="' + rule.id + '">' + icon('trash') + '</button>'
            ]))) + '<form id="rule-form"><input name="sender" type="email" aria-label="' + t('Email người gửi') + '" placeholder="' + t('Email người gửi') + '">' +
            '<input name="subject" aria-label="' + t('Tiêu đề chứa') + '" placeholder="' + t('Tiêu đề chứa') + '"><select name="target" aria-label="' + t('Hành động') + '">' +
            options('spam',[['spam',t('Thư rác / chặn')],['archive',t('Lưu trữ')],['important',t('Đánh dấu quan trọng')]]) + '</select><button class="secondary">' + t('Thêm bộ lọc') + '</button></form></div>' : '');
    $('#preferences',root).onsubmit = formError(async form => {
        await api('/api/settings','POST',{...values(form),notifications:form.elements.notifications.checked});
        await context.saved();
        await renderSettings(root,context);
        toast('Đã lưu cài đặt.');
    });
    $('#avatar-form',root).onsubmit = formError(async form => {
        await api('/api/settings/avatar','POST',new FormData(form));
        const image = document.createElement('img');
        image.src = '/api/settings/avatar?v=' + Date.now();
        image.alt = '';
        $('#profile-toggle').replaceChildren(image);
        form.reset();
        toast('Đã cập nhật ảnh đại diện.');
    });
    $('#password-form',root).onsubmit = formError(async form => {
        await api('/api/settings/password','POST',values(form));
        form.reset();
        toast('Đã đổi mật khẩu đăng nhập.');
    });
    $('#totp-form',root).onsubmit = formError(async form => {
        const result = await api('/api/settings/totp','POST',{...values(form),enable:!settings.twoFactorEnabled});
        await renderSettings(root,context);
        if (result?.recoveryCodes?.length) {
            const box = document.createElement('div');
            box.className = 'settings-block';
            const heading = document.createElement('h3');
            heading.textContent = t('Lưu các mã khôi phục dùng một lần');
            const codes = document.createElement('pre');
            codes.textContent = result.recoveryCodes.join('\n');
            box.append(heading,codes);
            $('#totp-form',root).after(box);
        }
        toast('Đã cập nhật xác thực hai lớp.');
    });
    const key = $('#totp-key',root);
    if (key) key.onclick = async () => {
        try {
            const result = await api('/api/settings/totp/key','POST',{});
            const secret = $('#totp-secret',root);
            secret.textContent = t('Nhập khóa này trong ứng dụng xác thực:') + ' ' + result.key;
            secret.hidden = false;
        } catch (error) { report(error); }
    };
    async function renderSessions() {
        const sessions = await api('/api/settings/sessions');
        $('#session-list',root).innerHTML = table([t('Trình duyệt'),'IP',t('Đăng nhập'),''],sessions.map(session => row([
            esc(session.client),esc(session.ip),esc(dateText(session.created,true)),
            session.current ? '<span class="pill good">' + t('Phiên hiện tại') + '</span>' :
                '<button class="secondary" data-revoke-session="' + esc(session.id) + '">' + t('Thu hồi') + '</button>'
        ])));
    }
    $('#revoke-sessions',root).onclick = () => api('/api/settings/sessions/revoke','POST',{}).then(renderSessions)
        .then(() => toast('Đã thu hồi các phiên khác.')).catch(report);
    await renderSessions();
    const ruleForm = $('#rule-form',root);
    if (ruleForm) ruleForm.onsubmit = formError(async form => {
        await api('/api/settings/rules','POST',values(form));
        await renderSettings(root,context);
    });
    root.onclick = event => {
        const session = event.target.closest('[data-revoke-session]')?.dataset.revokeSession;
        if (session) api('/api/settings/sessions/' + session,'DELETE').then(renderSessions).catch(report);
        const id = event.target.closest('[data-remove-rule]')?.dataset.removeRule;
        if (id) api('/api/settings/rules/' + id,'DELETE').then(() => renderSettings(root,context)).catch(report);
    };
}
