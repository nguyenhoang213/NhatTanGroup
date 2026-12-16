(() => {
    'use strict';
    // Capture before the existing delegated panel handler takes its FormData snapshot.
    document.addEventListener('submit', event => {
        const form=event.target;
        if(!(form instanceof HTMLFormElement))return;
        const status=form.querySelector('[data-metadata-status]');
        if(status?.selectedOptions[0])form.elements.namedItem('Status').value=status.selectedOptions[0].dataset.status;
        form.querySelectorAll('[data-metadata-select]').forEach(select=>{
            const hidden=form.elements.namedItem(select.dataset.metadataSelect);
            if(hidden)hidden.value=[...select.selectedOptions].map(o=>o.value).filter(Boolean).join(',');
        });
        form.querySelectorAll('[data-metadata-date]').forEach(input=>{
            const hidden=form.elements.namedItem(input.dataset.metadataDate);
            if(hidden)hidden.value=input.value?input.value+'+07:00':'';
        });
    },true);
    document.addEventListener('change',event=>{
        const select=event.target.closest('[data-metadata-filter-field]');if(!select)return;
        const form=select.closest('form');const value=form.elements.namedItem('fieldValue');if(value)value.value='';
        form.querySelectorAll('[data-metadata-select="fieldValue"] option').forEach(option=>option.selected=false);
        form.querySelectorAll('[data-metadata-date="fieldValue"]').forEach(input=>input.value='');
        form.requestSubmit();
    });
    let sequence=0, timer;
    document.addEventListener('input',event=>{
        const input=event.target.closest('.wm-dependency-search');if(!input)return;
        clearTimeout(timer);const current=++sequence;
        timer=setTimeout(async()=>{
            const form=input.closest('form'),select=form.querySelector('[name="predecessorId"]');
            try{
                const url=new URL(input.dataset.url,location.href);url.searchParams.set('q',input.value);
                const response=await fetch(url,{credentials:'same-origin',cache:'no-store'});
                if(!response.ok)throw new Error('Không thể tìm công việc. Hãy tải lại để kiểm tra quyền.');
                const items=await response.json();if(current!==sequence || !input.isConnected)return;
                select.replaceChildren(new Option('Chọn công việc',''));
                items.forEach(item=>select.add(new Option(item.name,item.id)));
            }catch(error){if(current===sequence){select.replaceChildren(new Option(error.message,''));}}
        },250);
    });
})();
