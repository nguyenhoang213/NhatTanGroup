(() => {
    'use strict';
    const form = document.querySelector('[data-avatar-upload]');
    if (!form) return;
    const input = form.querySelector('input[type=file]');
    const button = form.querySelector('button[type=submit]');
    const status = form.querySelector('[data-avatar-status]');
    const initialText = button.textContent;
    let busy = false;

    async function prepare(file) {
        // Mobile libraries can provide HEIC or large camera images. Decode in the browser,
        // then send a bounded JPEG; server-side image validation remains authoritative.
        if (file.size > 40 * 1024 * 1024) throw new Error('Ảnh quá lớn. Vui lòng chọn ảnh dưới 40 MB.');
        if (!/\.(jpe?g|png|webp|heic|heif|avif)$/i.test(file.name) &&
            !/^image\/(jpeg|png|webp|heic|heif|avif)$/i.test(file.type))
            throw new Error('Vui lòng chọn ảnh JPG, PNG, WEBP hoặc ảnh từ thư viện điện thoại.');
        const url = URL.createObjectURL(file);
        try {
            const image = new Image();
            image.src = url;
            try { await image.decode(); }
            catch { throw new Error('Không đọc được ảnh này. Vui lòng chọn ảnh JPG hoặc PNG.'); }
            const scale = Math.min(1, 1600 / Math.max(image.naturalWidth, image.naturalHeight));
            const canvas = document.createElement('canvas');
            canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
            canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
            const context = canvas.getContext('2d');
            context.fillStyle = '#ffffff';
            context.fillRect(0, 0, canvas.width, canvas.height);
            context.drawImage(image, 0, 0, canvas.width, canvas.height);
            const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.88));
            if (!blob || blob.size > 5 * 1024 * 1024) throw new Error('Không thể chuẩn bị ảnh. Vui lòng chọn ảnh nhỏ hơn.');
            return blob;
        } finally { URL.revokeObjectURL(url); }
    }

    form.addEventListener('submit', async event => {
        event.preventDefault();
        if (busy) return;
        const file = input.files?.[0];
        if (!file) { status.textContent = 'Vui lòng chọn ảnh.'; return; }
        busy = true;
        button.disabled = true;
        input.disabled = true;
        button.textContent = 'Đang lưu ảnh…';
        status.classList.remove('text-danger');
        status.textContent = 'Đang chuẩn bị và tải ảnh lên…';
        form.setAttribute('aria-busy', 'true');
        const controller = new AbortController();
        const timeout = setTimeout(() => controller.abort(), 60000);
        try {
            const blob = await prepare(file);
            const data = new FormData(form);
            data.set('avatar', blob, 'avatar.jpg');
            const response = await fetch(form.action, {
                method: 'POST', body: data, credentials: 'same-origin',
                headers: { Accept: 'application/json' }, signal: controller.signal
            });
            if (response.redirected) throw new Error('Phiên đăng nhập đã thay đổi. Vui lòng tải lại trang và thử lại.');
            const result = response.headers.get('Content-Type')?.includes('application/json') ? await response.json() : null;
            if (!response.ok) throw new Error(result?.message || `Không lưu được ảnh (HTTP ${response.status}). Vui lòng thử lại.`);
            if (!result?.avatarUrl?.startsWith('/uploads/')) throw new Error('Không nhận được đường dẫn ảnh. Vui lòng tải lại trang.');
            // Reload also refreshes every server-rendered account menu and add/remove action.
            // Keeping the POST response as JSON leaves errors visible inside the open modal.
            status.textContent = result.message;
            window.location.reload();
        } catch (error) {
            status.classList.add('text-danger');
            status.textContent = error.name === 'AbortError' ? 'Tải ảnh quá lâu. Vui lòng kiểm tra mạng rồi thử lại.' : error.message || 'Không tải được ảnh. Vui lòng thử lại.';
        } finally {
            clearTimeout(timeout);
            busy = false;
            button.disabled = false;
            input.disabled = false;
            button.textContent = initialText;
            form.removeAttribute('aria-busy');
        }
    });
})();
