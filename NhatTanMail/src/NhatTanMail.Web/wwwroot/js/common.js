import { savedLanguage, setupLanguage, t } from './locale.js';

const icons = {
    mail:'<rect x="3" y="5" width="18" height="14" rx="2"/><path d="m3 7 9 6 9-6"/>',
    'mail-open':'<path d="M3 10v8a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-8l-9-6-9 6Zm0 1 9 5 9-5"/>',
    menu:'<path d="M4 6h16M4 12h16M4 18h16"/>',
    search:'<circle cx="10.5" cy="10.5" r="5.5"/><path d="m15 15 4 4"/>',
    sliders:'<path d="M4 7h16M4 17h16"/><circle cx="8" cy="7" r="2" fill="currentColor"/><circle cx="15" cy="17" r="2" fill="currentColor"/>',
    moon:'<path d="M20 15.5A8 8 0 0 1 8.5 4 8.2 8.2 0 1 0 20 15.5Z"/>',
    settings:'<circle cx="12" cy="12" r="3"/><path d="m10 3-.6 2.2-2 .9-2-.9-2.2 3.8 1.6 1.6v2.8l-1.6 1.6 2.2 3.8 2-.9 2 .9.6 2.2h4l.6-2.2 2-.9 2 .9 2.2-3.8-1.6-1.6v-2.8l1.6-1.6-2.2-3.8-2 .9-2-.9L14 3Z"/>',
    write:'<path d="m14 5 5 5M4 20l5-1 11-11a2.2 2.2 0 0 0-3-3L6 16l-2 4Z"/>',
    inbox:'<path d="M4 11 7 5h10l3 6v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1v-7Zm0 1h5l1 2h4l1-2h5"/>',
    star:'<path d="m12 3 2.8 5.7 6.2.9-4.5 4.4 1.1 6.2-5.6-3-5.6 3 1.1-6.2L3 9.6l6.2-.9Z"/>',
    flag:'<path d="M5 21V4m0 1c5-4 8 3 14-1v11c-6 4-9-3-14 1"/>',
    send:'<path d="m3 4 18 8-18 8 4-8-4-8Zm4 8h14"/>',
    file:'<path d="M6 3h8l4 4v14H6zM14 3v5h4M9 12h6m-6 4h6"/>',
    clock:'<circle cx="12" cy="12" r="8"/><path d="M12 7v5l3 2"/>',
    layers:'<path d="m3 9 9-5 9 5-9 5-9-5Zm0 4 9 5 9-5M3 17l9 5 9-5"/>',
    archive:'<rect x="3" y="4" width="18" height="4" rx="1"/><path d="M5 8v12h14V8m-9 5h4"/>',
    alert:'<circle cx="12" cy="12" r="8"/><path d="M12 8v4m0 4h.01"/>',
    trash:'<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13m-8 4v5m4-5v5"/>',
    plus:'<path d="M12 5v14M5 12h14"/>',
    label:'<path d="M3 5h11l7 7-7 7H3V5Zm4 7h.01"/>',
    users:'<circle cx="10" cy="8" r="3"/><path d="M4 19v-2a4 4 0 0 1 4-4h4a4 4 0 0 1 4 4v2M16 5a3 3 0 0 1 0 6m2 2a4 4 0 0 1 3 4v2"/>',
    shield:'<path d="m12 3 8 3v5c0 5-3 8-8 10-5-2-8-5-8-10V6l8-3Zm-3 9 2 2 4-4"/>',
    logout:'<path d="M11 4H5v16h6m-1-8h11m-4-4 4 4-4 4"/>',
    'arrow-right':'<path d="M4 12h16m-6-6 6 6-6 6"/>',
    'arrow-left':'<path d="M20 12H4m6-6-6 6 6 6"/>',
    'chevron-right':'<path d="m9 6 6 6-6 6"/>',
    'chevron-left':'<path d="m15 6-6 6 6 6"/>',
    refresh:'<path d="M20 11a8 8 0 1 0-2 6m2-12v6h-6"/>',
    panel:'<rect x="3" y="5" width="18" height="14" rx="2"/><path d="M12 5v14"/>',
    x:'<path d="m6 6 12 12M18 6 6 18"/>',
    clip:'<path d="m8 13 6-6a2 2 0 0 1 3 3l-8 8a3 3 0 0 1-5-5l9-9a4 4 0 0 1 6 6l-8 8"/>',
    down:'<path d="M12 4v12m-4-4 4 4 4-4M5 20h14"/>',
    minus:'<path d="M5 12h14"/>',
    expand:'<path d="M8 4H4v4m12-4h4v4M4 16v4h4m12-4v4h-4"/>',
    reply:'<path d="m9 5-6 6 6 6M3 11h10a6 6 0 0 1 6 6v2"/>',
    dashboard:'<rect x="4" y="4" width="6" height="6" rx="1"/><rect x="14" y="4" width="6" height="6" rx="1"/><rect x="4" y="14" width="6" height="6" rx="1"/><rect x="14" y="14" width="6" height="6" rx="1"/>',
    globe:'<circle cx="12" cy="12" r="8"/><ellipse cx="12" cy="12" rx="3" ry="8"/><path d="M4 12h16"/>',
    disk:'<ellipse cx="12" cy="6" rx="8" ry="3"/><path d="M4 6v11c0 4 16 4 16 0V6M4 12c0 4 16 4 16 0"/>',
    check:'<path d="m5 12 4 4L19 6"/>'
};

