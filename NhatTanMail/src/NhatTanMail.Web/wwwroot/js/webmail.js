import { $, $$, api, escape as esc, icon, paint, toast, report, dateText, values } from './common.js';
import { openComposer, initComposer } from './compose.js';
import { renderContacts, renderSettings, renderJobs } from './personal.js';
import { setupLanguage, t } from './locale.js';

const app = $('#mail-app');
const card = $('#mail-card');
const reader = $('#reader');
const list = $('#messages');
const folderNames = { inbox:'Hộp thư đến', starred:'Đã đánh dấu sao', important:'Quan trọng', sent:'Đã gửi',
    drafts:'Bản nháp', all:'Tất cả thư', archive:'Lưu trữ', spam:'Thư rác', trash:'Thùng rác',
    contacts:'Danh bạ', settings:'Cài đặt', jobs:'Hẹn giờ gửi', search:'Kết quả tìm kiếm' };
const descriptions = { inbox:'Quản lý thư đến và các cuộc hội thoại của bạn.', contacts:'Tìm liên hệ cá nhân và đồng nghiệp trong công ty.',
    drafts:'Tiếp tục soạn các bản nháp đã lưu.', jobs:'Theo dõi thư đã hẹn giờ và trạng thái gửi.',
    settings:'Quản lý hồ sơ, giao diện và bảo mật tài khoản.' };
const state = { view:'inbox', folder:'inbox', page:1, more:false, rows:[], selected:new Set(),
    query:{}, reading:app.dataset.reading, active:null, request:null, readerVersion:0, sequence:0, preferences:null };
const excludedFolders = new Set(Object.keys(folderNames));
const avatarLetters = name => (name || '?').trim().split(/\s+/).slice(-2).map(x => x[0]).join('').toUpperCase();

function closeNav() {
    app.classList.remove('nav-open');
    $('#nav-mask').hidden = true;
}

$('#toggle-nav').onclick = () => {
    if (matchMedia('(max-width: 720px)').matches) {
        $('#nav-mask').hidden = !app.classList.toggle('nav-open');
    } else {
        app.classList.toggle('collapsed');
    }
};
$('#nav-mask').onclick = closeNav;
$('#profile-toggle').onclick = () => {
    const menu = $('#profile-menu');
    menu.hidden = !menu.hidden;
    $('#profile-toggle').setAttribute('aria-expanded', String(!menu.hidden));
};
document.addEventListener('click', event => {
    if (!event.target.closest('.top-actions')) {
        $('#profile-menu').hidden = true;
        $('#profile-toggle').setAttribute('aria-expanded', 'false');
    }
});

async function prefs() {
    state.preferences ??= await api('/api/settings');
    return state.preferences;
}

async function updateAppearance(change) {
    const existing = await prefs();
    const next = { ...existing, ...change };
    await api('/api/settings', 'POST', { ...next, ...next.preferences });
    state.preferences = next;
    app.dataset.theme = next.theme;
    state.reading = next.readingMode;
    card.classList.remove('split','page');
    card.classList.add(state.reading);
}

$('#theme-toggle').onclick = () => updateAppearance({theme: app.dataset.theme === 'dark' ? 'light' : 'dark'}).catch(report);
$('#reading-toggle').onclick = () => updateAppearance({readingMode: state.reading === 'split' ? 'page' : 'split'}).catch(report);

function title(view) {
    const original = folderNames[view] ?? t('Thư mục');
    const name = excludedFolders.has(view) ? t(original) : original;
    $('#crumb').textContent = name;
    $('#view-title').textContent = name;
    const description = $('#view-description');
    description.textContent = t(descriptions[view] ?? '');
    description.hidden = !description.textContent;
    $$('[data-folder],[data-view]').forEach(item => item.classList.toggle('active',
        item.dataset.folder === view || (item.dataset.view === view && item.closest('.sidebar') !== null)));
}

function closeReader() {
    state.active = null;
    state.readerVersion++;
    card.classList.remove('show-reader');
    reader.hidden = true;
    reader.replaceChildren();
}

async function view(name, query = {}) {
    state.view = name;
    state.query = query;
    state.page = 1;
    state.sequence++;
    const sequence = state.sequence;
    state.request?.abort();
    closeReader();
    closeNav();
    title(name);
    const other = $('#other-view');
    const renderer = { contacts:renderContacts, settings:renderSettings, jobs:renderJobs }[name];
    card.hidden = Boolean(renderer);
    other.hidden = !renderer;
    if (renderer) {
        other.innerHTML = '<p class="muted">' + t('Đang tải…') + '</p>';
        try {
            const section = document.createElement('div');
            await renderer(section, {
                compose: detail => openComposer(detail).catch(report),
                saved: async () => {
                    state.preferences = null;
                    const settings = await prefs();
                    state.reading = settings.readingMode;
                    app.dataset.theme = settings.theme;
                    setupLanguage(settings.preferences.language);
                    title(state.view);
                    await folders().catch(report);
                }
            });
            if (state.sequence === sequence) other.replaceChildren(section);
        } catch (error) {
            if (state.sequence === sequence) other.textContent = error.message;
        }
        return;
    }
    state.folder = name === 'search' ? 'all' : name;
    await loadMail();
}

