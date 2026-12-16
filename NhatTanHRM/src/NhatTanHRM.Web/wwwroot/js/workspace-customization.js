(() => {
    const options=document.getElementById('wmTableOptions');
    if(!options)return;
    const ids=['title','assignee','creator','due','priority','progress','status','source','actions'];
    const page=document.querySelector('.wm-page');
    const editor=options.querySelector('.wm-column-editor');
    const message=options.querySelector('.wm-preference-message');
    const token=document.querySelector('#wmKanbanToken input')?.value;
    function read(){if(!editor)return JSON.parse(options.dataset.columns);return [...editor.children].map(row=>({id:row.dataset.columnOption,width:Number(row.querySelector('input[type=number]').value),visible:row.querySelector('input[type=checkbox]').checked}));}
    function apply(){
        const columns=read().map(c=>({...c,visible:c.visible && !(c.id==='source' && (page.dataset.space==='shared' || page.dataset.groupBy==='source'))}));
        const ordered=[columns.find(c=>c.id==='title'),...columns.filter(c=>!['title','actions'].includes(c.id)),columns.find(c=>c.id==='actions')];
        const visible=ordered.filter(c=>c.visible);
        const width=c=>Math.max(c.id==='title'?320:40,Math.min(600,c.width||100));
        page.style.setProperty('--wm-columns',visible.map(c=>c.id==='title'?`minmax(${width(c)}px,1fr)`:`${width(c)}px`).join(' '));
        page.style.setProperty('--wm-table-min',`${visible.reduce((sum,c)=>sum+width(c),0)}px`);
        for(const row of page.querySelectorAll('.wm-list-head,.wm-task-row')){
            const cells=[...row.children].filter(cell=>!cell.classList.contains('wm-mobile-status-text'));
            cells.forEach((cell,i)=>{if(!cell.dataset.column)cell.dataset.column=ids[i];});
            for(const c of ordered){const cell=cells.find(cell=>cell.dataset.column===c.id);if(cell){cell.hidden=!c.visible;row.append(cell);}}
        }
    }
    apply();
    document.addEventListener('work-list-refreshed',apply);
    // AJAX replacements dispatch work-list-refreshed; no observer/listener per row.
    options.addEventListener('click',async event=>{
        const row=event.target.closest('[data-column-option]');
        if(row && event.target.closest('.wm-column-up') && row.previousElementSibling && row.dataset.columnOption!=='title' && row.previousElementSibling.dataset.columnOption!=='title')editor.insertBefore(row,row.previousElementSibling);
        if(row && event.target.closest('.wm-column-down') && row.nextElementSibling && row.dataset.columnOption!=='actions' && row.nextElementSibling.dataset.columnOption!=='actions')editor.insertBefore(row.nextElementSibling,row);
        if(!event.target.closest('.wm-save-columns'))return;
        const button=event.target.closest('button');button.disabled=true;
        try{
            const data=new FormData();data.set('__RequestVerificationToken',token);data.set('tab',options.dataset.tab);data.set('view',options.dataset.view);data.set('columnsJson',JSON.stringify(read()));data.set('rowVersion',options.dataset.version);
            if(options.dataset.workspaceId)data.set('workspaceId',options.dataset.workspaceId);
            const filters={};for(const [key,value] of new FormData(document.querySelector('.wm-toolbar')))if(['groupBy','keyword','status','priority','groupId','workGroupId','sourceWorkspaceId','sort','assignee','creator','due','fromDate','toDate','datePreset','labelId','customStatusId','fieldId','fieldValue','kanbanGroup','calendarBasis','noDeadline'].includes(key))filters[key]=String(value);
            data.set('filterJson',JSON.stringify(filters));
            const response=await fetch(options.dataset.saveUrl,{method:'POST',body:data,credentials:'same-origin'});
            if(!response.ok)throw new Error(response.status===409?'Cấu hình đã thay đổi ở phiên khác, hãy tải lại.':'Không thể lưu cấu hình. Kiểm tra quyền và giá trị cột.');
            options.dataset.version=(await response.json()).rowVersion;
            options.dataset.columns=JSON.stringify(read());
            options.dataset.filters=JSON.stringify(filters);
            for(const tab of document.querySelectorAll('.ws-tab'))if(tab.dataset.workspaceId===options.dataset.workspaceId)tab.dataset.version=options.dataset.version;
            apply();message.textContent='Đã lưu tùy chỉnh của bạn.';
        }catch(error){message.textContent=error.message;}finally{button.disabled=false;}
    });
    // Source-group moves keep task IDs and personal classification unchanged.
    if(page.dataset.canMove!=='true' && page.dataset.canMovePersonal!=='true')return;
    const personal=page.dataset.canMovePersonal==='true';
    const groupSelector=personal?'[data-personal-group]:not([data-display-group^="source:"]):not([data-display-group^="status:"]):not([data-display-group^="priority:"])':'[data-source-group]';
    let dragged;
    page.addEventListener('dragstart',event=>{const row=event.target.closest('[data-task-row]');if(row){dragged=row;event.dataTransfer.setData('text/plain',row.dataset.taskRow);}});
    page.addEventListener('dragover',event=>{if(dragged && event.target.closest(groupSelector))event.preventDefault();});
    page.addEventListener('drop',async event=>{
        const group=event.target.closest(groupSelector);if(!dragged||!group)return;event.preventDefault();const row=dragged;dragged=null;
        const data=new FormData();data.set('__RequestVerificationToken',token);data.set('workspaceId',options.dataset.workspaceId);data.set('taskId',row.dataset.taskRow);data.set('groupId',personal?group.dataset.personalGroup:group.dataset.sourceGroup);data.set('rowVersion',page.dataset.workspaceVersion);data.set('taskVersion',row.dataset.version);
        try{const response=await fetch(personal?page.dataset.personalMoveUrl:page.dataset.moveUrl,{method:'POST',body:data,credentials:'same-origin'});if(!response.ok)throw new Error('Không thể chuyển nhóm. Kiểm tra quyền, công việc con hoặc tải lại dữ liệu.');await window.refreshWorkList();}catch(error){message.textContent=error.message;options.open=true;}
    });
    page.addEventListener('dragend',()=>{dragged=null;});
})();
