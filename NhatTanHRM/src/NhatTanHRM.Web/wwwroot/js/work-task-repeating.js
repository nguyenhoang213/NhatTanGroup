(() => {
    if(window.workTaskRepeatingInitialized)return;
    window.workTaskRepeatingInitialized=true;
    document.addEventListener('click',event=>{const button=event.target.closest('.wm-repeat-quarter');if(!button)return;const form=button.closest('form');form.elements.namedItem('Frequency').value='Monthly';form.elements.namedItem('Interval').value='3';form.dispatchEvent(new Event('change',{bubbles:true}));});
    'use strict';
    const original=new WeakMap();let lookupSequence=0, timer;
    function groups(form){
        const destination=form.querySelector('[name="DestinationWorkspaceId"]')?.value||'';
        const group=form.querySelector('[name="WorkGroupId"]');if(!group)return;
        [...group.options].forEach(option=>{if(option.value)option.hidden=option.dataset.workspaceId!==destination;});
        if(group.selectedOptions[0]?.hidden)group.value='';
    }
    function initialize(){document.querySelectorAll('.wm-repeat-form').forEach(form=>{groups(form);if(!original.has(form))original.set(form,new URLSearchParams(new FormData(form)).toString());});}
    initialize();document.addEventListener('work-tools-updated',initialize);
    document.addEventListener('change',event=>{const input=event.target.closest('[data-repeat-destination]');if(input)groups(input.form);});
    document.addEventListener('input',event=>{
        const input=event.target.closest('.wm-repeat-people-search');if(!input)return;clearTimeout(timer);const sequence=++lookupSequence;
        timer=setTimeout(async()=>{
            const form=input.form;const workspace=form.elements.namedItem('DestinationWorkspaceId')?.value||'';
            try{
                const url=new URL(input.dataset.url,location.origin);url.searchParams.set('q',input.value);if(workspace)url.searchParams.set('workspaceId',workspace);
                const response=await fetch(url,{credentials:'same-origin',cache:'no-store'});if(!response.ok)return;const people=await response.json();
                if(sequence!==lookupSequence || !input.isConnected || workspace!==(form.elements.namedItem('DestinationWorkspaceId')?.value||''))return;
                for(const name of ['AssigneeEmployeeId','ReviewerEmployeeId']){
                    const select=form.elements.namedItem(name);if(!select)continue;
                    const selected=[...select.selectedOptions].map(option=>new Option(option.textContent,option.value,true,true));
                    const ids=new Set(selected.map(option=>option.value));
                    select.replaceChildren(...selected,...people.filter(person=>!ids.has(String(person.id))).map(person=>new Option(person.name+' · '+person.code,person.id)));
                    if(!ids.has(''))select.prepend(new Option('Giữ người trong nguồn',''));
                }
            }catch{/* Preserve selected values when a lookup is unavailable. */}
        },250);
    });
    async function send(form,preview){
        if(form.matches('[data-copy-composer]')){
            if(!window.workComposer?.prepare(form))return;
            form.elements.StartsAtLocal.value=form.elements.StartAt.value||form.elements.StartsAtLocal.value;
        }
        if(form.dataset.submitting==='true' || !form.reportValidity())return;
        if(!preview && form.dataset.confirm && !confirm(form.dataset.confirm))return;
        const payload=new FormData(form);const controls=[...form.elements].filter(control=>'disabled' in control).map(control=>({control,disabled:control.disabled}));
        form.dataset.submitting='true';controls.forEach(item=>item.control.disabled=true);
        const error=form.querySelector('.wm-repeat-error')||form.appendChild(Object.assign(document.createElement('div'),{className:'wm-repeat-error text-danger'}));error.setAttribute('role','alert');error.textContent='';
        try{
            const response=await fetch(preview?form.dataset.previewUrl:form.action,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(response.redirected && new URL(response.url,location.origin).pathname.startsWith('/Account/'))throw new Error('Phiên đăng nhập đã hết hạn. Nội dung đang nhập được giữ lại.');
            if(!response.ok){const text=await response.text();throw new Error(response.status===409?'Nguồn hoặc lịch đã thay đổi. Nội dung được giữ lại; hãy tải lại và đối chiếu.':text && !text.trimStart().startsWith('<')?text:'Không thể lưu. Kiểm tra quyền, người tham gia và thông tin đã nhập.');}
            if(!(response.headers.get('content-type')||'').includes('application/json'))throw new Error('Phản hồi không hợp lệ. Nội dung đang nhập được giữ lại.');
            const data=await response.json();
            if(preview){
                const output=form.querySelector('.wm-repeat-preview');output.replaceChildren();
                const list=document.createElement('ol');
                for(const item of data.occurrences||[]){const line=document.createElement('li');line.textContent=item.local.replace('T',' ')+' · '+item.timeZone+' · '+item.utc.replace('T',' ')+' UTC';list.append(line);}
                output.append(list);if(!list.childElementCount)output.textContent='Không có mốc hợp lệ trong khoảng đã chọn.';
            }else{
                const destination=new URL(data.url,location.origin);if(destination.origin!==location.origin || !destination.pathname.startsWith('/MyWork'))throw new Error('Đường dẫn kết quả không hợp lệ.');
                original.set(form,new URLSearchParams(payload).toString());form.dataset.saved='true';form.dataset.dirty='false';
                if(form.closest('#wmCreateModal'))form.dispatchEvent(new CustomEvent('work-copy-saved',{bubbles:true,detail:{url:destination.href}}));
                else if(form.closest('#wmToolsModal'))form.dispatchEvent(new CustomEvent('work-tools-saved',{bubbles:true,detail:{url:destination.href}}));else location.assign(destination.href);
            }
        }catch(reason){error.textContent=reason.message;}
        finally{delete form.dataset.submitting;delete form.dataset.saved;controls.forEach(item=>item.control.disabled=item.disabled);}
    }
    document.addEventListener('submit',event=>{const form=event.target.closest('.wm-repeat-form');if(!form)return;event.preventDefault();send(form,false);});
    document.addEventListener('click',event=>{const button=event.target.closest('.wm-preview-repeat');if(button){event.preventDefault();send(button.form,true);}});
    window.addEventListener('beforeunload',event=>{
        if([...document.querySelectorAll('.wm-repeat-form')].some(form=>!(form.dataset.saved==='true' && form.dataset.submitting==='true') && original.has(form) && original.get(form)!==new URLSearchParams(new FormData(form)).toString())){event.preventDefault();event.returnValue='';}
    });
})();
