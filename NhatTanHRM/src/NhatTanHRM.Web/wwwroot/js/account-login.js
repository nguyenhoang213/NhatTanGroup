(() => {
    'use strict';
    const password = document.getElementById('loginPassword');
    const toggle = document.getElementById('toggleLoginPassword');
    const form = document.getElementById('loginForm');
    if (!password || !toggle || !form) return;

    function setVisible(visible) {
        password.type = visible ? 'text' : 'password';
        toggle.setAttribute('aria-pressed', String(visible));
        const label = visible ? 'Ẩn mật khẩu' : 'Hiển thị mật khẩu';
        toggle.setAttribute('aria-label', label);
        toggle.title = label;
        const icon = toggle.querySelector('i');
        icon.classList.toggle('bi-eye', !visible);
        icon.classList.toggle('bi-eye-slash', visible);
    }

    toggle.addEventListener('click', () => setVisible(password.type === 'password'));
    form.addEventListener('submit', () => setVisible(false));
})();