async function folders() {
    const items = await api('/api/folders');
    const custom = $('#custom-folders');
    custom.replaceChildren();
    const moves = $('#move-target');
    moves.replaceChildren(new Option(t('Di chuyển / Nhãn'), ''));
    for (const folder of items) {
        if (!['sent','drafts','trash'].includes(folder.id) && folder.type !== 'shared') {
            const name = excludedFolders.has(folder.id) ? t(folderNames[folder.id]) : folder.name;
            const text = folder.type === 'label' ? t('Gắn nhãn:') + ' ' + name : name;
            moves.add(new Option(text, folder.id));
        }
        if (excludedFolders.has(folder.id)) continue;
        folderNames[folder.id] = folder.name;
        const button = document.createElement('button');
        button.dataset.folder = folder.id;
        button.innerHTML = icon('label') + '<span>' + esc(folder.name) + '</span>';
        button.classList.toggle('active', state.view === folder.id);
        custom.append(button);
    }
}

async function loadMail() {
    const params = new URLSearchParams({ folder:state.folder, page:String(state.page), ...state.query });
    state.request?.abort();
    const request = new AbortController();
    state.request = request;
    state.selected.clear();
    controls();
    list.innerHTML = '<div class="empty">' + t('Đang tải thư…') + '</div>';
    try {
        const data = await api('/api/mail?' + params, 'GET', undefined, request.signal);
        if (state.request !== request) return;
        state.rows = data.items;
        state.more = data.more;
        if (state.folder === 'inbox' && state.page === 1) {
            const unread = state.rows.filter(x => !x.read).length;
            $('#inbox-unread').textContent = unread ? String(unread) + (data.more ? '+' : '') : '';
        }
        renderRows();
        controls();
    } catch (error) {
        if (state.request === request && error.name !== 'AbortError') {
            state.rows = [];
            list.innerHTML = '<div class="empty">' + icon('alert') + esc(error.message) + '</div>';
            controls();
        }
    }
}

function grouped() {
    const threads = new Map();
    for (const row of state.rows) {
        const key = row.thread || row.id;
        if (!threads.has(key)) threads.set(key, []);
        threads.get(key).push(row);
    }
    return Array.from(threads.values());
}

function renderRows() {
    const rows = grouped();
    list.innerHTML = rows.map(group => {
        const row = group[0];
        const unread = group.some(x => !x.read);
        const name = row.senderName || row.from || row.to || t('Bản nháp');
        const viewedName = state.folder === 'drafts' ? (row.to || t('Bản nháp')) : name;
        const subject = row.subject || t('(Không có chủ đề)');
        const selected = group.some(x => state.selected.has(x.id));
        const star = '<button class="icon-button star-button ' + (row.starred ? 'on' : '') +
            '" data-star="' + esc(row.id) + '" aria-label="' + (row.starred ? t('Bỏ đánh dấu sao') : t('Đánh dấu sao')) + '">' + icon('star') + '</button>';
        return '<div class="mail-row ' + (unread ? 'unread ' : '') + (selected ? 'selected' : '') + '" data-row="' + esc(row.id) + '">' +
            '<label class="check-control"><input type="checkbox" aria-label="' + t('Chọn thư') + '" data-select="' + esc(row.id) + '" ' + (selected ? 'checked' : '') + '></label>' +
            (state.folder === 'drafts' ? '<span></span>' : star) +
            '<button class="row-sender" data-open="' + esc(row.id) + '"><span class="avatar" data-tone="' + (name.charCodeAt(0) % 6) + '">' +
            esc(avatarLetters(viewedName)) + '</span><span>' + esc(viewedName) + '</span></button>' +
            '<button class="row-subject" data-open="' + esc(row.id) + '"><span class="subject-text">' + esc(subject) + '</span>' +
            (group.length > 1 ? '<span class="thread-badge">(' + group.length + ')</span>' : '') +
            (row.attachment ? icon('clip','attachment-icon') : '') +
            (row.preview ? '<span class="preview">— ' + esc(row.preview) + '</span>' : '') + '</button>' +
            '<time class="row-date" datetime="' + esc(row.date) + '">' + esc(dateText(row.date)) + '</time></div>';
    }).join('') || '<div class="empty">' + icon('inbox') + t('Không có thư trong mục này.') + '</div>';
}

