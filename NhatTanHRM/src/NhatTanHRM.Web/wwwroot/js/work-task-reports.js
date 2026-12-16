(() => {
    'use strict';
    if(window.workReportDesigner)return;
    function presentation(row){
        const type=row.querySelector('[data-report-name=Type]')?.value;
        const aggregate=row.querySelector('[data-report-name=InputSource]')?.value==='Aggregate';
        const numeric=['Number','Money','Percentage'].includes(type);
        const operation=row.querySelector('[data-report-name=Aggregate]')?.value;
        const scope=row.querySelector('[data-report-name=SourceScope]')?.value;
        const visible={numeric,choices:['Choice','MultiChoice'].includes(type),text:['Text','Multiline','Email','Url'].includes(type),aggregate,manual:!aggregate,weighted:aggregate&&operation==='WeightedAverage',selected:aggregate&&scope==='Selected'};
        row.querySelectorAll('[data-report-show]').forEach(section=>section.hidden=!visible[section.dataset.reportShow]);
    }
    document.addEventListener('click',event=>{const link=event.target.closest('.wm-detail-tabs a,.wm-report-config-open');if(!link || link.closest('#wmDetailPanel'))return;const detail=link.closest('.wm-detail');if(!detail)return;const target=link.getAttribute('href');if(![...detail.querySelectorAll('.wm-detail-section')].some(e=>'#'+e.id===target))return;event.preventDefault();for(const section of detail.querySelectorAll('.wm-detail-section'))section.hidden='#'+section.id!==target;for(const tab of detail.querySelectorAll('.wm-detail-tabs a'))tab.classList.toggle('active',tab.getAttribute('href')===target);});
    function index(form){form.querySelectorAll('.wm-report-field-list>[data-report-field]').forEach((row,i)=>{
        row.draggable=true;presentation(row);
        const display=row.querySelector('[data-report-key-display]');if(display)display.value=row.querySelector('[data-report-name=Key]').value;
        const title=row.querySelector('[data-report-title]');if(title)title.textContent=row.querySelector('[data-report-name=Name]')?.value||'Trường báo cáo';
        row.querySelectorAll('[data-report-name]').forEach(input=>{input.name=`Fields[${i}].${input.dataset.reportName}`;if(input.dataset.reportName==='Order')input.value=i;});
        row.querySelectorAll('[data-report-source-key]').forEach(e=>e.remove());
        row.querySelector('[data-report-node-keys]')?.value.split(',').map(s=>s.trim()).filter(Boolean).forEach(value=>{const e=document.createElement('input');e.type='hidden';e.name=`Fields[${i}].SourceNodeKeys`;e.value=value;e.dataset.reportSourceKey='';row.append(e);});
        row.querySelector('[data-report-mapped-task-ids]')?.value.split(',').filter(Boolean).forEach(value=>{const e=document.createElement('input');e.type='hidden';e.name=`Fields[${i}].SourceTaskIds`;e.value=value;e.dataset.reportSourceKey='';row.append(e);});
    });form.dataset.dirty='true';}
    const enums={Type:['','Text','Number','Money','Percentage','Date','Choice','File','Multiline','Boolean','MultiChoice','DateTime','Email','Url'],Aggregate:['None','Sum','Average','Maximum','Minimum','Count','WeightedAverage'],InputSource:['Manual','Aggregate'],SourceScope:['Children','Leaves','Selected'],SourceCondition:['Submitted','Accepted']};
    function read(builder){return [...builder.querySelectorAll('.wm-report-field-list>[data-report-field]')].map((row,i)=>{
        const field={};for(const e of row.querySelectorAll('[data-report-name]')){const key=e.dataset.reportName;if(e.type==='hidden' && key in field)continue;field[key]=e.type==='checkbox'?e.checked:enums[key]?enums[key].indexOf(e.value):e.type==='number'?(e.value===''?null:Number(e.value)):e.value;}
        for(const key of ['IndicatorCode','Description','Help','DefaultValue','SourceCode','SourceWeightCode','Unit','Options'])if(field[key]==='')field[key]=null;
        field.Order=i;field.SourceNodeKeys=(row.querySelector('[data-report-node-keys]')?.value||'').split(',').filter(Boolean).map(Number);field.SourceTaskIds=(row.querySelector('[data-report-mapped-task-ids]')?.value||'').split(',').filter(Boolean).map(Number);return field;
    });}
    function write(builder,fields){const list=builder.querySelector('.wm-report-field-list');list.replaceChildren();for(const field of fields){const row=builder.querySelector('.wm-report-field-template').content.firstElementChild.cloneNode(true);
        for(const e of row.querySelectorAll('[data-report-name]')){const key=e.dataset.reportName;if(e.type==='checkbox')e.checked=!!field[key];else if(e.type!=='hidden'||!['Required','UseTaskWeights','RequireAllSources'].includes(key))e.value=enums[key]?(enums[key][field[key]]??field[key]??enums[key][0]):field[key]??'';}
        row.querySelector('[data-report-node-keys]').value=(field.SourceNodeKeys||[]).join(',');if(field.SourceTaskIds?.length){let ids=row.querySelector('[data-report-mapped-task-ids]');if(!ids){ids=document.createElement('input');ids.type='hidden';ids.dataset.reportMappedTaskIds='';row.append(ids);}ids.value=field.SourceTaskIds.join(',');}list.append(row);
    }index(builder);}
    window.workReportDesigner={index,presentation,read,write};
    document.addEventListener('change',event=>{
        const row=event.target.closest('[data-report-field]');if(!row)return;
        if(event.target.matches('[data-report-name=InputSource]') && event.target.value==='Aggregate'){
            const operation=row.querySelector('[data-report-name=Aggregate]');if(operation.value==='None')operation.value=['Number','Money','Percentage'].includes(row.querySelector('[data-report-name=Type]').value)?'Sum':'Count';
        }
        presentation(row);
    });
    const refreshPresentation=()=>document.querySelectorAll('.wm-report-field-list>[data-report-field]').forEach(presentation);
    refreshPresentation();new MutationObserver(refreshPresentation).observe(document.documentElement,{childList:true,subtree:true});
    document.addEventListener('submit',event=>{event.target.querySelectorAll('[data-report-multi]').forEach(select=>{const hidden=event.target.querySelector('[data-report-multi-value="'+CSS.escape(select.id)+'"]');if(hidden)hidden.value=[...select.selectedOptions].map(o=>o.value).join('\n');});event.target.querySelectorAll('.wm-report-builder').forEach(index);if(event.target.matches('.wm-report-builder'))index(event.target);});
    document.addEventListener('click',event=>{
        const button=event.target.closest('[data-report-add],[data-report-remove],[data-report-up],[data-report-down],[data-report-duplicate]');if(!button)return;
        const form=button.closest('.wm-report-builder');if(!form)return;
        const list=form.querySelector('.wm-report-field-list'),row=button.closest('[data-report-field]');
        if(button.hasAttribute('data-report-add')){
            if(list.children.length>=30){alert('Biểu mẫu tối đa 30 trường.');return;}
            const fragment=form.querySelector('.wm-report-field-template').content.cloneNode(true);
            fragment.querySelector('[data-report-name="Key"]').value='f'+crypto.randomUUID().replaceAll('-','');list.append(fragment);
        }else if(button.hasAttribute('data-report-duplicate')){
            if(list.children.length>=30){alert('Biểu mẫu tối đa 30 trường.');return;}
            const clone=row.cloneNode(true);clone.querySelector('[data-report-name=Key]').value='f'+crypto.randomUUID().replaceAll('-','');list.insertBefore(clone,row.nextElementSibling);
        }else if(button.hasAttribute('data-report-remove'))row.remove();
        else if(button.hasAttribute('data-report-up') && row.previousElementSibling)list.insertBefore(row,row.previousElementSibling);
        else if(button.hasAttribute('data-report-down') && row.nextElementSibling)list.insertBefore(row.nextElementSibling,row);
        index(form);
    });
    document.addEventListener('change',event=>{if(!event.target.matches('.wm-report-builder [data-report-name="Type"]'))return;const row=event.target.closest('[data-report-field]'),op=row.querySelector('[data-report-name="Aggregate"]');if(!['Number','Money','Percentage'].includes(event.target.value) && !['None','Count'].includes(op.value))op.value=row.querySelector('[data-report-name=InputSource]')?.value==='Aggregate'?'Count':'None';presentation(row);});
    let dragged;
    document.addEventListener('dragstart',event=>{const row=event.target.closest('[data-report-field]');if(!row || event.target.closest('input,textarea,select,button'))return;dragged=row;event.dataTransfer.effectAllowed='move';});
    document.addEventListener('dragover',event=>{const row=event.target.closest('[data-report-field]');if(dragged && row?.parentElement===dragged.parentElement)event.preventDefault();});
    document.addEventListener('drop',event=>{const row=event.target.closest('[data-report-field]');if(!dragged || row?.parentElement!==dragged.parentElement)return;event.preventDefault();row.parentElement.insertBefore(dragged,row);index(row.closest('.wm-report-builder'));dragged=null;});
    document.addEventListener('dragend',()=>dragged=null);
    document.addEventListener('input',event=>{if(event.target.matches('[data-report-name=Name]')){const title=event.target.closest('[data-report-field]').querySelector('[data-report-title]');if(title)title.textContent=event.target.value||'Trường báo cáo';}});
    document.addEventListener('work-tools-updated',()=>document.querySelectorAll('.wm-report-builder').forEach(index));
    function openRequestedSection(){if(!location.hash)return;[...document.querySelectorAll('.wm-detail-tabs a,.wm-report-config-open')].find(link=>!link.closest('#wmDetailPanel') && link.getAttribute('href')===location.hash)?.click();}
    if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',openRequestedSection);else openRequestedSection();
    window.addEventListener('hashchange',openRequestedSection);
})();
