(() => {
    'use strict';
    const drafts=new WeakMap();
    const signature=form=>[...new FormData(form)].map(([key,value])=>key+'='+ (value instanceof File?value.name+':'+value.size:value)).join('&');
    document.querySelectorAll('.wm-collaboration-form').forEach(form=>drafts.set(form,signature(form)));
    let leaving=false;
    document.addEventListener('submit',async event=>{
        const form=event.target.closest('.wm-collaboration-form');if(!form)return;event.preventDefault();
        if(form.dataset.submitting==='true' || !form.reportValidity())return;
        if(form.dataset.confirm && !confirm(form.dataset.confirm))return;
        const payload=new FormData(form);const controls=[...form.elements].filter(control=>'disabled' in control).map(control=>({control,disabled:control.disabled}));
        const output=form.querySelector('.wm-collaboration-error');output.textContent='';form.dataset.submitting='true';controls.forEach(item=>item.control.disabled=true);
        try{
            const response=await fetch(form.action,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(response.redirected && new URL(response.url,location.origin).pathname.startsWith('/Account/'))throw new Error('Phiên đăng nhập đã hết hạn. Nội dung đang nhập được giữ lại.');
            if(!response.ok){const text=await response.text();throw new Error(response.status===409?'Dữ liệu đã thay đổi. Nội dung được giữ lại; hãy tải lại và đối chiếu.':text && !text.trimStart().startsWith('<')?text:'Không thể lưu. Kiểm tra quyền và dữ liệu đang nhập.');}
            const dirtyOthers=[...document.querySelectorAll('.wm-collaboration-form')].some(other=>other!==form && drafts.has(other) && drafts.get(other)!==signature(other));
            if(dirtyOthers && !confirm('Đã lưu. Có biểu mẫu khác chưa lưu; tải lại trang để cập nhật?')){output.textContent='Đã lưu. Tải lại khi đã xử lý các nội dung còn lại.';return;}
            leaving=true;location.reload();
        }catch(error){output.textContent=error.message;}
        finally{delete form.dataset.submitting;controls.forEach(item=>item.control.disabled=item.disabled);}
    });
    window.addEventListener('beforeunload',event=>{if(!leaving && [...document.querySelectorAll('.wm-collaboration-form')].some(form=>drafts.has(form) && drafts.get(form)!==signature(form))){event.preventDefault();event.returnValue='';}});
})();