export function icon(name, cls = '') {
    return '<svg class="' + cls + '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + (icons[name] ?? '') + '</svg>';
}

export function paint(root = document) {
    root.querySelectorAll('[data-icon]').forEach(node => {
        if (!node.querySelector('svg')) node.insertAdjacentHTML('afterbegin', icon(node.dataset.icon));
    });
}

export const $ = (selector, root = document) => root.querySelector(selector);
export const $$ = (selector, root = document) => Array.from(root.querySelectorAll(selector));

export function escape(value) {
    return String(value ?? '').replace(/[&<>"']/g, character => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[character]));
}

let toastTimer;
export function toast(message) {
    const box = $('#toast');
    const line = document.createElement('div');
    line.className = 'toast';
    line.textContent = t(message);
    box.replaceChildren(line);
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => box.replaceChildren(), 4500);
}

export async function api(path, method = 'GET', body, signal) {
    const headers = {};
    if (method !== 'GET') headers['X-CSRF-TOKEN'] = $('#csrf input')?.value ?? '';
    if (body && !(body instanceof FormData)) {
        headers['Content-Type'] = 'application/json';
        body = JSON.stringify(body);
    }
    const response = await fetch(path, { method, headers, body, signal, cache:'no-store' });
    if (response.status === 401) {
        location.assign('/Account/Login');
        throw new Error(t('Phiên làm việc đã hết hạn.'));
    }
    if (!response.ok) {
        const payload = await response.json().catch(() => null);
        throw new Error(payload?.error ? t(payload.error) : (response.status === 429 ? t('Quá nhiều yêu cầu. Vui lòng thử lại sau.') : t('Không thể thực hiện thao tác') + ' (' + response.status + ').'));
    }
    return response.status === 204 ? null : response.json();
}

export function report(error) {
    if (error.name !== 'AbortError') toast(error.message);
}

export function dateText(value, full = false) {
    const date = new Date(value);
    if (Number.isNaN(date.valueOf())) return '';
    const sameDay = new Date().toDateString() === date.toDateString();
    return new Intl.DateTimeFormat(document.documentElement.lang === 'en' ? 'en-GB' : 'vi-VN', full ? {dateStyle:'medium', timeStyle:'short'} :
        sameDay ? {hour:'2-digit', minute:'2-digit'} : {day:'2-digit', month:'2-digit'}).format(date);
}

export function values(form) {
    return Object.fromEntries(new FormData(form));
}

window.addEventListener('click', event => {
    const button = event.target.closest('[data-close]');
    if (button) document.getElementById(button.dataset.close)?.close();
});
paint();
const loginLanguage = $('#login-language');
if (loginLanguage) {
    loginLanguage.value = savedLanguage() === 'en' ? 'en' : 'vi';
    setupLanguage(loginLanguage.value);
    loginLanguage.onchange = () => setupLanguage(loginLanguage.value);
}
if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw.js').catch(() => {});

