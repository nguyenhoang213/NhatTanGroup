(() => {
    document.addEventListener('submit', event => {
        if (event.target.matches('[data-news-delete]') &&
            !window.confirm('Xóa bản tin này? Nhân viên sẽ không còn xem được bản tin và tệp đính kèm.'))
            event.preventDefault();
    });
    'use strict';
    document.querySelector('[data-news-publish]')?.addEventListener('submit', event => {
        if (!window.confirm('Công khai bản tin và gửi thông báo đến những người nhận đã chọn?')) event.preventDefault();
    });
    const all = document.querySelector('#AllEmployees');
    const recipients = document.querySelector('[data-news-recipients]');
    if (!all || !recipients) return;
    const sync = () => { recipients.hidden = all.checked; };
    all.addEventListener('change', sync); sync();
    const normalize = text => text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
    document.querySelector('#newsPeopleSearch').addEventListener('input', event => {
        const keyword = normalize(event.target.value.trim());
        for (const option of recipients.querySelectorAll('option')) option.hidden = !option.selected && !normalize(option.textContent).includes(keyword);
    });
})();
