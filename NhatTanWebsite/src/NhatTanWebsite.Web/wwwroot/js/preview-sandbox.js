'use strict';
(()=>{
    document.addEventListener('submit',event=>{event.preventDefault();event.stopImmediatePropagation();},true);
    document.querySelectorAll('form').forEach(form=>{
        form.dataset.previewDisabled='true';
        const notice=document.createElement('p');notice.className='nt-preview-form-notice';notice.textContent=document.documentElement.lang==='en'?'Preview mode: forms do not send real data.':'Chế độ xem trước: biểu mẫu không gửi dữ liệu thật.';form.prepend(notice);
        form.querySelectorAll('button[type=submit],button:not([type]),input[type=submit]').forEach(button=>{if(button.tagName==='BUTTON')button.type='button';button.addEventListener('click',event=>{event.preventDefault();notice.scrollIntoView({block:'nearest'});});});
    });
})();
