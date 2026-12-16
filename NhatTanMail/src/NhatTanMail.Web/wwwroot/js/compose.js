import { $, $$, api, escape as esc, icon, toast, report } from './common.js';
import { t } from './locale.js';

let app;
const composers = new Map();
export function initComposer(context) { app = context; }

function quoted(detail) {
    return '<br><blockquote><p>' + esc(detail.row.senderName || detail.row.from) + ' &lt;' + esc(detail.row.from) + '&gt;</p>' +
        detail.html + '</blockquote>';
}

function recipients(detail, ownEmail) {
    const text = [detail.row.from, detail.row.to, detail.cc].join(',');
    const addresses = text.match(/[a-z0-9.!#$%&'*+/=?^_`{|}~-]+@[a-z0-9.-]+\.[a-z]{2,}/gi) || [];
    return [...new Set(addresses.map(x => x.toLowerCase()))].filter(x => x !== ownEmail.toLowerCase()).join(', ');
}

function commandButton(command, caption, label) {
    return '<button type="button" data-edit="' + command + '" title="' + label + '" aria-label="' + label + '">' + caption + '</button>';
}

export async function openComposer({ draft, command, detail, to = '' } = {}) {
    if (draft && composers.has(draft.row.id)) {
        composers.get(draft.row.id).classList.remove('minimized');
        return;
    }
    const settings = await app.prefs();
    if (composers.size >= 3) { toast('Có thể mở tối đa ba cửa sổ soạn thư.'); return; }
    const id = draft?.row.id ?? crypto.randomUUID();
    const reply = detail && command !== 'forward';
    const subject = draft?.row.subject ?? (detail ? (command === 'forward' ? 'Fwd: ' : 'Re: ') +
        detail.row.subject.replace(/^(?:re|fwd):\s*/i, '') : '');
    const correspondent = command === 'replyAll' ? recipients(detail, settings.email) :
        command === 'reply' ? detail.row.from : to;
    const editor = document.createElement('section');
    editor.className = 'composer';
    editor.setAttribute('aria-label', t('Soạn thư'));
    editor.innerHTML = '<div class="compose-head"><strong>' + t(draft ? 'Sửa bản nháp' : 'Thư mới') + '</strong>' +
        '<button class="icon-button" type="button" data-compose="minimize" title="' + t('Thu nhỏ') + '" aria-label="' + t('Thu nhỏ') + '">' + icon('minus') + '</button>' +
        '<button class="icon-button" type="button" data-compose="expand" title="' + t('Mở rộng') + '" aria-label="' + t('Mở rộng') + '">' + icon('expand') + '</button>' +
        '<button class="icon-button" type="button" data-compose="close" title="' + t('Lưu và đóng') + '" aria-label="' + t('Lưu và đóng') + '">' + icon('x') + '</button></div>' +
        '<div class="compose-body"><div class="compose-lines">' +
        '<label>' + t('Đến') + '<input name="to" autocomplete="off" value="' + esc(draft?.row.to ?? correspondent) + '"></label>' +
        '<label>CC<input name="cc" autocomplete="off" value="' + esc(draft?.cc) + '"></label>' +
        '<label>BCC<input name="bcc" autocomplete="off" value="' + esc(draft?.bcc) + '"></label>' +
        '<label>' + t('Chủ đề') + '<input name="subject" maxlength="300" value="' + esc(subject) + '"></label></div>' +
        '<div class="recipient-hints" hidden></div><div class="edit-tools" aria-label="' + t('Định dạng nội dung') + '">' +
        commandButton('bold','<b>B</b>',t('In đậm')) + commandButton('italic','<i>I</i>',t('In nghiêng')) +
        commandButton('underline','<u>U</u>',t('Gạch chân')) + commandButton('insertUnorderedList',t('• Danh sách'),t('Danh sách')) +
        commandButton('link',t('Liên kết'),t('Chèn liên kết')) + commandButton('table',t('Bảng'),t('Chèn bảng')) +
        commandButton('image',t('Ảnh'),t('Chèn ảnh')) + '</div>' +
        '<div class="compose-editor" contenteditable="true" role="textbox" aria-label="' + t('Nội dung thư') + '" aria-multiline="true" data-placeholder="' + t('Nhập nội dung thư') + '"></div>' +
        '<div class="compose-files"></div><input type="file" class="file-input" multiple hidden aria-label="' + t('Tệp đính kèm') + '">' +
        '<input type="file" class="image-input" accept="image/png,image/jpeg,image/gif,image/webp" hidden aria-label="' + t('Ảnh chèn') + '">' +
        '<div class="send-date" hidden><label>' + t('Thời điểm gửi') + '<input type="datetime-local" name="due"></label></div>' +
        '<div class="compose-footer"><button class="primary" type="button" data-compose="send">' + t('Gửi') + ' ' + icon('send') + '</button>' +
        '<button class="icon-button" type="button" data-compose="schedule" title="' + t('Hẹn giờ gửi') + '" aria-label="' + t('Hẹn giờ gửi') + '">' + icon('clock') + '</button>' +
        '<button class="icon-button" type="button" data-compose="attachment" title="' + t('Đính kèm tệp') + '" aria-label="' + t('Đính kèm tệp') + '">' + icon('clip') + '</button>' +
        '<span class="status" aria-live="polite"></span><button class="icon-button" type="button" data-compose="discard" title="' + t('Xóa bản nháp') + '" aria-label="' + t('Xóa bản nháp') + '">' +
        icon('trash') + '</button></div></div>';
    const body = $('.compose-editor', editor);
    const files = [...(draft?.files ?? [])];
    const status = $('.status', editor);
    body.innerHTML = draft?.html ?? ((settings.signature ? '<p><br></p>' + settings.signature : '') + (detail ? quoted(detail) : ''));
    const references = reply ? [detail.references, detail.messageId].filter(Boolean).join(' ') : (draft?.references ?? '');
    let timer;
    let pending = Promise.resolve();
    let revision = draft ? 0 : 1;
    let saved = 0;
    let persisted = Boolean(draft);
    let busy = false;
    let closed = false;
    let hintRequest;
    let hintTimer;
    function input(name) { return $('[name="' + name + '"]', editor); }

    function save() {
        clearTimeout(timer);
        if (closed || (persisted && revision === saved)) return pending;
        const version = revision;
        const addressInput = name => input(name).value.trim().replace(/,+$/, '').trim();
        const payload = { id, to:addressInput('to'), cc:addressInput('cc'), bcc:addressInput('bcc'),
            subject:input('subject').value, html:body.innerHTML,
            replyToId: reply ? detail.messageId : draft?.replyToId, references };
        pending = pending.catch(() => {}).then(async () => {
            if (closed || (persisted && version <= saved)) return;
            await api('/api/draft', 'POST', payload);
            saved = version;
            persisted = true;
            status.textContent = t('Đã lưu');
        });
        return pending;
    }

    function change() {
        revision++;
        status.textContent = t('Chưa lưu');
        clearTimeout(timer);
        timer = setTimeout(() => save().catch(error => { status.textContent = t('Chưa lưu được'); report(error); }), 850);
    }

    function showFiles() {
        $('.compose-files',editor).innerHTML = files.map(file => '<span class="pill">' + icon('clip') + esc(file.name) +
            '<button type="button" data-remove="' + esc(file.id) + '" title="' + t('Bỏ tệp đính kèm') + '" aria-label="' + t('Bỏ tệp đính kèm') + '">' + icon('x') + '</button></span>').join('');
    }

    function remove() {
        closed = true;
        clearTimeout(timer);
        clearTimeout(hintTimer);
        hintRequest?.abort();
        editor.remove();
        composers.delete(id);
        app.changed();
    }

    async function upload(items) {
        if (busy || !items.length) return;
        busy = true;
        try {
            await save();
            for (const file of items) {
                const data = new FormData();
                data.append('file',file);
                files.push(await api('/api/draft/' + id + '/file','POST',data));
                showFiles();
            }
        } catch (error) { report(error); }
        finally { busy = false; }
    }

    function hints(inputElement) {
        clearTimeout(hintTimer);
        hintRequest?.abort();
        const panel = $('.recipient-hints',editor);
        panel.hidden = true;
        const phrase = inputElement.value.split(',').at(-1).trim();
        if (phrase.length < 2) return;
        hintTimer = setTimeout(async () => {
            hintRequest = new AbortController();
            try {
                const contacts = await api('/api/contacts?q=' + encodeURIComponent(phrase),'GET',undefined,hintRequest.signal);
                panel.replaceChildren(...contacts.slice(0,5).map(contact => {
                    const button = document.createElement('button');
                    button.type = 'button';
                    button.textContent = contact.name + ' · ' + contact.email;
                    button.onclick = () => {
                        const addresses = inputElement.value.split(',').slice(0,-1).map(x => x.trim()).filter(Boolean);
                        inputElement.value = [...addresses,contact.email].join(', ') + ', ';
                        panel.hidden = true;
                        inputElement.focus();
                        change();
                    };
                    return button;
                }));
                panel.hidden = !panel.children.length;
            } catch (error) { report(error); }
        }, 220);
    }

    editor.addEventListener('input', event => {
        if (event.target.name === 'due') return;
        change();
        if (['to','cc','bcc'].includes(event.target.name)) hints(event.target);
    });
    body.addEventListener('paste', event => {
        event.preventDefault();
        document.execCommand('insertText',false,event.clipboardData.getData('text/plain'));
    });
    body.addEventListener('drop', event => event.preventDefault());
    $('.file-input',editor).onchange = event => upload([...event.target.files]);
    $('.image-input',editor).onchange = async event => {
        const file = event.target.files[0];
        if (!file) return;
        if (file.size > 140000 || !['image/png','image/jpeg','image/gif','image/webp'].includes(file.type)) {
            toast('Ảnh chèn phải là PNG, JPEG, GIF hoặc WebP và tối đa 140 KB.');
            return;
        }
        const reader = new FileReader();
        reader.onload = () => {
            body.focus();
            document.execCommand('insertHTML',false,'<img alt="' + esc(file.name) + '" src="' + esc(reader.result) + '">');
            change();
        };
        reader.onerror = () => toast('Không thể đọc ảnh.');
        reader.readAsDataURL(file);
        event.target.value = '';
    };
    editor.addEventListener('dragover', event => {
        event.preventDefault();
        if (event.dataTransfer.types.includes('Files')) editor.classList.add('dragging');
    });
    editor.addEventListener('dragleave', event => { if (!editor.contains(event.relatedTarget)) editor.classList.remove('dragging'); });
    editor.addEventListener('drop', event => {
        event.preventDefault();
        editor.classList.remove('dragging');
        upload([...event.dataTransfer.files]);
    });
    $('.edit-tools',editor).onmousedown = event => { if (event.target.closest('button')) event.preventDefault(); };
    editor.onclick = async event => {
        const button = event.target.closest('button');
        if (!button) return;
        const { compose, edit, remove: fileId } = button.dataset;
        if (edit) {
            if (edit === 'image') { $('.image-input',editor).click(); return; }
            body.focus();
            if (edit === 'link') {
                const url = prompt(t('Địa chỉ liên kết HTTPS, HTTP hoặc mailto'));
                if (!url || !/^(https?:\/\/|mailto:)/i.test(url)) return;
                const selection = document.getSelection();
                if (selection && selection.isCollapsed) document.execCommand('insertHTML',false,'<a href="' + esc(url) + '">' + esc(url) + '</a>');
                else document.execCommand('createLink',false,url);
            } else if (edit === 'table') {
                document.execCommand('insertHTML',false,'<table><tbody><tr><td>' + t('Nội dung') + '</td><td>' + t('Nội dung') + '</td></tr><tr><td>' + t('Nội dung') + '</td><td>' + t('Nội dung') + '</td></tr></tbody></table><p><br></p>');
            } else {
                document.execCommand(edit,false);
            }
            change();
            return;
        }
        if (compose === 'minimize') { editor.classList.toggle('minimized'); editor.classList.remove('large'); return; }
        if (compose === 'expand') { editor.classList.toggle('large'); editor.classList.remove('minimized'); return; }
        if (compose === 'attachment') { $('.file-input',editor).click(); return; }
        if (compose === 'schedule') {
            const field = $('.send-date',editor);
            field.hidden = !field.hidden;
            if (field.hidden) input('due').value = '';
            else input('due').focus();
            return;
        }
        if (busy) return;
        busy = true;
        try {
            if (fileId) {
                await api('/api/draft/' + id + '/file/' + fileId,'DELETE');
                files.splice(files.findIndex(x => x.id === fileId),1);
                showFiles();
            } else if (compose === 'close') {
                if (persisted || revision > 1 || draft || correspondent || subject) await save();
                remove();
            } else if (compose === 'discard') {
                if ((persisted || revision > 1) && !confirm(t('Xóa bản nháp này?'))) return;
                clearTimeout(timer);
                await pending.catch(() => {});
                if (persisted) await api('/api/draft/' + id,'DELETE');
                remove();
            } else if (compose === 'send') {
                if (!input('to').value.trim() && !input('cc').value.trim() && !input('bcc').value.trim()) {
                    toast('Nhập ít nhất một người nhận.'); input('to').focus(); return;
                }
                if (!$('.send-date',editor).hidden && !input('due').value) {
                    toast('Chọn thời điểm gửi.'); input('due').focus(); return;
                }
                await save();
                const due = input('due').value ? new Date(input('due').value).toISOString() : null;
                await api('/api/send','POST',{id,due});
                toast(due ? 'Đã hẹn giờ gửi.' : 'Đã đưa thư vào hàng đợi.');
                remove();
            }
        } catch (error) { report(error); }
        finally { busy = false; }
    };
    showFiles();
    $('#compose-stack').append(editor);
    composers.set(id,editor);
    input('to').focus();
}