function controls() {
    const count = state.rows.length;
    $('#select-all').checked = count > 0 && state.selected.size === count;
    $('#select-all').indeterminate = state.selected.size > 0 && state.selected.size < count;
    $('#bulk-actions').hidden = state.selected.size === 0 || state.folder === 'drafts';
    $('#page-prev').disabled = state.page <= 1;
    $('#page-next').disabled = !state.more;
    const base = (state.page - 1) * 25;
    $('#page-count').textContent = count ? (base + 1) + '–' + (base + count) : '';
}

async function action(ids, operation, target, refresh = true) {
    await api('/api/mail/action', 'POST', { ids, operation, target });
    if (refresh) await loadMail();
}

function readMarkup(detail) {
    const row = detail.row;
    const name = row.senderName || row.from || t('Người gửi');
    const attachments = detail.files.map(file => '<a class="secondary" href="/api/mail/' + encodeURIComponent(row.id) +
        '/file/' + encodeURIComponent(file.id) + '">' + icon('down') + esc(file.name) + '</a>').join('');
    return '<div class="reader-person"><span class="avatar" data-tone="' + (name.charCodeAt(0) % 6) + '">' +
        esc(avatarLetters(name)) + '</span><div><strong>' + esc(name) + '</strong><small>' + esc(row.from) +
        '</small><small>' + t('Đến:') + ' ' + esc(row.to) + (detail.cc ? ' · CC: ' + esc(detail.cc) : '') + '</small></div><time>' +
        esc(dateText(row.date,true)) + '</time></div><div class="email-body">' + detail.html +
        '</div><div class="attachments">' + attachments + '</div>';
}

function threadMembers(rows,current) {
    return rows.filter(row => row.id !== current).map(row => '<button class="secondary" data-open="' + esc(row.id) + '">' +
        esc(row.senderName || row.from) + ' · ' + esc(dateText(row.date)) + '</button>').join(' ');
}

async function openMail(id) {
    const version = ++state.readerVersion;
    const detail = await api('/api/mail/' + encodeURIComponent(id));
    if (version !== state.readerVersion) return;
    if (state.folder === 'drafts') {
        await openComposer({ draft:detail });
        return;
    }
    state.active = id;
    const thread = grouped().find(rows => rows.some(x => x.id === id)) ?? [];
    card.classList.remove('page','split');
    card.classList.add('show-reader',state.reading);
    reader.hidden = false;
    reader.innerHTML = '<div class="reader-tools">' +
        '<button class="icon-button" data-reader="back" aria-label="' + t('Quay về danh sách') + '" title="' + t('Quay về danh sách') + '">' + icon('arrow-left') + '</button>' +
        '<button class="icon-button" data-reader="archive" aria-label="' + t('Lưu trữ') + '" title="' + t('Lưu trữ') + '">' + icon('archive') + '</button>' +
        (state.folder === 'trash' ? '<button class="icon-button" data-reader="restore" aria-label="' + t('Khôi phục') + '" title="' + t('Khôi phục') + '">' + icon('refresh') + '</button>' :
            '<button class="icon-button" data-reader="trash" aria-label="' + t('Xóa') + '" title="' + t('Chuyển vào thùng rác') + '">' + icon('trash') + '</button>') +
        (state.folder.startsWith('label-') ? '<button class="icon-button" data-reader="unlabel" aria-label="' + t('Bỏ nhãn') + '" title="' + t('Bỏ nhãn') + '">' +
            icon('label') + '</button>' : '') +
        '<button class="icon-button" data-reader="unread" aria-label="' + t('Đánh dấu chưa đọc') + '" title="' + t('Đánh dấu chưa đọc') + '">' + icon('mail') + '</button>' +
        '<button class="icon-button" data-reader="' + (detail.row.important ? 'unimportant' : 'important') + '" aria-label="' + t('Đổi dấu quan trọng') + '" title="' + t('Đổi dấu quan trọng') + '">' + icon('flag') + '</button>' +
        '</div><div class="reader-main"><h2>' + esc(detail.row.subject || t('(Không có chủ đề)')) + '</h2>' +
        '<div id="thread-members" class="thread-links">' + threadMembers(thread,id) + '</div>' +
        readMarkup(detail) + '<div class="reader-buttons">' +
        '<button class="secondary" data-reader="reply">' + icon('reply') + t('Trả lời') + '</button>' +
        '<button class="secondary" data-reader="replyAll">' + t('Trả lời tất cả') + '</button>' +
        '<button class="secondary" data-reader="forward">' + icon('arrow-right') + t('Chuyển tiếp') + '</button>' +
        (detail.row.thread.includes('@') && state.folder !== 'trash' && state.folder !== 'spam' ?
            '<button class="secondary" data-reader="thread">' + t('Mở cuộc hội thoại') + '</button>' : '') + '</div></div>';
    reader.onclick = async event => {
        const command = event.target.closest('[data-reader]')?.dataset.reader;
        if (!command) return;
        try {
            if (command === 'back') { closeReader(); return; }
            if (['reply','replyAll','forward'].includes(command)) { await openComposer({ command, detail }); return; }
            if (command === 'thread') {
                const results = await api('/api/mail?' + new URLSearchParams({folder:'all',thread:detail.row.thread}));
                if (version === state.readerVersion)
                    $('#thread-members').innerHTML = threadMembers(results.items,id) || '<p class="muted">' + t('Chưa có thư khác trong cuộc hội thoại.') + '</p>';
                return;
            }
            await action([id], command, command === 'unlabel' ? state.folder : null);
            closeReader();
        } catch (error) { report(error); }
    };
    if (!detail.row.read) {
        try {
            await action([id], 'read', null, false);
            const row = state.rows.find(item => item.id === id);
            if (row) row.read = true;
            if (version === state.readerVersion) renderRows();
        } catch (error) { report(error); }
    }
}

