(() => {
    'use strict';
    const root=document.querySelector('[data-biometric-import]');if(!root)return;
    const q=selector=>root.querySelector(selector), base=root.dataset.base, anchor=Number(root.dataset.employeeId);
    const token=q('[name=__RequestVerificationToken]').value;
    const controls={device:q('[data-import-device]'),scope:q('[data-import-scope]'),person:q('[data-import-person]'),
        fingers:q('[data-import-fingers]'),face:q('[data-import-face]'),overwrite:q('[data-import-overwrite]')};
    const fingerNames=['Khuôn mặt','Ngón cái tay trái','Ngón trỏ tay trái','Ngón giữa tay trái','Ngón áp út tay trái','Ngón út tay trái',
        'Ngón cái tay phải','Ngón trỏ tay phải','Ngón giữa tay phải','Ngón áp út tay phải','Ngón út tay phải'];
    let busy=false,dead=false,inventoryId=null,singleRequest=null,inventoryRequest=null;
    const rows=new Map(), requests=new Set();
    const element=(tag,text,css)=>{const node=document.createElement(tag);if(text!==undefined)node.textContent=text;if(css)node.className=css;return node;};
    function error(message){const box=q('[data-import-error]');box.textContent=message;box.hidden=!message;}
    function progress(message){q('[data-import-progress]').textContent=message;}
    async function api(action,{body=null,query={},json=false}={}) {
        if(dead)throw new DOMException('Page closed','AbortError');
        const url=new URL(base+'/'+action,location.origin);Object.entries(query).forEach(([key,value])=>url.searchParams.set(key,value));
        const abort=new AbortController();requests.add(abort);const timer=setTimeout(()=>abort.abort(),body&&json?120000:20000);
        const headers={'X-Requested-With':'XMLHttpRequest'};
        if(json){headers['Content-Type']='application/json';headers.RequestVerificationToken=token;}
        try {
            const response=await fetch(url,{method:body?'POST':'GET',credentials:'same-origin',cache:'no-store',signal:abort.signal,headers,
                body:body?(json?JSON.stringify(body):new URLSearchParams({...body,__RequestVerificationToken:token})):undefined});
            if(response.status===401||response.redirected&&new URL(response.url).pathname.toLowerCase().includes('/account/login'))throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại để tiếp tục.');
            if(response.status===403)throw new Error('Bạn không có quyền lấy dữ liệu trong phạm vi này.');
            if(!response.headers.get('content-type')?.includes('application/json'))throw new Error('Không nhận được kết quả hợp lệ. Giữ nguyên lựa chọn và kiểm tra phiên đăng nhập.');
            const result=await response.json();if(!response.ok)throw new Error(result.message||'Không thực hiện được thao tác.');return result;
        } catch(reason) {
            if(reason.name==='AbortError'&&!dead)throw new Error('Chưa nhận được phản hồi đúng hạn. Yêu cầu đã gửi có thể vẫn đang xử lý; thử lại giữ nguyên lựa chọn để đối chiếu.');
            if(reason instanceof TypeError)throw new Error('Mất kết nối. Giữ nguyên lựa chọn để thử lại cùng yêu cầu.');
            throw reason;
        } finally{clearTimeout(timer);requests.delete(abort);}
    }
    async function poll(op,employeeId,update) {
        const deadline=Date.now()+10*60*1000;
        while(!dead) {
            update?.(op);if(!op.busy)return op;
            if(Date.now()>deadline)throw new Error('Worker vẫn đang xử lý. Có thể mở nhật ký nhân viên để xem tiếp; không cần gửi thêm yêu cầu.');
            await new Promise(resolve=>setTimeout(resolve,900));op=await api('Status',{query:{employeeId,id:op.id}});
        }
        throw new DOMException('Page closed','AbortError');
    }
    async function guarded(action) {
        if(busy)return;busy=true;error('');root.setAttribute('aria-busy','true');
        const previous=[...root.querySelectorAll('button,input,select')].map(control=>({control,disabled:control.disabled}));
        previous.forEach(x=>x.control.disabled=true);
        try{await action();}catch(reason){if(!dead)error(reason.message);}
        finally{busy=false;root.removeAttribute('aria-busy');previous.forEach(x=>x.control.disabled=x.disabled);}
    }
    function options(){return {fingerprints:controls.fingers.checked,face:controls.face.checked,confirmOverwrite:controls.overwrite.checked};}
    function validate(){if(!controls.device.value)throw new Error('Chọn máy cần lấy dữ liệu.');if(!controls.fingers.checked&&!controls.face.checked)throw new Error('Chọn vân tay hoặc khuôn mặt cần lấy.');}
    function details(cell,results) {
        if(!results.length)return;
        const block=element('details'),summary=element('summary','Kết quả từng vị trí');block.append(summary);
        const list=element('ul',undefined,'small mt-2 mb-0');
        results.forEach(result=>list.append(element('li',(fingerNames[result.slot]||'Vị trí '+result.slot)+': '+result.message)));
        block.append(list);cell.append(block);
    }
    async function showPull(op,employeeId,cell) {
        cell.classList.remove('text-danger','text-success');
        const final=await poll(op,employeeId,view=>cell.textContent=view.message);
        const result=await api('PullResults',{query:{employeeId,id:op.id}});
        cell.textContent=final.message;details(cell,result.results);
        if(final.state==='Partial'||final.state==='Failed')cell.classList.add('text-danger');
        else if(final.state==='Completed')cell.classList.add('text-success');
        return final;
    }
    function renderPeople(people) {
        const body=q('[data-import-people]');body.replaceChildren();rows.clear();q('[data-import-select-all]').checked=false;
        q('[data-import-confirm]').checked=false;
        [...people].sort((a,b)=>Number(a.code)-Number(b.code)||a.code.localeCompare(b.code,'vi')).forEach(person=>{
            const row=element('tr'),checkCell=element('td'),check=element('input');row.dataset.importCode=person.code;check.type='checkbox';check.className='form-check-input';
            check.setAttribute('aria-label','Chọn ID '+person.code+' '+person.name);
            const valid=/^[0-9]+$/.test(person.code)&&Number(person.code)>0&&Number(person.code)<=2147483647;
            check.disabled=!valid;check.checked=valid&&(!!person.employeeId||person.canCreate);checkCell.append(check);
            const identity=element('td');identity.append(element('strong',person.code),element('div',person.name,'small text-muted'));
            const target=element('td'),select=element('select');select.className='form-select';select.setAttribute('aria-label','Nhân viên nhận dữ liệu ID '+person.code);
            select.append(new Option('Bỏ qua dòng này','0'));
            if(valid&&root.dataset.canCreate==='true')select.append(new Option('Tạo nhân viên mới từ máy','-1'));
            for(const option of controls.person.options)select.append(option.cloneNode(true));
            select.value=person.employeeId?String(person.employeeId):person.canCreate?'-1':'0';
            const name=element('input');name.type='text';name.maxLength=101;name.className='form-control mt-2';name.value=person.name;
            name.setAttribute('aria-label','Họ và tên để tạo nhân viên mới cho ID '+person.code);name.placeholder='Họ và tên đầy đủ của nhân viên mới';
            name.hidden=select.value!=='-1';target.append(select,name);
            const result=element('td',person.message,'small');
            select.addEventListener('change',()=>{name.hidden=select.value!=='-1';check.checked=valid&&select.value!=='0';});
            row.append(checkCell,identity,target,result);body.append(row);
            rows.set(person.code,{person,check,select,name,result});
        });
        q('[data-import-preview]').hidden=false;progress('Đã đọc '+people.length+' ID. Đối chiếu và chọn các dòng cần nhập; mỗi lần tối đa 500 dòng.');
    }
    async function read() {
        validate();progress('Đang gửi yêu cầu đọc dữ liệu từ máy…');q('[data-import-result-panel]').hidden=true;
        if(controls.scope.value==='all') {
            const signature=controls.device.value;
            if(inventoryRequest?.signature!==signature)inventoryRequest={signature,id:crypto.randomUUID()};
            const op=await api('ReadUsers',{body:{employeeId:anchor,deviceId:controls.device.value,clientRequestId:inventoryRequest.id}});
            const final=await poll(op,anchor,view=>progress(view.message));
            if(final.state!=='Completed'){inventoryRequest=null;progress('');throw new Error(final.message);}
            const people=await api('InventoryPreview',{query:{employeeId:anchor,id:op.id}});
            inventoryId=op.id;inventoryRequest=null;renderPeople(people);return;
        }
        q('[data-import-preview]').hidden=true;
        const person=Number(controls.person.value),settings=options();
        const signature=JSON.stringify({person,device:controls.device.value,...settings});
        if(singleRequest?.signature!==signature)singleRequest={signature,id:crypto.randomUUID()};
        const op=await api('Pull',{body:{employeeId:person,deviceId:controls.device.value,clientRequestId:singleRequest.id,...settings}});
        const body=q('[data-import-results]');body.replaceChildren();const row=element('tr'),cell=element('td');
        row.append(element('td',controls.person.selectedOptions[0]?.textContent||'Nhân viên'),cell);body.append(row);q('[data-import-result-panel]').hidden=false;
        const final=await showPull(op,person,cell);progress(final.message);singleRequest=null;
    }
    async function apply() {
        validate();if(!inventoryId)throw new Error('Đọc lại danh sách từ máy trước khi nhập.');
        const selected=[...rows.values()].filter(row=>row.check.checked&&row.select.value!=='0');
        if(!selected.length||selected.length>500)throw new Error('Chọn từ 1 đến 500 nhân viên cho mỗi lần nhập.');
        const confirmed=q('[data-import-confirm]').checked;
        if(selected.some(row=>(row.select.value==='-1'||row.person.requiresConfirmation||Number(row.select.value)!==row.person.employeeId)&&!confirmed))
            throw new Error('Đối chiếu bảng và đánh dấu xác nhận đúng người cho các dòng tạo mới hoặc đổi liên kết.');
        progress('Đang đối chiếu và tạo yêu cầu nhập…');
        const result=await api('ImportUsers',{json:true,query:{employeeId:anchor},body:{inventoryId,...options(),people:selected.map(row=>({
            code:row.person.code,employeeId:Number(row.select.value),fullName:row.name.value.trim(),confirmIdentity:confirmed}))}});
        let complete=0;const queue=[...result];
        await Promise.all(Array.from({length:Math.min(4,queue.length)},async()=>{
            while(queue.length&&!dead) {
                const item=queue.shift(),target=rows.get(item.code);if(!target)continue;
                try{
                    target.result.textContent=item.message;
                    if(item.operation)await showPull(item.operation,item.employeeId,target.result);
                    else target.result.classList.add('text-danger');
                }catch(reason){target.result.textContent=reason.message;target.result.classList.add('text-danger');}
                complete++;progress('Đã có kết quả '+complete+'/'+result.length+' nhân viên. Không ghi dữ liệu xuống máy.');
            }
        }));
    }
    controls.scope.addEventListener('change',()=>{q('[data-import-person-row]').hidden=controls.scope.value==='all';q('[data-import-preview]').hidden=true;inventoryId=null;});
    controls.device.addEventListener('change',()=>{inventoryId=null;q('[data-import-preview]').hidden=true;});
    q('[data-import-person-row]').hidden=controls.scope.value==='all';
    q('[data-import-select-all]').addEventListener('change',event=>rows.forEach(row=>{if(!row.check.disabled)row.check.checked=event.target.checked&&row.select.value!=='0';}));
    q('[data-import-read]').addEventListener('click',()=>guarded(read));q('[data-import-apply]').addEventListener('click',()=>guarded(apply));
    window.addEventListener('pagehide',()=>{dead=true;requests.forEach(request=>request.abort());},{once:true});
})();
