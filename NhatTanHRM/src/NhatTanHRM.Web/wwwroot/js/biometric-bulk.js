(() => {
    'use strict';
    const root=document.querySelector('[data-biometric-bulk]');if(!root)return;
    const q=s=>root.querySelector(s),base=root.dataset.base,panels=new Map(),retryIds=new Map(),overwriteIds=new Map();
    let ids=(root.dataset.active||'').split(',').filter(Boolean),requestId=crypto.randomUUID(),busy=false,timer=null;
    const labels={Planned:'Chờ gửi',Queued:'Đang chờ',Running:'Đang xử lý',WaitingForDevice:'Chờ máy online',Saving:'Đang ghi',Verifying:'Đang xác nhận',Completed:'Đã xác nhận',Failed:'Có lỗi',SubmitFailed:'Chưa gửi được',SkippedIncompatible:'Không hỗ trợ / không tương thích',SkippedIdentity:'Chưa xác minh hồ sơ',OverwriteConfirmationRequired:'Máy có mẫu khác',VerificationRequired:'Cần đối chiếu',Superseded:'Dữ liệu đã đổi',NotAuthorized:'Không còn quyền'};
    const el=(tag,text,css)=>{const n=document.createElement(tag);if(text!==undefined)n.textContent=text;if(css)n.className=css;return n;};
    const error=text=>{q('[data-bulk-error]').textContent=text;q('[data-bulk-error]').hidden=!text;};
    async function api(action,body){const response=await fetch(base+'/'+action,{method:body?'POST':'GET',credentials:'same-origin',cache:'no-store',headers:body?{'Content-Type':'application/x-www-form-urlencoded','X-Requested-With':'XMLHttpRequest'}:{},body:body?new URLSearchParams({__RequestVerificationToken:q('[name=__RequestVerificationToken]').value,...body}):undefined});let value;try{value=await response.json();}catch{throw Error('Không nhận được phản hồi. Tải lại để kiểm tra đợt đang chạy trước khi gửi lại.');}if(!response.ok)throw Error(value.message||'Không có quyền hoặc dữ liệu đã thay đổi.');return value;}
    function selection(){const select=q('[data-bulk-device]');q('[data-bulk-selection]').textContent=root.dataset.employees+' nhân viên · '+select.selectedOptions[0].textContent;requestId=crypto.randomUUID();}
    function paint(data){
        let panel=panels.get(data.id);
        if(!panel){panel=el('article',undefined,'card mb-3');panel.dataset.batchId=data.id;const body=el('div',undefined,'card-body p-3 p-md-4');panel.append(body);q('[data-bulk-progress]').append(panel);panels.set(data.id,panel);}
        const opened=panel.querySelector('details')?.open,body=panel.firstElementChild;body.replaceChildren();
        const heading=el('div',undefined,'d-flex justify-content-between flex-wrap gap-2 align-items-center mb-3');heading.append(el('h2',data.deviceName,'h6 fw-bold mb-0'),el('span',data.busy?'Đang đồng bộ':data.problems?'Cần đối chiếu':'Đã xử lý','badge '+(data.busy?'text-bg-primary':data.problems?'text-bg-warning':'text-bg-success')));body.append(heading);
        const handled=data.completed+data.problems+data.unsupported,progress=el('progress');progress.max=Math.max(data.total,1);progress.value=handled;progress.className='w-100';progress.setAttribute('aria-label','Tiến độ '+data.deviceName);body.append(progress);
        const counts=el('div',undefined,'d-flex flex-wrap gap-3 small my-3');counts.append(el('span','Đã xác nhận: '+data.completed+'/'+data.total,'text-success'),el('span','Chờ máy: '+data.waiting),el('span','Cần xử lý: '+data.problems,data.problems?'text-danger':''),el('span','Không tương thích: '+data.unsupported,'text-muted'));body.append(counts,el('p',data.message,'small text-muted'));
        const details=el('details');details.open=!!opened;details.append(el('summary','Xem trạng thái từng nhân viên','fw-semibold mb-2'));
        const responsive=el('div',undefined,'table-responsive'),table=el('table',undefined,'table table-sm align-middle small'),head=el('thead'),tr=el('tr');
        ['Mã nhân viên','Họ tên','Dữ liệu','Trạng thái','Chi tiết','Thao tác'].forEach(text=>tr.append(el('th',text,'text-nowrap')));head.append(tr);table.append(head);const rows=el('tbody');
        data.rows.forEach(row=>{
            const tr=el('tr'),kind=row.kind==='SyncUser'?'Hồ sơ / ID':row.kind==='CardSync'?'Thẻ':row.slot===0?'Khuôn mặt':'Vân tay '+row.slot;
            tr.append(el('td',row.code,'text-nowrap'),el('td',row.name),el('td',kind,'text-nowrap'),el('td',labels[row.state]||row.state,'text-nowrap'),el('td',row.message));
            const action=el('td');
            if(row.canOverwrite){
                const replace=el('button','Thay bằng mẫu trên server','btn btn-outline-danger btn-sm text-nowrap');replace.type='button';replace.dataset.bulkOverwrite=row.operationId;
                replace.addEventListener('click',async()=>{
                    if(!window.confirm('Dùng mẫu server revision '+row.revision+' thay '+kind.toLowerCase()+' của '+row.name+' ('+row.code+'), ID máy '+row.deviceEmployeeCode+' trên '+data.deviceName+'? Mẫu hiện tại ở đúng vị trí này sẽ được thay.'))return;
                    const key=data.id+':'+row.operationId,request=overwriteIds.get(key)||crypto.randomUUID();overwriteIds.set(key,request);replace.disabled=true;error('');
                    try{
                        const result=await api('ConfirmBulkOverwrite',{id:data.id,operationId:row.operationId,clientRequestId:request});
                        ids=ids.filter(id=>id!==data.id).concat(result.ids);panel.remove();panels.delete(data.id);await poll();
                    }catch(e){error(e.message);replace.disabled=false;}
                });action.append(replace);
            }else if(data.busy&&row.state==='OverwriteConfirmationRequired')action.append(el('small','Chờ đợt kết thúc để chọn thay mẫu','text-muted'));
            tr.append(action);rows.append(tr);
        });
        table.append(rows);responsive.append(table);details.append(responsive);body.append(details);
        if(!data.busy&&(data.problems||data.retryable)){const retry=el('button',data.retryable?'Đồng bộ các mục còn lại':'Thử lại các mục lỗi','btn btn-outline-danger btn-sm mt-3');retry.type='button';retry.addEventListener('click',async()=>{retry.disabled=true;const retryId=retryIds.get(data.id)||crypto.randomUUID();retryIds.set(data.id,retryId);try{const result=await api('RetryBulkSync',{id:data.id,clientRequestId:retryId});ids=ids.filter(id=>id!==data.id).concat(result.ids);panels.get(data.id)?.remove();panels.delete(data.id);await poll();}catch(e){error(e.message);retry.disabled=false;}});body.append(retry);}
    }
    async function poll(){clearTimeout(timer);let running=false;try{for(const id of ids){const data=await api('BulkSyncStatus?'+new URLSearchParams({id}));paint(data);running=running||data.busy;}error('');}catch(e){error(e.message);running=true;}if(running&&root.isConnected)timer=setTimeout(poll,5000);}
    q('[data-bulk-form]').addEventListener('submit',async event=>{event.preventDefault();if(busy)return;busy=true;q('[data-bulk-start]').disabled=true;error('');try{const result=await api('StartBulkSync',{deviceId:q('[data-bulk-device]').value,clientRequestId:requestId,fingerprints:q('[data-bulk-finger]').checked,face:q('[data-bulk-face]').checked,cards:q('[data-bulk-card]').checked});ids=result.ids;for(const panel of panels.values())panel.remove();panels.clear();await poll();requestId=crypto.randomUUID();}catch(e){error(e.message);}finally{busy=false;q('[data-bulk-start]').disabled=false;}});
    q('[data-bulk-form]').addEventListener('change',selection);selection();if(ids.length)poll();
})();
