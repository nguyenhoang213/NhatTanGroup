(() => {
    'use strict';
    const paneNames=['info','items','repeat'];let lookupSequence=0,lookupTimer;
    function form(){return document.getElementById('wmRecurringForm');}
    function value(f,name){return new FormData(f).get(name);}
    function setTab(f,name){
        f.dataset.tab=name;f.querySelectorAll('[data-recurring-pane]').forEach(p=>p.hidden=p.dataset.recurringPane!==name);
        f.querySelectorAll('[data-recurring-tab]').forEach(b=>{b.classList.toggle('active',b.dataset.recurringTab===name);b.setAttribute('aria-selected',String(b.dataset.recurringTab===name));});
        const save=document.getElementById('wmToolsSave');save.hidden=false;save.setAttribute('form',f.id);save.textContent=name==='repeat'?'Lưu lịch định kỳ':'Tiếp theo ›';
        document.getElementById('wmToolsModalBody').scrollTop=0;
    }
    function update(f){
        window.workRecurringTitle?.refresh(f);
        const pre=value(f,'CreationMode')==='PreGenerate',freq=value(f,'Frequency'),end=value(f,'EndMode');
        const clock=f.elements.DeadlineUnit.value==='clock';
        f.querySelectorAll('[data-recurring-deadline-clock]').forEach(e=>e.hidden=!clock);
        f.querySelectorAll('[data-recurring-deadline-duration]').forEach(e=>e.hidden=clock);
        if(f.elements.DeadlineTime){
            f.elements.DeadlineTime.disabled=!clock;f.elements.DeadlineTime.required=clock;
            f.elements.DeadlineValue.disabled=clock;
            const note=f.querySelector('[data-recurring-deadline-note]'),time=f.elements.DeadlineTime.value,start=f.elements.StartTime.value;
            if(note)note.textContent=!time?'Chọn giờ hoàn thành của mỗi kỳ.':`Hạn lúc ${time}, ${start && time.slice(0,5)<start.slice(0,5)?'ngày hôm sau':'cùng ngày bắt đầu'} (UTC+7).`;
        }
        for(const [selector,show] of [['[data-recurring-weekly]',freq==='Daily'||freq==='Weekly'],['[data-recurring-monthly]',freq==='Monthly'||freq==='Quarterly'],['[data-recurring-scheduled]',!pre],['[data-recurring-unlimited]',!pre],['[data-recurring-enddate]',end==='date'],['[data-recurring-endcount]',end==='count']])f.querySelectorAll(selector).forEach(e=>e.hidden=!show);
        const weekdays=[...f.querySelectorAll('[name="Weekdays"]')];
        const chosen=weekdays.filter(input=>input.checked);
        weekdays[0]?.setCustomValidity(freq==='Weekly' && !chosen.length?'Chọn ít nhất một thứ trong tuần.':'');
        const dayNote=f.querySelector('[data-recurring-days-note]');
        if(dayNote)dayNote.textContent=freq==='Daily'?'Đang lặp mỗi ngày. Chọn các thứ bên trên để chuyển sang lịch hằng tuần.':`Lặp vào ${chosen.map(input=>input.dataset.dayName).join(', ') || 'các thứ được chọn'}; cách nhau ${value(f,'Interval') || 1} tuần.`;
        if(pre && end==='none'){f.querySelector('[name=EndMode][value=count]').checked=true;update(f);return;}
        f.elements.EndDate.required=end==='date';f.elements.MaxOccurrences.required=end==='count';
        const dest=f.elements.WorkspaceId.value,group=f.elements.WorkGroupId;
        [...group.options].forEach(o=>{if(o.value)o.hidden=o.dataset.workspaceId!==dest;});if(group.selectedOptions[0]?.hidden)group.value='';
    }
    function tree(f){
        const target=f.querySelector('[data-recurring-tree]');target.replaceChildren();const nodes=f.__nodes,root=nodes.find(n=>n.ParentKey==null);
        const people=[...f.elements.AssigneeEmployeeId.options].filter(o=>o.value);
        function walk(parent,depth){for(const node of nodes.filter(n=>n.ParentKey===parent)){
            const row=document.createElement('div');row.className='wm-recurring-node';row.dataset.key=node.Key;row.style.setProperty('--depth',depth);
            const title=document.createElement('input');title.className='form-control';title.value=node.Title||'';title.placeholder='Tên công việc con';title.maxLength=250;title.required=true;title.dataset.node='Title';title.setAttribute('aria-label','Tên công việc con');
            const person=document.createElement('select');person.className='form-select';person.dataset.node='AssigneeId';person.dataset.recurringPerson='';person.setAttribute('aria-label','Người phụ trách công việc con');people.forEach(o=>person.add(new Option(o.text,o.value,false,Number(o.value)===node.AssigneeId)));
            const due=document.createElement('input');due.type='number';due.min=0;due.max=8760;due.step='any';due.className='form-control';due.value=node.DueOffsetMinutes==null?'':Math.floor(node.DueOffsetMinutes/60*1e6)/1e6;due.placeholder='Hạn (giờ)';due.dataset.node='DueOffsetMinutes';due.title='Thời hạn theo giờ kể từ lúc bắt đầu kỳ';due.setAttribute('aria-label','Thời hạn công việc con theo giờ');
            const weight=document.createElement('input');weight.type='number';weight.min='0.01';weight.max=100000;weight.step='0.01';weight.value=node.Weight||1;weight.className='form-control';weight.dataset.node='Weight';weight.setAttribute('aria-label','Trọng số');
            const method=document.createElement('select');method.className='form-select';method.dataset.node='ProgressMethod';method.setAttribute('aria-label','Phương thức tiến độ công việc con');['Thủ công','Theo công việc con','Theo trọng số','Theo checklist'].forEach((name,i)=>method.add(new Option(name,i,false,Number(node.ProgressMethod||0)===i)));
            const more=document.createElement('button');more.type='button';more.className='btn btn-light';more.dataset.recurringChild=node.Key;more.textContent='+';more.setAttribute('aria-label','Thêm cấp con');more.disabled=depth>=6;
            const remove=document.createElement('button');remove.type='button';remove.className='btn btn-light';remove.dataset.recurringRemove=node.Key;remove.innerHTML='<i class="bi bi-trash"></i>';remove.setAttribute('aria-label','Xóa công việc con');
            const edit=document.createElement('button');edit.type='button';edit.className='btn btn-light btn-sm';edit.dataset.recurringEdit=node.Key;edit.textContent='Chi tiết';edit.setAttribute('aria-label','Chỉnh sửa công việc con '+node.Title);
            row.append(title,person,due,weight,method,edit,more,remove);target.append(row);walk(node.Key,depth+1);
        }}
        walk(root.Key,0);
        window.workPeoplePicker?.mount(target);
    }
    function sync(f){f.elements.NodesJson.value=JSON.stringify(f.__nodes);}
    function dirty(f){f.dataset.dirty='true';}
    function initialize(){document.querySelectorAll('#wmToolsModal .wm-recurring-manager [data-bs-toggle=dropdown]').forEach(button=>bootstrap.Dropdown.getOrCreateInstance(button,{popperConfig:{strategy:'fixed'}}));const f=form();if(!f||f.dataset.recurringInitialized)return;f.dataset.recurringInitialized='true';try{f.__nodes=JSON.parse(f.elements.NodesJson.value||'[]');}catch{f.__nodes=[];}
        if(!f.__nodes.length)f.__nodes=[{Key:1,ParentKey:null}];tree(f);update(f);setTab(f,'info');}
    document.addEventListener('work-tools-updated',initialize);initialize();
    document.addEventListener('change',event=>{const f=event.target.closest('#wmRecurringForm');if(!f)return;
        if(event.target.name==='Weekdays' && f.elements.Frequency.value==='Daily'){f.elements.Frequency.value='Weekly';f.elements.Interval.value='1';}
        if(event.target.name==='Frequency' && f.elements.Frequency.value==='Daily')f.querySelectorAll('[name="Weekdays"]').forEach(input=>input.checked=false);
        const node=event.target.closest('[data-node]');if(node){const record=f.__nodes.find(n=>n.Key===Number(node.closest('[data-key]').dataset.key));const key=node.dataset.node;record[key]=key==='Title'?node.value:node.value===''?null:key==='DueOffsetMinutes'?Math.ceil(Number(node.value)*60):Number(node.value);sync(f);}update(f);dirty(f);});
    document.addEventListener('click',async event=>{
        const f=form();if(!f)return;
        const days=event.target.closest('[data-recurring-days]');if(days){f.elements.Frequency.value='Weekly';f.elements.Interval.value='1';f.querySelectorAll('[name="Weekdays"]').forEach(input=>input.checked=days.dataset.recurringDays==='all'||Number(input.value)>=0&&Number(input.value)<=4);update(f);dirty(f);return;}
        const tab=event.target.closest('[data-recurring-tab]');if(tab){setTab(f,tab.dataset.recurringTab);return;}
        const add=event.target.closest('[data-recurring-add],[data-recurring-child],[data-recurring-edit]');if(add){
            const editing=add.hasAttribute('data-recurring-edit'),existing=editing?f.__nodes.find(n=>n.Key===Number(add.dataset.recurringEdit)):null;
            if(!editing && f.__nodes.length>=100){window.workTools.status('Tối đa 100 công việc trong một cây.');return;}
            const parent=existing?existing.ParentKey:add.dataset.recurringChild?Number(add.dataset.recurringChild):f.__nodes.find(n=>n.ParentKey==null).Key;
            let ancestor=f.__nodes.find(n=>n.Key===parent),depth=1;
            while(ancestor?.ParentKey!=null){ancestor=f.__nodes.find(n=>n.Key===ancestor.ParentKey);if(++depth>=8 && !editing){window.workTools.status('Cây công việc tối đa 8 cấp.');return;}}
            const people=f.elements.AssigneeEmployeeId;
            const draft=await window.workChildDraft.open({trigger:add,mode:'recurring',parentTitle:parent===f.__nodes.find(n=>n.ParentKey==null).Key?f.elements.Name.value:f.__nodes.find(n=>n.Key===parent).Title,priority:Number(f.elements.Priority.value),
                people:[...people.options].filter(o=>o.value&&!o.disabled).map(o=>({id:o.value,name:o.text})),peopleUrl:f.dataset.peopleUrl,workspaceId:f.elements.WorkspaceId.value,privacy:{Public:1,Restricted:2,Private:3}[f.elements.Privacy.value],reportTemplate:f.querySelector('.wm-report-field-template'),
                draft:existing?{title:existing.Title,description:existing.Description,assigneeId:existing.AssigneeId,priority:existing.Priority,progressMethod:existing.ProgressMethod,weight:existing.Weight,privacy:existing.Privacy,dueOffsetMinutes:existing.DueOffsetMinutes,reviewerId:existing.ReviewerId,collaborators:existing.Collaborators,followers:existing.Followers,rules:existing.Rules,checklists:existing.Checklists,reportFields:existing.ReportSchemaJson?JSON.parse(existing.ReportSchemaJson):[]}:null});
            if(!draft || !f.isConnected)return;
            if(![...people.options].some(o=>o.value===String(draft.assigneeId)))people.add(new Option(draft.assigneeLabel,draft.assigneeId));
            for(const name of ['AssigneeEmployeeId','ReviewerEmployeeId','Followers'])for(const person of draft.people)if(![...f.elements[name].options].some(o=>o.value===String(person.id)))f.elements[name].add(new Option(person.name,person.id));
            const key=existing?.Key??Math.max(...f.__nodes.map(n=>n.Key))+1;
            const node={...(existing||{}),Key:key,ParentKey:parent,Title:draft.title,Description:draft.description,AssigneeId:draft.assigneeId,DueOffsetMinutes:draft.dueOffsetMinutes,Weight:draft.weight,Priority:draft.priority,ProgressMethod:draft.progressMethod,Privacy:draft.privacy,ReviewerId:draft.reviewerId,Collaborators:draft.collaborators,Followers:draft.followers,Rules:{...(existing?.Rules||{}),...draft.rules},Checklists:draft.checklists};
            if(draft.reportFields!==null){node.ReportSchemaJson=draft.reportFields.length?JSON.stringify(draft.reportFields):null;node.HasOwnReportForm=draft.reportFields.length>0;}
            if(existing)Object.assign(existing,node);else f.__nodes.push(node);sync(f);tree(f);dirty(f);
            f.querySelector(`[data-key="${key}"] [data-node="Title"]`)?.focus();return;
        }
        const remove=event.target.closest('[data-recurring-remove]');if(remove){const ids=new Set([Number(remove.dataset.recurringRemove)]);let size;do{size=ids.size;f.__nodes.filter(n=>ids.has(n.ParentKey)).forEach(n=>ids.add(n.Key));}while(size!==ids.size);if(ids.size>1&&!confirm('Xóa công việc này và các cấp con trong cấu hình?'))return;f.__nodes=f.__nodes.filter(n=>!ids.has(n.Key));sync(f);tree(f);dirty(f);return;}
        if(event.target.closest('[data-recurring-preview]'))send(f,true);
    });
    function validate(f){
        const invalid=[...f.elements].find(e=>e.willValidate&&!e.checkValidity());if(!invalid)return true;
        const pane=invalid.closest('[data-recurring-pane]');if(pane)setTab(f,pane.dataset.recurringPane);invalid.reportValidity();return false;
    }
    async function post(url,payload){const response=await fetch(url,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});if(!response.ok||response.redirected){const text=await response.text();throw new Error(response.status===409?'Lịch đã thay đổi. Nội dung đang nhập được giữ lại; tải lại trước khi lưu.':text&&!text.trimStart().startsWith('<')?text:'Không thể xử lý lịch. Kiểm tra quyền, nhân sự và dữ liệu đã nhập.');}return response.json();}
    async function send(f,preview){
        if(f.dataset.sending||!validate(f))return;sync(f);f.dataset.sending='true';const error=f.querySelector('.wm-repeat-error'),save=document.getElementById('wmToolsSave');save.disabled=true;error.textContent='';
        try{const payload=new FormData(f);if(preview||value(f,'CreationMode')==='PreGenerate'){
            const data=await post(f.dataset.previewUrl,payload),output=f.querySelector('.wm-recurring-preview');output.textContent=(data.finite?'':'Xem trước tối đa 10 kỳ: ')+data.periods+' kỳ · '+data.tasks+' công việc (gồm công việc con). '+(data.titles||data.dates).join(' / ');
            if(preview)return;if(!confirm('Tạo trước '+data.periods+' kỳ, tổng '+data.tasks+' công việc?'))return;payload.set('ConfirmBulk','true');payload.set('ConfirmedPeriods',data.periods);payload.set('ConfirmedTasks',data.tasks);
        }
        await post(f.action,payload);f.dataset.dirty='false';f.dispatchEvent(new CustomEvent('work-tools-saved',{bubbles:true}));
        }catch(reason){error.textContent=reason.message;}finally{delete f.dataset.sending;save.disabled=false;}
    }
    document.addEventListener('submit',event=>{const f=event.target.closest('#wmRecurringForm');if(!f)return;event.preventDefault();if(f.dataset.tab!=='repeat'){setTab(f,paneNames[paneNames.indexOf(f.dataset.tab)+1]);return;}send(f,false);});
    document.addEventListener('input',event=>{
        const input=event.target.closest('[data-recurring-people]');if(!input)return;clearTimeout(lookupTimer);const sequence=++lookupSequence;
        lookupTimer=setTimeout(async()=>{const f=input.form,destination=f.elements.WorkspaceId.value;try{const url=new URL(f.dataset.peopleUrl,location.origin);url.searchParams.set('q',input.value);if(destination)url.searchParams.set('workspaceId',destination);const response=await fetch(url,{credentials:'same-origin'});if(!response.ok)return;const people=await response.json();if(sequence!==lookupSequence||!f.isConnected||f.elements.WorkspaceId.value!==destination)return;
            f.querySelectorAll('[data-recurring-person]').forEach(select=>{const selected=new Set([...select.selectedOptions].map(o=>o.value));people.forEach(p=>{if(![...select.options].some(o=>o.value===String(p.id)))select.add(new Option(p.name+' · '+p.code,p.id,false,selected.has(String(p.id))));});});
        }catch{/* Preserve the entered selection. */}},250);
    });
})();
