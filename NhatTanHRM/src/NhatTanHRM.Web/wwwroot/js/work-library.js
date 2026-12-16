(() => {
    'use strict';
    const list = f => [...f.querySelectorAll('[data-library-node]')];
    const strings = new Set(['Title','Description']);
    function parents(f) {
        const rows=list(f);
        for(const row of rows){let field=row.querySelector('[data-library-node-field=ParentKey]');if(!field)continue;const value=field.value;
            if(field.tagName!=='SELECT'){const select=document.createElement('select');select.className='form-select';select.dataset.libraryNodeField='ParentKey';select.disabled=field.readOnly;select.required=!field.readOnly;field.replaceWith(select);field=select;}
            field.replaceChildren(new Option(field.disabled?'Công việc chính':'Chọn công việc cha',''));
            for(const parent of rows)if(parent!==row)field.add(new Option(parent.querySelector('[data-library-node-field=Title]').value,parent.dataset.libraryNode));
            field.value=value;
        }
    }
    function people(f) {
        const known=JSON.parse(f.querySelector('[data-library-people]')?.textContent||'[]');const names=new Map(known.map(p=>[String(p.Id),p.Name+' · '+p.Code]));
        f.querySelectorAll('input[data-library-node-field=AssigneeId],input[data-library-node-field=ReviewerId],input[data-library-node-field=Followers],input[data-library-node-field=Collaborators],input[name=AssigneeEmployeeId],input[name^="Assignees["]').forEach(hidden=>{
            if(hidden.dataset.pickerReady)return;hidden.dataset.pickerReady='true';hidden.type='hidden';
            const multiple=['Followers','Collaborators'].includes(hidden.dataset.libraryNodeField),box=document.createElement('div'),chips=document.createElement('div'),search=document.createElement('input'),results=document.createElement('div');
            box.className='wm-library-person';search.type='search';search.className='form-control';search.placeholder='Tìm tên hoặc mã nhân viên…';search.dataset.libraryPeopleSearch='';search.setAttribute('aria-label','Tìm nhân viên');results.className='list-group shadow-sm';box.append(chips,search,results);hidden.after(box);
            function selected(){chips.replaceChildren();for(const id of hidden.value.split(',').filter(Boolean)){const chip=document.createElement('button');chip.type='button';chip.className='btn btn-light btn-sm me-1 mb-1';chip.textContent=(names.get(id)||'Nhân viên đã chọn')+' ×';chip.setAttribute('aria-label','Bỏ '+(names.get(id)||'nhân viên'));chip.onclick=event=>{event.preventDefault();hidden.value=hidden.value.split(',').filter(v=>v!==id).join(',');hidden.dispatchEvent(new Event('change',{bubbles:true}));selected();};chips.append(chip);}}
            selected();let timer,request,sequence=0;
            search.addEventListener('input',()=>{clearTimeout(timer);request?.abort();const serial=++sequence;results.replaceChildren();if(search.value.trim().length<2)return;
                timer=setTimeout(async()=>{request=new AbortController();const destination=f.querySelector('[name=DestinationWorkspaceId],[name=WorkspaceId]')?.value||'';const url=new URL('/MyWork/SearchEmployees',location.origin);url.searchParams.set('q',search.value.trim());if(destination)url.searchParams.set('workspaceId',destination);
                    try{const response=await fetch(url,{credentials:'same-origin',signal:request.signal});if(!response.ok || response.redirected)throw new Error('Không thể tìm nhân viên trong phạm vi hiện tại.');const found=await response.json();if(serial!==sequence || !search.isConnected)return;
                        results.replaceChildren();for(const person of found){const button=document.createElement('button');button.type='button';button.className='list-group-item list-group-item-action';button.textContent=person.name+' · '+person.code;button.onclick=event=>{event.preventDefault();names.set(String(person.id),button.textContent);hidden.value=multiple?[...new Set(hidden.value.split(',').filter(Boolean).concat(String(person.id)))].join(','):String(person.id);hidden.dispatchEvent(new Event('change',{bubbles:true}));selected();search.value='';results.replaceChildren();};results.append(button);}
                    }catch(error){if(error.name!=='AbortError' && serial===sequence){const message=document.createElement('small');message.textContent=error.message;results.replaceChildren(message);}}
                },250);
            });search.addEventListener('keydown',event=>{if(event.key==='Escape')results.replaceChildren();if(event.key==='ArrowDown'){event.preventDefault();results.querySelector('button')?.focus();}});
        });
    }
    function nodes(f) {
        return list(f).map(row => {
            const n=JSON.parse(row.dataset.nodeJson);n.Key=Number(row.dataset.libraryNode);
            row.querySelectorAll('[data-library-node-field]').forEach(input=>{
                const key=input.dataset.libraryNodeField;
                n[key]=strings.has(key)?input.value:key==='Checklists'?input.value.split('\n').map(s=>s.trim()).filter(Boolean):['Followers','Collaborators'].includes(key)?input.value.split(',').filter(s=>s.trim()).map(Number):input.value===''?(key==='AssigneeId'?0:null):Number(input.value);
            });
            row.querySelectorAll('[data-library-node-rule]').forEach(input=>n.Rules[input.dataset.libraryNodeRule]=input.checked);
            return n;
        });
    }
    function serialize(f) {
        if(f.querySelector('[name=NodesJson]') && list(f).length)f.querySelector('[name=NodesJson]').value=JSON.stringify(nodes(f));
        window.workReportDesigner?.index(f);
        f.querySelectorAll('[name=WorkspaceId]').forEach(input=>{if(f.querySelector('[name=Scope]')?.value!=='Workspace')input.value='';});
    }
    function tab(f,index) {
        const tabs=[...f.querySelectorAll('[data-library-tab]')];index=Math.max(0,Math.min(index,tabs.length-1));f.dataset.tab=index;
        tabs.forEach((t,i)=>{t.classList.toggle('active',i===index);t.setAttribute('aria-selected',String(i===index));});
        f.querySelectorAll('[data-library-pane]').forEach(p=>p.hidden=Number(p.dataset.libraryPane)!==index);
        f.querySelector('[data-library-prev]').hidden=index===0;f.querySelector('[data-library-next]').hidden=index===tabs.length-1;
        if(f.querySelector('[data-library-report-preview]') && index===2)previewReport(f);
    }
    function previewReport(f) {
        const target=f.querySelector('[data-library-report-preview]');if(!target)return;target.replaceChildren();
        f.querySelectorAll('.wm-report-field-list>[data-report-field]').forEach(row=>{
            const get=k=>row.querySelector('[data-report-name="'+k+'"]')?.value||'';
            const label=document.createElement('label');label.className='d-block mb-3';label.append(document.createTextNode(get('Name')+(row.querySelector('[data-report-name=Required]:checked')?' *':'')));
            const type=get('Type');let control;
            if(['Choice','MultiChoice','Boolean'].includes(type)){control=document.createElement('select');control.className='form-select';control.multiple=type==='MultiChoice';(type==='Boolean'?['Có','Không']:get('Options').split('\n').filter(Boolean)).forEach(value=>control.add(new Option(value,value)));}
            else if(['Multiline','Text'].includes(type)){control=document.createElement('textarea');control.className='form-control';}
            else{control=document.createElement('input');control.className='form-control';control.type={Number:'number',Money:'number',Percentage:'number',Date:'date',DateTime:'datetime-local',Email:'email',Url:'url',File:'file'}[type]||'text';}
            if(['Number','Money','Percentage'].includes(type)){control.type='text';control.inputMode='decimal';control.dataset.reportNumber='';control.dataset.numberPercent=String(type==='Percentage');control.dataset.numberMin=type==='Percentage'?String(Math.max(0,Number(get('Min')||0))):get('Min');control.dataset.numberMax=type==='Percentage'?String(Math.min(100,Number(get('Max')||100))):get('Max');control.dataset.numberPrecision=get('Precision');}control.required=!!row.querySelector('[data-report-name=Required]:checked');if(type!=='File')control.value=get('DefaultValue');control.disabled=get('InputSource')==='Aggregate';label.append(control);const help=document.createElement('small');help.className='text-muted';help.textContent=get('Help');label.append(help);target.append(label);
        });
    }
    function validate(f) {
        const invalid=[...f.querySelectorAll('input,select,textarea')].find(e=>!e.disabled && !e.checkValidity());
        if(!invalid)return true;const pane=invalid.closest('[data-library-pane]');if(pane)tab(f,Number(pane.dataset.libraryPane));invalid.closest('details')?.setAttribute('open','');invalid.reportValidity();return false;
    }
    function showError(f,error) {const box=f.querySelector('[data-library-error]');if(box){box.hidden=false;box.textContent=error.message;}else window.workTools?.status(error.message);}
    async function send(f,preview=false) {
        serialize(f);if(!validate(f))return;
        if(!preview && f.dataset.confirm && !confirm(f.dataset.confirm))return;
        if(f.dataset.busy==='true')return;f.dataset.busy='true';const buttons=[...f.querySelectorAll('button')];buttons.forEach(b=>b.disabled=true);
        try {
            const payload=new FormData(f);for(const [key,value] of payload)if(key.startsWith('Assignees[') && value==='')payload.delete(key);
            const response=await fetch(preview?'/MyWork/PreviewLibrary':f.action,{method:'POST',credentials:'same-origin',body:payload,headers:{'X-Work-Ajax':'1','X-Requested-With':'XMLHttpRequest'}});
            if(response.redirected)throw new Error('Phiên đăng nhập đã hết hạn. Tải lại trang và đăng nhập.');
            if(!response.ok){const text=await response.text();throw new Error(text && !text.trimStart().startsWith('<')?text:'Không thể thực hiện. Kiểm tra quyền hoặc tải lại dữ liệu.');}
            const data=await response.json();
            if(preview){const box=f.querySelector('[data-library-preview]');box.replaceChildren();const heading=document.createElement('p');heading.textContent=`${data.tasks} công việc · ${data.documents} tài liệu`;box.append(heading);for(const item of data.items||[]){const line=document.createElement('p');line.textContent=`${item.title} · ${item.start.replace('T',' ')} → ${item.due?.replace('T',' ')||'Không có hạn'}`;box.append(line);}for(const change of data.changes||[]){const line=document.createElement('p');line.textContent=change;box.append(line);}f.dataset.preview='true';}
            else{f.dataset.dirty='false';f.dispatchEvent(new CustomEvent('work-tools-saved',{bubbles:true,detail:data}));}
        }catch(error){showError(f,error);}finally{delete f.dataset.busy;buttons.forEach(b=>b.disabled=false);}
    }
    document.addEventListener('submit',event=>{const f=event.target.closest('.wm-library-ajax');if(!f)return;event.preventDefault();send(f);});
    document.addEventListener('click',event=>{
        const button=event.target.closest('[data-library-tab],[data-library-next],[data-library-prev],[data-library-add],[data-library-child],[data-library-remove],[data-library-preview-button]');if(!button)return;
        const f=button.closest('form');if(!f)return;
        if(button.hasAttribute('data-library-preview-button')){send(f,true);return;}
        if(button.hasAttribute('data-library-tab')){tab(f,Number(button.dataset.libraryTab));return;}
        if(button.hasAttribute('data-library-next') || button.hasAttribute('data-library-prev')){tab(f,Number(f.dataset.tab||0)+(button.hasAttribute('data-library-next')?1:-1));return;}
        const row=button.closest('[data-library-node]');
        if(button.hasAttribute('data-library-remove')){
            if(!confirm('Xóa nhánh này khỏi bản mẫu đang chỉnh?'))return;const removed=new Set([Number(row.dataset.libraryNode)]);let changed=true;while(changed){changed=false;for(const n of nodes(f))if(removed.has(n.ParentKey) && !removed.has(n.Key)){removed.add(n.Key);changed=true;}}list(f).filter(n=>removed.has(Number(n.dataset.libraryNode))).forEach(n=>n.remove());
        }else{
            const template=document.getElementById('wmLibraryNodeTemplate');if(!template)return;const clone=template.content.firstElementChild.cloneNode(true),key=Math.max(Number(f.dataset.nextNodeKey||0),Math.max(0,...list(f).map(n=>Number(n.dataset.libraryNode)))+1);f.dataset.nextNodeKey=String(key+1);
            clone.dataset.libraryNode=key;const n=JSON.parse(clone.dataset.nodeJson);n.Key=key;n.SourceTaskId=key;clone.dataset.nodeJson=JSON.stringify(n);
            clone.querySelector('[data-library-node-field=ParentKey]').value=row?row.dataset.libraryNode:list(f)[0]?.dataset.libraryNode||1;f.querySelector('[data-library-children]')?.append(clone);
        }
        parents(f);people(f);f.dataset.dirty='true';
    });
    document.addEventListener('change',event=>{
        const f=event.target.closest('#wmLibraryUse,#wmLibraryEditor');if(!f)return;delete f.dataset.preview;
        if(event.target.name==='AsRecurring')f.querySelector('[data-library-cadence]').hidden=f.querySelector('[name=AsRecurring]:checked').value!=='true';
        if(event.target.name==='DestinationWorkspaceId'){f.querySelector('[name=WorkGroupId]').value='';f.querySelectorAll('[name=WorkGroupId] option[data-workspace]').forEach(o=>o.hidden=o.dataset.workspace!==event.target.value);}
        if(event.target.name==='TargetTaskId'){
            const selected=event.target.value,field=f.querySelector('[data-library-target-version]');field.value='';
            fetch('/MyWork/Library?panel=target&targetTaskId='+encodeURIComponent(selected),{credentials:'same-origin',headers:{'X-Work-Tools':'1'}}).then(async r=>{if(!r.ok || r.redirected)throw new Error('Không thể chọn công việc này. Kiểm tra quyền.');return r.json();}).then(data=>{if(event.target.value===selected)field.value=data.rowVersion;}).catch(error=>showError(f,error));
        }
    });
    document.addEventListener('input',event=>{if(event.target.matches('[data-library-node-field=Title]')){event.target.closest('[data-library-node]').querySelector('[data-node-title]').textContent=event.target.value;parents(event.target.closest('form'));}});
    document.addEventListener('change',event=>{const form=event.target.closest('.wm-library-filters');if(form && event.target.tagName==='SELECT')form.requestSubmit();});
    document.addEventListener('work-tools-updated',()=>{document.querySelectorAll('#wmLibraryEditor,#wmLibraryUse').forEach(f=>{parents(f);people(f);window.workReportDesigner?.index(f);f.dataset.dirty='false';});});
})();
