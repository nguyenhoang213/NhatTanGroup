(() => {
    const node=document.getElementById('wmDeadlineModal'),form=document.getElementById('wmDeadlineForm');
    if(!node || !form || !window.bootstrap)return;
    const modal=bootstrap.Modal.getOrCreateInstance(node),input=form.elements.DueAt,error=form.querySelector('[data-deadline-error]');
    let trigger,originalDue;
    document.addEventListener('click',event=>{
        const button=event.target.closest('.wm-deadline-edit');if(!button || form.dataset.submitting)return;
        event.preventDefault();event.stopPropagation();
        const row=button.closest('[data-task-row]');if(!row)return;
        trigger=button;form.elements.Id.value=button.dataset.taskId;form.elements.RowVersion.value=row.dataset.version;
        input.value=button.dataset.dueAt||'';originalDue=input.value;input.min=button.dataset.startAt||'';
        input.setCustomValidity('');error.hidden=true;error.textContent='';
        form.querySelector('[data-deadline-task-title]').textContent=row.querySelector('.wm-open-detail')?.textContent||'';
        modal.show();
    });
    node.addEventListener('shown.bs.modal',()=>input.focus());
    node.addEventListener('hide.bs.modal',event=>{if(form.dataset.submitting)event.preventDefault();});
    function restoreFocus(){
        const button=trigger?.isConnected?trigger:document.querySelector('.wm-deadline-edit[data-task-id="'+CSS.escape(form.elements.Id.value)+'"]');
        button?.focus({preventScroll:true});
    }
    node.addEventListener('hidden.bs.modal',restoreFocus);
    form.querySelector('[data-deadline-clear]').addEventListener('click',()=>{input.value='';input.setCustomValidity('');input.focus();});
    input.addEventListener('input',()=>input.setCustomValidity(''));
    form.addEventListener('submit',async event=>{
        event.preventDefault();if(form.dataset.submitting || !form.reportValidity())return;
        if(input.value===originalDue){modal.hide();return;}
        const payload=new FormData(form),controls=[...form.elements].filter(e=>'disabled' in e).map(e=>[e,e.disabled]);
        form.dataset.submitting='true';controls.forEach(([e])=>e.disabled=true);error.hidden=true;
        let saved=false;
        try{
            const response=await fetch(form.action,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});
            if(response.redirected)throw Error('Phiên đăng nhập đã hết hạn hoặc không còn quyền sửa công việc.');
            if(!response.ok){
                let message=response.status===409?'Công việc đã thay đổi. Đóng và tải lại danh sách trước khi sửa tiếp.':response.status===403?'Chỉ người giao có đủ quyền mới được sửa hạn xử lý.':'Không thể lưu hạn xử lý.';
                const type=response.headers.get('content-type')||'';
                if(type.includes('json')){const data=await response.json();message=Object.values(data.errors||{}).flat().join(' ')||data.message||message;}
                else if(response.status===400)message=(await response.text())||message;
                throw Error(message);
            }
            if(!(response.headers.get('content-type')||'').includes('application/json'))throw Error('Phản hồi không hợp lệ. Hãy tải lại danh sách để đối chiếu.');
            await response.json();saved=true;
        }catch(reason){error.textContent=reason.message;error.hidden=false;}
        finally{delete form.dataset.submitting;controls.forEach(([e,disabled])=>e.disabled=disabled);}
        if(saved){
            modal.hide();
            try{await window.refreshWorkList();restoreFocus();}
            catch{window.PageMessages?.show('Đã lưu hạn xử lý. Danh sách chưa cập nhật được; hãy tải lại trang.','warning');}
        }
    });
})();
