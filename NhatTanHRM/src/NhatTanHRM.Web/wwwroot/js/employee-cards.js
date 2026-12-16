(() => {
    'use strict';
    const labels={Queued:'Đang chờ',Running:'Đang xử lý',WaitingForDevice:'Chờ máy online',Completed:'Hoàn tất',Failed:'Chưa thành công',Synced:'Đã xác nhận',Applying:'Đang ghi',Deleting:'Đang xóa',Deleted:'Đã xóa',ReassignedExternally:'Giữ thẻ đã chuyển chủ trên máy',VerificationRequired:'Cần kiểm tra lại'};
    function initialize(fragment){fragment.querySelectorAll('[data-biometrics]').forEach(root=>{
        const panel=root.querySelector('[data-bio-card-panel]');if(!panel||panel.dataset.mounted)return;panel.dataset.mounted='1';
        const q=s=>panel.querySelector(s),employeeId=Number(root.dataset.employeeId),base=root.dataset.base;
        let data=null,busy=false,timer=null,dead=false;
        const el=(tag,text,css)=>{const n=document.createElement(tag);if(text!==undefined)n.textContent=text;if(css)n.className=css;return n;};
        const message=(text,kind='success')=>{const area=q('[data-card-message]');area.textContent=text;area.hidden=!text;area.dataset.kind=kind;};
        const tone=state=>['Synced','Completed','Deleted'].includes(state)?'success':['Failed','VerificationRequired','Conflict'].includes(state)?'error':['Queued','Running','WaitingForDevice','Applying','Deleting'].includes(state)?'pending':'muted';
        const badge=state=>el('span',labels[state]||state,'bio-card-badge bio-card-badge-'+tone(state));
        async function api(action,body){const response=await fetch(base+'/'+action+(body?'':'?'+new URLSearchParams({employeeId})),{method:body?'POST':'GET',credentials:'same-origin',cache:'no-store',headers:body?{'Content-Type':'application/x-www-form-urlencoded','X-Requested-With':'XMLHttpRequest'}:{},body:body?new URLSearchParams({employeeId,__RequestVerificationToken:root.querySelector('[name=__RequestVerificationToken]').value,...body}):undefined});let value;try{value=await response.json();}catch{throw Error('Không nhận được phản hồi. Tải lại trạng thái trước khi thử lại.');}if(!response.ok)throw Error(value.message||'Bạn không có quyền hoặc thao tác chưa thành công.');return value;}
        function button(text,fn,css='btn btn-sm btn-outline-primary',icon){const b=el('button',undefined,css);if(icon){const i=el('i',undefined,'bi '+icon+' me-1');i.setAttribute('aria-hidden','true');b.append(i);}b.append(document.createTextNode(text));b.type='button';b.disabled=busy;b.addEventListener('click',()=>run(fn));return b;}
        async function load(){if(dead||!root.isConnected)return;data=await api('Cards');render();clearTimeout(timer);if(data.operations.some(o=>['Queued','Running','WaitingForDevice'].includes(o.state)))timer=setTimeout(()=>load().catch(e=>message(e.message,'error')),3000);}
        async function run(fn){if(busy)return;busy=true;panel.setAttribute('aria-busy','true');panel.querySelectorAll('button').forEach(b=>b.disabled=true);try{await fn();await load();}catch(e){message(e.message,'error');}finally{busy=false;panel.setAttribute('aria-busy','false');panel.querySelectorAll('button').forEach(b=>b.disabled=false);paintDevice();}}
        function paintDevice(){
            const select=q('[data-card-device]'),device=data?.devices.find(d=>String(d.id)===select.value),info=q('[data-card-device-info]');info.replaceChildren();
            if(device){info.append(el('span',device.online?'Đang kết nối':'Chưa kết nối','bio-card-badge bio-card-badge-'+(device.online?'success':'pending')));if(device.employeeDeviceCode)info.append(el('span','ID trên máy: '+device.employeeDeviceCode,'text-muted'));}
            else info.append(el('span','Chưa có máy được phép đồng bộ.','text-muted'));
            q('[data-card-read]').disabled=busy||!device;select.disabled=busy||!device;
        }
        function render(){
            q('[data-card-add]').hidden=!data.canRegister;q('[data-card-read]').hidden=!(data.canRegister&&data.canSync);
            const select=q('[data-card-device]'),previous=select.value;select.replaceChildren();data.devices.filter(d=>d.canSync).forEach(d=>{const option=el('option',d.name+(d.online?'':' · offline'));option.value=d.id;select.append(option);});if([...select.options].some(o=>o.value===previous))select.value=previous;
            q('[data-card-count]').textContent=String(data.cards.length);root.querySelector('[data-bio-card-count]').textContent=String(data.cards.length);paintDevice();
            const rows=q('[data-card-rows]');rows.replaceChildren();
            for(const card of data.cards){const tr=el('tr'),number=el('td',card.number,'bio-card-number'),note=el('td',card.note||'—','bio-card-note');number.dataset.label='Số thẻ';note.dataset.label='Ghi chú';tr.append(number,note);const states=el('td');states.dataset.label='Trạng thái theo máy';
                if(card.deletionRequested)states.append(el('div','Đang chờ xóa trên các máy','text-danger mb-2'));
                let more=null;
                card.devices.forEach((state,index)=>{const name=data.devices.find(d=>d.id===state.deviceId)?.name||'Thiết bị';const line=el('div',undefined,'bio-card-device-state'),heading=el('div',undefined,'bio-card-state-heading');heading.append(el('span',name,'fw-semibold'),badge(state.state));line.append(heading,el('small',state.message,'text-muted d-block mt-1'));
                    if(card.deletionRequested&&data.canDelete&&!['Deleted','ReassignedExternally'].includes(state.state))line.append(button('Thử xóa lại',()=>command('RetryDeleteCard',card,state.deviceId),'btn btn-sm btn-outline-danger mt-2','bi-arrow-clockwise'));
                    if(index<2)states.append(line);else{if(!more){more=el('details',undefined,'bio-card-more');more.append(el('summary','Xem thêm '+(card.devices.length-2)+' máy'));states.append(more);}more.append(line);}});
                if(!card.devices.length)states.append(el('span','Chưa đồng bộ máy','bio-card-badge bio-card-badge-muted'));tr.append(states);const actionCell=el('td'),actions=el('div',undefined,'bio-card-actions');actionCell.dataset.label='Thao tác';
                if(data.canSync&&!card.deletionRequested)actions.append(button('Đồng bộ sang máy',()=>{const id=Number(select.value);if(!id)throw Error('Chọn máy trước khi đồng bộ.');return command('SyncCard',card,id);},'btn btn-sm btn-outline-primary','bi-cloud-upload'));
                if(data.canDelete&&!card.deletionRequested)actions.append(button('Xóa thẻ',async()=>{if(!confirm('Xóa thẻ này khỏi hồ sơ và các máy đã quản lý? Máy offline sẽ chờ kết nối lại.'))return;const result=await api('DeleteCard',{cardId:card.id,expectedRevision:card.revision,clientRequestId:crypto.randomUUID()});message(result.message);},'btn btn-sm btn-outline-danger','bi-trash'));
                if(!actions.childElementCount)actions.append(el('span',card.deletionRequested?'Chờ xử lý':'Chỉ xem','text-muted'));
                actionCell.append(actions);tr.append(actionCell);rows.append(tr);
            }
            if(!data.cards.length){const tr=el('tr'),td=el('td',undefined,'bio-card-empty');td.colSpan=4;const icon=el('i',undefined,'bi bi-credit-card-2-front');icon.setAttribute('aria-hidden','true');td.append(icon,el('strong','Chưa có thẻ chấm công'),el('span','Thêm số thẻ hoặc đồng bộ thẻ từ máy để bắt đầu.'));tr.append(td);rows.append(tr);}
            const log=q('[data-card-operations]');log.replaceChildren();for(const op of data.operations.slice(0,12)){const d=data.devices.find(x=>x.id===op.deviceId),item=el('article'),heading=el('div',undefined,'bio-card-state-heading');heading.append(el('strong',d?.name||'Máy'),badge(op.state));item.append(heading,el('div',op.message,'text-muted mt-1'));log.append(item);}if(!data.operations.length)log.append(el('p','Chưa có hoạt động đồng bộ.','text-muted mb-0'));
        }
        async function command(action,card,deviceId){const result=await api(action,{cardId:card?.id||'',expectedRevision:card?.revision||0,deviceId,clientRequestId:crypto.randomUUID()});message(result.message);}
        q('[data-card-add]').addEventListener('submit',e=>{e.preventDefault();run(async()=>{const number=q('[data-card-number]');const result=await api('SaveCard',{number:number.value,note:q('[data-card-note]').value,clientRequestId:crypto.randomUUID()});number.value='';q('[data-card-note]').value='';message(result.message);});});
        q('[data-card-read]').addEventListener('click',()=>run(()=>{const id=Number(q('[data-card-device]').value);if(!id)throw Error('Chọn máy để lấy thẻ.');return command('ReadCards',null,id);}));
        q('[data-card-refresh]').addEventListener('click',()=>run(load));
        q('[data-card-device]').addEventListener('change',paintDevice);
        root.querySelector('[data-bio-type="card"]').addEventListener('click',()=>{load().catch(e=>message(e.message,'error'));});
    });}
    if(window.AppForms)window.AppForms.register('employee-cards',initialize);else document.addEventListener('DOMContentLoaded',()=>initialize(document));
})();
