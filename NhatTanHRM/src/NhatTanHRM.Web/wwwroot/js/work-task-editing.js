(() => {
    function closeOutsideMenus(target) {
        document.querySelectorAll('.wm-detail-menu[open]').forEach(menu => {
            if (!menu.contains(target)) menu.open = false;
        });
    }
    document.addEventListener('pointerdown', event => closeOutsideMenus(event.target), true);
    document.addEventListener('focusin', event => closeOutsideMenus(event.target), true);
    document.addEventListener('keydown', event => {
        if (event.key !== 'Escape') return;
        const menus = [...document.querySelectorAll('.wm-detail-menu[open]')];
        if (!menus.length) return;
        menus.forEach(menu => menu.open = false);
        event.preventDefault();
        event.stopImmediatePropagation();
        menus[0].querySelector('summary')?.focus({preventScroll:true});
    }, true);
    let timer;
    document.addEventListener('input',event=>{
        const input=event.target.closest('.wm-participant-search,.wm-edit-employee-search,.wm-mention-search,.wm-workflow-people-search,.wm-reviewer-search');if(!input)return;
        clearTimeout(timer);
        const term=input.value;const form=input.closest('form');
        timer=setTimeout(async()=>{
            try{
                const url=new URL(input.dataset.url,location.origin);url.searchParams.set('q',term);
                const response=await fetch(url,{credentials:'same-origin',cache:'no-store'});if(!response.ok)return;
                const people=await response.json();if(!input.isConnected || input.value!==term)return;
                const selectors=input.matches('.wm-reviewer-search')?['[name="reviewerEmployeeId"]']:input.matches('.wm-workflow-people-search')?['[name="ProposedAssigneeEmployeeId"]']:input.matches('.wm-mention-search')?['[name="MentionEmployeeIds"]']:input.matches('.wm-edit-employee-search')?['[name="AssignedToEmployeeId"]','[name="ReviewerEmployeeId"]']:['.wm-collaborators','.wm-followers'];
                for(const selector of selectors){const select=form.querySelector(selector);if(!select)continue;
                    const selected=[...select.selectedOptions].map(o=>new Option(o.textContent,o.value,true,true));
                    const selectedIds=new Set(selected.map(o=>o.value));
                    const options=people.filter(p=>!selectedIds.has(String(p.id))).map(p=>new Option(`${p.name} (${p.code})`,p.id));
                    select.replaceChildren(...selected,...options);
                    if(!select.multiple && select.name==='ReviewerEmployeeId' && !selectedIds.has(''))select.prepend(new Option('Người giao',''));
                }
            }catch{/* Keep selected people and input on failure. */}
        },250);
    });
    document.addEventListener('change',event=>{
        const destination=event.target.closest('.wm-move-space-form [name="destinationId"]');
        if(destination)destination.form.elements.destinationVersion.value=destination.selectedOptions[0]?.dataset.version || '';
        const select=event.target.closest('.wm-task-select,.wm-select-page');if(!select)return;
        if(select.matches('.wm-select-page'))document.querySelectorAll('.wm-task-select').forEach(box=>box.checked=select.checked);
        updateCount();
    });
    function updateCount(){const count=document.querySelectorAll('.wm-task-select:checked').length;const output=document.querySelector('.wm-selected-count');if(output)output.textContent=`${count} công việc`;document.querySelector('.wm-bulk-form')?.classList.toggle('wm-has-selection',count>0);const all=document.querySelectorAll('.wm-task-select');const page=document.querySelector('.wm-select-page');if(page){page.checked=all.length>0&&count===all.length;page.indeterminate=count>0&&count<all.length;}}
    document.addEventListener('work-list-refreshed',updateCount);
    updateCount();
    document.addEventListener('submit',async event=>{
        const form=event.target.closest('.wm-detail form');if(!form || form.closest('#wmDetailPanel') || form.method.toLowerCase()!=='post' || event.defaultPrevented)return;
        const id=form.closest('[data-task-id]')?.dataset.taskId;if(!id)return;
        event.preventDefault();if(form.dataset.submitting)return;if(form.dataset.confirm && !confirm(form.dataset.confirm))return;
        form.dataset.submitting='true';const payload=new FormData(form);if(event.submitter?.name)payload.set(event.submitter.name,event.submitter.value);const controls=[...form.elements].filter(c=>'disabled' in c).map(c=>({c,disabled:c.disabled}));controls.forEach(x=>x.c.disabled=true);
        try{
            const response=await fetch(form.action,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(!response.ok || response.redirected && response.url.includes('/Account/'))throw new Error(response.status===409?'Dữ liệu đã thay đổi. Nội dung đang nhập được giữ lại, hãy tải lại và đối chiếu.':'Không thể lưu. Kiểm tra quyền và dữ liệu đang nhập.');
            if (form.classList.contains('wm-delete-form')) { location.href = '/MyWork'; return; }
            const current = form.closest('.wm-detail');
            const fresh = await fetch(`/MyWork/Details/${encodeURIComponent(id)}`, { credentials: 'same-origin', cache: 'no-store', headers: { 'X-Work-Panel': '1' } });
            if (!fresh.ok || fresh.redirected) throw new Error('Đã lưu nhưng chưa cập nhật được chi tiết. Hãy tải lại để lấy phiên bản mới.');
            const updated = new DOMParser().parseFromString(await fresh.text(), 'text/html').querySelector('.wm-detail');
            if (!updated) throw new Error('Không thể cập nhật chi tiết công việc.');
            current.replaceWith(updated);
            document.dispatchEvent(new Event('notifications-changed'));
        }catch(reason){const message=document.createElement('div');message.className='alert alert-danger';message.setAttribute('role','alert');message.textContent=reason.message;form.prepend(message);}
        finally{delete form.dataset.submitting;controls.forEach(x=>x.c.disabled=x.disabled);}
    });
    document.addEventListener('submit',async event=>{
        const form=event.target.closest('.wm-bulk-form');if(!form)return;event.preventDefault();if(form.dataset.submitting)return;
        const rows=[...document.querySelectorAll('.wm-task-select:checked')].map(box=>box.closest('[data-task-row]'));
        const error=form.querySelector('.wm-bulk-error');error.textContent='';
        if(!rows.length || rows.length>100){error.textContent='Chọn từ 1 đến 100 công việc trên trang hiện tại.';return;}
        if(form.elements.Operation.value==='archive' && !confirm('Lưu trữ các công việc đã chọn? Tất cả sẽ được kiểm tra quyền và công việc con trước khi ghi.'))return;
        const data=new FormData(form);rows.forEach((row,i)=>{data.set(`Items[${i}].Id`,row.dataset.taskRow);data.set(`Items[${i}].RowVersion`,row.dataset.version);});
        form.dataset.submitting='true';const button=form.querySelector('button[type=submit]');button.disabled=true;
        try{
            const response=await fetch(form.action,{method:'POST',body:data,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(!response.ok)throw new Error(response.status===409?'Có công việc đã thay đổi. Chưa áp dụng thao tác hàng loạt; hãy tải lại.':'Không thể áp dụng toàn bộ lựa chọn. Kiểm tra quyền, dữ liệu và công việc con.');
            if(!(response.headers.get('content-type')||'').includes('application/json'))throw new Error('Phiên đăng nhập đã hết hạn.');
            await window.refreshWorkList();
        }catch(reason){error.textContent=reason.message;}finally{delete form.dataset.submitting;button.disabled=false;}
    });
})();

// Delegated subtask toggle also works after AJAX list refresh.
document.addEventListener('click',function(e){const button=e.target.closest('.wm-child-toggle');if(!button)return;const children=document.getElementById(button.getAttribute('aria-controls'));if(!children)return;e.preventDefault();e.stopPropagation();const expanded=button.getAttribute('aria-expanded')==='true';children.hidden=expanded;button.setAttribute('aria-expanded',String(!expanded));const icon=button.querySelector('i');if(icon){icon.classList.toggle('bi-chevron-down',!expanded);icon.classList.toggle('bi-chevron-right',expanded);}});