document.addEventListener('click', event => {
    const button = event.target.closest('button');
    if (!button) return;
    const { folder, view: targetView, open, star, op } = button.dataset;
    if (folder || targetView) view(folder ?? targetView).catch(report);
    if (open) openMail(open).catch(report);
    if (star) {
        const row = state.rows.find(x => x.id === star);
        if (row) action([star], row.starred ? 'unstar' : 'star').catch(report);
    }
    if (op) action([...state.selected], op).catch(report);
});
list.addEventListener('change', event => {
    const id = event.target.dataset.select;
    if (!id) return;
    const ids = (grouped().find(x => x[0].id === id) ?? []).map(x => x.id);
    ids.forEach(value => event.target.checked ? state.selected.add(value) : state.selected.delete(value));
    event.target.closest('.mail-row').classList.toggle('selected', event.target.checked);
    controls();
});
$('#select-all').onchange = event => {
    state.selected = new Set(event.target.checked ? state.rows.map(row => row.id) : []);
    renderRows();
    controls();
};
$('#move-target').onchange = event => {
    if (event.target.value) {
        const target = event.target.value;
        action([...state.selected], target.startsWith('label-') ? 'label' : 'move', target).catch(report);
    }
    event.target.value = '';
};
$('#refresh').onclick = () => loadMail();
$('#page-prev').onclick = () => { state.page--; closeReader(); loadMail(); };
$('#page-next').onclick = () => { state.page++; closeReader(); loadMail(); };
$('#search-form').onsubmit = event => {
    event.preventDefault();
    const q = values(event.currentTarget).q.trim();
    view(q ? 'search' : 'inbox', q ? {q} : {}).catch(report);
};
$('#advanced-toggle').onclick = () => $('#advanced').showModal();
$('#advanced-form').onsubmit = event => {
    event.preventDefault();
    const query = values(event.currentTarget);
    for (const key of Object.keys(query)) if (!query[key]) delete query[key];
    if (query.attachment) query.attachment = 'true';
    const q = $('#search-form input').value.trim();
    if (q) query.q = q;
    $('#advanced').close();
    view('search', query).catch(report);
};
$('#folder-add').onclick = () => $('#folder-dialog').showModal();
$('#folder-form').onsubmit = async event => {
    event.preventDefault();
    const form = event.currentTarget;
    try {
        await api('/api/folders', 'POST', values(form));
        form.reset();
        $('#folder-dialog').close();
        await folders();
        toast('Đã tạo.');
    } catch (error) { report(error); }
};
$('#compose-trigger').onclick = () => { closeNav(); openComposer().catch(report); };
initComposer({ prefs, changed: () => {
    if (!card.hidden && ['drafts','sent','inbox'].includes(state.folder)) loadMail();
}});
prefs().then(settings => setupLanguage(settings.preferences.language)).catch(report).finally(() => {
    view('inbox').catch(report);
    folders().catch(report);
});
let inboxCursor;
let delay = app.dataset.demo === 'true' ? 5000 : 2500;
async function watchInbox() {
    if (!document.hidden) {
        try {
            const data = await api('/api/inbox/watch?' + new URLSearchParams(inboxCursor == null ? {} : {cursor:inboxCursor}));
            if (inboxCursor != null && data.cursor !== inboxCursor) {
                if ((await prefs()).notifications) toast('Hộp thư đến vừa cập nhật.');
                if (state.view === 'inbox' && !state.active && !state.selected.size && state.page === 1) await loadMail();
            }
            inboxCursor = data.cursor;
            delay = app.dataset.demo === 'true' ? 5000 : 2500;
        } catch {
            delay = Math.min(delay * 2, 60000);
        }
    }
    setTimeout(watchInbox,delay);
}
setTimeout(watchInbox,delay);

