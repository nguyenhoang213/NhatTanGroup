(() => {
    'use strict';
    if (window.workChildDraft) return;
    async function open(options) {
        if (document.querySelector('.wm-child-draft-dialog[open]')) return null;
        const dialog = document.createElement('dialog');
        dialog.className = 'wm-child-draft-dialog';
        dialog.setAttribute('aria-labelledby', 'wmChildDraftTitle');
        dialog.innerHTML = `<form novalidate>
            <header class="wm-child-draft-header"><h2 id="wmChildDraftTitle">Thêm công việc con</h2><button type="button" class="btn btn-light btn-sm" data-child-cancel aria-label="Đóng">×</button></header>
            <nav class="wm-child-tabs" aria-label="Thiết lập công việc con"><button type="button" data-child-tab="general" class="active">Thông tin chung</button><button type="button" data-child-tab="items">Hạng mục thực hiện</button><button type="button" data-child-tab="reports">Báo cáo</button><button type="button" data-child-tab="settings">Thiết lập</button></nav>
            <div class="wm-child-draft-body"><p class="text-muted">Công việc cha: <strong data-child-parent></strong></p>
            <section data-child-pane="general"><div class="wm-child-draft-grid">
                <label class="wm-child-wide">Tên công việc *<input name="Title" class="form-control" required maxlength="250" autofocus/></label>
                <label class="wm-child-wide">Tìm người phụ trách<input type="search" class="form-control" data-child-search placeholder="Tìm theo tên, mã nhân viên hoặc cơ sở…"/></label>
                <label class="wm-child-wide">Người phụ trách *<select name="AssigneeId" class="form-select" required data-work-person data-people-source="[data-child-search]" aria-label="Người phụ trách công việc con"><option value="">Chọn người phụ trách của cơ sở</option></select></label>
                <label class="wm-child-wide">Mô tả<textarea name="Description" class="form-control" rows="2" maxlength="10000"></textarea></label>
                <label data-child-date>Ngày giờ bắt đầu<input name="StartAt" type="datetime-local" class="form-control"/></label>
                <label data-child-date>Hạn hoàn thành<input name="DueAt" type="datetime-local" class="form-control"/></label>
                <label data-child-relative>Thời hạn kể từ lúc bắt đầu kỳ<input name="Duration" type="number" min="0" step="any" class="form-control"/></label>
                <label data-child-relative>Đơn vị thời hạn<select name="DurationUnit" class="form-select"><option value="hours">Giờ</option><option value="days">Ngày</option><option value="minutes">Phút</option></select></label>
                <label>Ưu tiên<select name="Priority" class="form-select"></select></label>
                <label>Phạm vi hiển thị<select name="Privacy" class="form-select"><option value="1">Công khai trong không gian</option><option value="2">Giới hạn</option><option value="3">Riêng tư</option></select></label>
                <label>Người phối hợp<select name="Collaborators" multiple data-work-person data-people-source="[data-child-search]" class="form-select"></select></label>
                <label>Người theo dõi<select name="Followers" multiple data-work-person data-people-source="[data-child-search]" class="form-select"></select></label>
            </div></section>
            <section data-child-pane="items" hidden><label class="d-block">Checklist<textarea name="ChecklistText" class="form-control mt-2" rows="5" placeholder="Mỗi dòng là một hạng mục checklist"></textarea></label><label class="d-block mt-3" data-child-files>Tài liệu hướng dẫn<input name="ChildFiles" type="file" multiple class="form-control mt-2" accept=".pdf,.doc,.docx,.xls,.xlsx,.ppt,.pptx,.jpg,.jpeg,.png,.txt"/></label><p class="small text-muted mt-2" data-child-file-note></p></section>
            <section data-child-pane="reports" hidden><p class="small text-muted">Thiết kế biểu mẫu riêng cho công việc con; mẫu riêng được ưu tiên khi công việc cha áp dụng mẫu chung.</p><label class="d-block mb-3"><input name="ReportRequired" type="checkbox"/> Bắt buộc nộp báo cáo trước khi hoàn thành</label><div data-child-reports></div></section>
            <section data-child-pane="settings" hidden><div class="wm-child-draft-grid">
                <label>Phương thức tính tiến độ<select name="ProgressMethod" class="form-select"></select></label>
                <label>Trọng số<input name="Weight" type="number" min="0.01" max="100000" step="0.01" value="1" class="form-control" required/></label>
                <label class="wm-child-check"><input name="RequiresReview" type="checkbox"/> Yêu cầu nghiệm thu</label>
                <label>Người nghiệm thu<select name="ReviewerId" data-work-person data-people-source="[data-child-search]" class="form-select"><option value="">Chưa chỉ định</option></select></label>
                <label class="wm-child-check"><input name="Acceptance" type="checkbox"/> Yêu cầu tiếp nhận</label>
                <label class="wm-child-check"><input name="Checklist" type="checkbox" checked/> Hoàn thành toàn bộ checklist</label>
                <label class="wm-child-check"><input name="Notifications" type="checkbox" checked/> Thông báo công việc</label>
                <label class="wm-child-check"><input name="Reminders" type="checkbox" checked/> Nhắc hạn</label>
            </div></section><div class="text-danger small mt-2" data-child-error role="alert"></div></div>
            <footer class="wm-child-draft-footer"><button type="button" class="btn btn-light" data-child-cancel>Hủy</button><button type="submit" class="btn btn-danger">Thêm công việc con</button></footer>
        </form>`;
        const form = dialog.querySelector('form'), fields = form.elements;
        function tab(name){dialog.querySelectorAll('[data-child-pane]').forEach(p=>p.hidden=p.dataset.childPane!==name);dialog.querySelectorAll('[data-child-tab]').forEach(b=>{b.classList.toggle('active',b.dataset.childTab===name);b.setAttribute('aria-selected',String(b.dataset.childTab===name));});dialog.querySelector('.wm-child-draft-body').scrollTop=0;}
        dialog.querySelectorAll('[data-child-tab]').forEach(b=>b.addEventListener('click',()=>tab(b.dataset.childTab)));
        dialog.querySelector('[data-child-parent]').textContent = options.parentTitle || 'Công việc chính';
        fields.Title.value = options.title || '';
        fields.StartAt.value = options.startAt || '';
        fields.DueAt.value = options.dueAt || '';
        ['Thấp', 'Bình thường', 'Cao', 'Khẩn cấp'].forEach((name,i)=>fields.Priority.add(new Option(name,i)));
        ['Thủ công', 'Theo công việc con', 'Theo trọng số', 'Theo checklist'].forEach((name,i)=>fields.ProgressMethod.add(new Option(name,i)));
        fields.Priority.value = String(options.priority ?? 1);
        fields.ProgressMethod.value = '0';
        fields.Privacy.value=String(options.privacy || 3);
        const seen = new Set();
        function addPeople(people) {
            for (const person of people) if (person.id && !seen.has(String(person.id))) {
                fields.AssigneeId.add(new Option(person.name,person.id)); seen.add(String(person.id));
            }
        }
        addPeople(options.people || []);
        fields.AssigneeId.value = options.assigneeId ? String(options.assigneeId) : '';
        for(const name of ['ReviewerId','Collaborators','Followers'])for(const person of options.people||[])if(person.id)fields[name].add(new Option(person.name,person.id));
        const relative = options.mode === 'recurring';
        dialog.querySelector('[data-child-files]').hidden=relative;
        dialog.querySelector('[data-child-file-note]').textContent=relative?'Tài liệu mẫu được quản lý tại công việc chính của lịch định kỳ.':'Tài liệu được đính kèm khi lưu toàn bộ cây công việc.';
        const reportTarget=dialog.querySelector('[data-child-reports]');
        const template=options.reportTemplate;
        let builder;
        if(template){builder=document.createElement('div');builder.className='wm-report-builder';builder.innerHTML='<button type="button" class="btn btn-light btn-sm mb-2" data-child-library>Sử dụng biểu mẫu có sẵn</button><div data-child-library-list class="d-flex flex-wrap gap-2 mb-2"></div><div class="wm-report-field-list"></div><button type="button" data-report-add class="btn btn-outline-danger btn-sm">+ Thêm trường báo cáo</button>';builder.append(template.cloneNode(true));reportTarget.append(builder);
            builder.querySelector('[data-child-library]').addEventListener('click',async event=>{const button=event.currentTarget,list=builder.querySelector('[data-child-library-list]');button.disabled=true;list.textContent='Đang tải…';try{
                const response=await fetch('/MyWork/Library?panel=composer&kind=Report',{headers:{'X-Work-Tools':'1'}});if(!response.ok)throw Error('Không thể tải biểu mẫu trong phạm vi được phép.');const choices=await response.json();list.replaceChildren();
                for(const choice of choices){const b=document.createElement('button');b.type='button';b.className='btn btn-outline-secondary btn-sm';b.textContent=choice.name;b.addEventListener('click',async()=>{b.disabled=true;try{const r=await fetch('/MyWork/Library?panel=composer&id='+encodeURIComponent(choice.id),{headers:{'X-Work-Tools':'1'}});if(!r.ok)throw Error('Biểu mẫu không còn khả dụng.');const upper=o=>Array.isArray(o)?o.map(upper):o&&typeof o==='object'?Object.fromEntries(Object.entries(o).map(([k,v])=>[k[0].toUpperCase()+k.slice(1),upper(v)])):o;const data=upper(await r.json());window.workReportDesigner.write(builder,data.Fields||[]);}catch(reason){error.textContent=reason.message;}finally{b.disabled=false;}});list.append(b);}if(!choices.length)list.textContent='Chưa có biểu mẫu được phép sử dụng.';
            }catch(reason){list.textContent=reason.message;}finally{button.disabled=false;}});
        }
        else{reportTarget.textContent='Bạn chưa có quyền thiết kế biểu mẫu báo cáo trong phạm vi này.';fields.ReportRequired.disabled=true;}
        const draft=options.draft;
        if(draft){fields.Title.value=draft.title||'';fields.Description.value=draft.description||'';fields.AssigneeId.value=String(draft.assigneeId||'');fields.Priority.value=String(draft.priority??1);fields.ProgressMethod.value=String(draft.progressMethod??0);fields.Weight.value=String(draft.weight??1);fields.Privacy.value=String(draft.privacy||3);fields.Duration.value=draft.dueOffsetMinutes==null?'':draft.dueOffsetMinutes/60;fields.ChecklistText.value=(draft.checklists||[]).join('\n');fields.RequiresReview.checked=!!draft.rules?.Review;fields.ReviewerId.value=String(draft.reviewerId||'');
            for(const name of ['Acceptance','Checklist','Notifications','Reminders'])fields[name].checked=draft.rules?.[name]??['Checklist','Notifications','Reminders'].includes(name);
            for(const name of ['Collaborators','Followers'])for(const option of fields[name].options)option.selected=(draft[name.toLowerCase()]||[]).includes(Number(option.value));
            if(builder)window.workReportDesigner.write(builder,draft.reportFields||[]);
            fields.ReportRequired.checked=!!draft.rules?.ReportRequired;
            dialog.querySelector('h2').textContent='Chỉnh sửa công việc con';dialog.querySelector('button[type=submit]').textContent='Lưu công việc con';
        }
        dialog.querySelectorAll('[data-child-relative]').forEach(e=>e.hidden=!relative);
        dialog.querySelectorAll('[data-child-date]').forEach(e=>e.hidden=relative);
        let answer = null;
        const error = dialog.querySelector('[data-child-error]');
        const search = dialog.querySelector('[data-child-search]');
        search.dataset.url = options.peopleUrl || '';
        const workspace = document.createElement('input');workspace.type='hidden';workspace.name='WorkspaceId';workspace.value=options.workspaceId || '';form.append(workspace);
        search.closest('label').hidden = true;
        dialog.querySelectorAll('[data-child-cancel]').forEach(button=>button.addEventListener('click',()=>dialog.close()));
        dialog.addEventListener('keydown',event=>{if(event.key==='Escape')event.stopPropagation();});
        form.addEventListener('input',()=>fields.DueAt.setCustomValidity(''));
        form.addEventListener('submit',event=>{
            event.preventDefault(); error.textContent='';
            fields.Title.value=fields.Title.value.trim();
            fields.DueAt.setCustomValidity(!relative && fields.StartAt.value && fields.DueAt.value && fields.DueAt.value<fields.StartAt.value?'Hạn hoàn thành phải bằng hoặc sau thời điểm bắt đầu.':'');
            const factor={days:1440,hours:60,minutes:1}[fields.DurationUnit.value];
            fields.Duration.max=String(525600/factor);
            fields.ReviewerId.required=fields.RequiresReview.checked;
            const invalid=[...fields].find(e=>e.willValidate&&!e.validity.valid);
            if(invalid){tab(invalid.closest('[data-child-pane]')?.dataset.childPane||'general');form.reportValidity();return;}
            const checklists=fields.ChecklistText.value.split('\n').map(s=>s.trim()).filter(Boolean);
            if(checklists.length>100 || checklists.some(s=>s.length>500)){tab('items');error.textContent='Tối đa 100 checklist, mỗi mục 500 ký tự.';return;}
            if(fields.ReportRequired.checked && builder && !builder.querySelector('[data-report-field]')){tab('reports');error.textContent='Thêm biểu mẫu trước khi yêu cầu nộp báo cáo.';return;}
            answer={title:fields.Title.value,assigneeId:Number(fields.AssigneeId.value),assigneeLabel:fields.AssigneeId.selectedOptions[0].textContent,
                description:fields.Description.value.trim(),startAt:fields.StartAt.value,dueAt:fields.DueAt.value,
                dueOffsetMinutes:fields.Duration.value===''?null:Math.ceil(Number(fields.Duration.value)*factor),
                priority:Number(fields.Priority.value),progressMethod:Number(fields.ProgressMethod.value),weight:Number(fields.Weight.value),privacy:Number(fields.Privacy.value),reviewerId:fields.ReviewerId.value?Number(fields.ReviewerId.value):null,
                collaborators:[...fields.Collaborators.selectedOptions].map(o=>Number(o.value)),followers:[...fields.Followers.selectedOptions].map(o=>Number(o.value)),
                rules:Object.fromEntries(['Acceptance','Checklist','Notifications','Reminders'].map(name=>[name,fields[name].checked]).concat([['Review',fields.RequiresReview.checked],['ReportRequired',fields.ReportRequired.disabled?(options.draft?.rules?.ReportRequired??null):fields.ReportRequired.checked]])),
                checklists,reportFields:builder?window.workReportDesigner.read(builder):null,files:[...fields.ChildFiles.files],
                people:[...dialog.querySelectorAll('select[data-work-person] option')].filter(o=>o.value).map(o=>({id:Number(o.value),name:o.textContent}))};
            dialog.close('added');
        });
        (options.trigger?.closest('.modal') || document.body).append(dialog);
        window.workPeoplePicker?.mount(dialog);
        return new Promise(resolve=>{
            dialog.addEventListener('close',()=>{
                dialog.remove();
                if(options.trigger?.isConnected)options.trigger.focus();
                resolve(answer);
            },{once:true});
            dialog.showModal();
        });
    }
    window.workChildDraft={open};
})();
