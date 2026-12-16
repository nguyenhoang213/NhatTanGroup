(() => {
    'use strict';
    const root=document.querySelector('.wr-page');if(!root)return;
    let state,charts=[],saveQueue=Promise.resolve(),dragged;
    const $=(s,scope=root)=>scope.querySelector(s), $$=(s,scope=root)=>[...scope.querySelectorAll(s)];
    const number=new Intl.NumberFormat('vi-VN',{maximumFractionDigits:2});
    const subject=document.getElementById('wrSubject'),subjectBody=document.getElementById('wrSubjectBody'),subjectBackdrop=$('.wr-subject-backdrop');
    let subjectRequest,subjectFocus;
    function closeSubject(){
        subjectRequest?.abort();subject.hidden=true;subjectBackdrop.hidden=true;subjectBody.replaceChildren();
        document.body.classList.remove('wr-subject-open');subjectFocus?.focus();
    }
    async function openSubject(target,opener){
        const request=new AbortController();subjectRequest?.abort();subjectRequest=request;
        if(subject.hidden)subjectFocus=opener||document.activeElement;
        subject.hidden=false;subjectBackdrop.hidden=false;subject.setAttribute('aria-busy','true');
        document.body.classList.add('wr-subject-open');
        subjectBody.innerHTML='<div class="wm-detail-loading" role="status">Đang tải công việc…</div>';subject.focus();
        try{
            const response=await fetch(target,{signal:request.signal,cache:'no-store',credentials:'same-origin'});
            if(!response.ok || response.redirected)throw new Error(response.status===404?'Không có đối tượng trong phạm vi báo cáo đang chọn.':'Không thể tải báo cáo đối tượng. Kiểm tra quyền hoặc tải lại trang.');
            const html=await response.text();if(subjectRequest!==request)return;
            subjectBody.innerHTML=html;subject.scrollTop=0;subjectBody.querySelector('[data-wr-subject-close]')?.focus();
        }catch(e){if(e.name!=='AbortError' && subjectRequest===request){subjectBody.replaceChildren();const message=document.createElement('p');message.className='alert alert-danger';message.setAttribute('role','alert');message.textContent=e.message;const close=document.createElement('button');close.type='button';close.className='btn btn-light';close.dataset.wrSubjectClose='';close.textContent='Đóng';subjectBody.append(message,close);close.focus();}}
        finally{if(subjectRequest===request)subject.removeAttribute('aria-busy');}
    }
    // The task dialog stays above the subject, allowing Back/Close to return to the same list.
    const detailPanel=document.getElementById('wmDetailPanel');
    let subjectDetailFocus;
    if(detailPanel && subject)new MutationObserver(()=>{if(!subject.hidden){const active=!detailPanel.hidden;if(active)subjectDetailFocus=document.activeElement;subject.toggleAttribute('inert',active);subject.setAttribute('aria-modal',String(!active));if(!active && subjectDetailFocus?.isConnected)subjectDetailFocus.focus();}}).observe(detailPanel,{attributes:true,attributeFilter:['hidden']});
    document.addEventListener('keydown',event=>{
        if(!subject || subject.hidden || detailPanel && !detailPanel.hidden)return;
        if(event.key==='Escape'){event.preventDefault();event.stopImmediatePropagation();closeSubject();return;}
        if(event.key!=='Tab')return;
        const items=[...subject.querySelectorAll('a[href],button:not(:disabled),select:not(:disabled),summary,[tabindex="0"]')].filter(e=>e.getClientRects().length);
        const first=items[0],last=items.at(-1);
        if(!first){event.preventDefault();subject.focus();return;}
        if(event.shiftKey && (document.activeElement===first || document.activeElement===subject)){event.preventDefault();last.focus();}
        else if(!event.shiftKey && (document.activeElement===last || document.activeElement===subject)){event.preventDefault();first.focus();}
    },true);
    root.addEventListener('change',event=>{
        if(!event.target.matches('[data-wr-subject-status],[data-wr-subject-group]'))return;
        const target=new URL($('.wr-subject-content').dataset.subjectUrl,location.origin);
        const field=event.target.matches('[data-wr-subject-group]')?'groupBy':'status';
        // Query keys may originate in C# or JS; remove them without relying on casing.
        for(const key of [...target.searchParams.keys()])if([field.toLowerCase(),'page'].includes(key.toLowerCase()))target.searchParams.delete(key);
        if(event.target.value)target.searchParams.set(field,event.target.value);target.searchParams.set('page','1');openSubject(target);
    });
    root.addEventListener('keydown',event=>{
        const row=event.target.closest('[data-wr-subject-row]');
        if(!row?.dataset.wrSubjectRow || event.target!==row || !['Enter',' '].includes(event.key))return;
        event.preventDefault();openSubject(row.dataset.wrSubjectRow,row);
    });
    function error(message){let box=$('.wr-error');if(!box){box=document.createElement('div');box.className='alert alert-danger wr-error';box.setAttribute('role','alert');root.prepend(box);}box.textContent=message;}
    function url(patch={},action='Index'){
        const next={...state.filter,...patch},target=new URL('/WorkReports/'+action,location.origin);
        for(const [key,value] of Object.entries(next)){if(value==null || value==='')continue;if(Array.isArray(value))value.forEach(v=>target.searchParams.append(key,String(v)));else target.searchParams.set(key,String(value));}return target;
    }
    async function navigate(target){
        root.setAttribute('aria-busy','true');$$('[data-bs-toggle="popover"]').forEach(e=>bootstrap.Popover.getInstance(e)?.dispose());
        try{await window.refreshWorkList(target,true);$('.wr-error')?.remove();}catch(e){if(e.name!=='AbortError')error(e.message);}finally{root.removeAttribute('aria-busy');}
    }
    function save(layout){
        const snapshot=structuredClone(layout);
        const task=saveQueue.catch(()=>{}).then(async()=>{
            const data=new FormData();data.set('Configuration',JSON.stringify(snapshot));data.set('RowVersion',state.preferenceVersion||'');data.set('Mode',state.filter.mode);if(state.filter.mode==='workspace')data.set('WorkspaceId',state.filter.workspaceId);
            data.set('__RequestVerificationToken',$('#wmKanbanToken input').value);
            const response=await fetch(root.dataset.saveUrl,{method:'POST',body:data,cache:'no-store',credentials:'same-origin'});
            if(!response.ok || response.redirected)throw new Error(response.status===409?'Cấu hình đã thay đổi ở phiên hoặc trang khác. Làm mới trước khi lưu tiếp.':'Không lưu được cấu hình báo cáo. Kiểm tra quyền hoặc phiên đăng nhập.');
            state.preferenceVersion=(await response.json()).rowVersion;state.layout=snapshot;
        });saveQueue=task;return task;
    }
    function chartClick(chart,index,dataset=0){
        const href=chart.seriesLinks?.[dataset]?.[index]||chart.links?.[index];if(!href)return;
        const target=new URL(href,location.origin),metric=chart.series[dataset]?.metric;
        if(metric && metric!=='all')target.searchParams.set('metric',metric);
        if(['employee','workspace','branch','department','group'].includes(target.searchParams.get('drillDimension'))){target.pathname='/WorkReports/Subject';openSubject(target);return;}
        navigate(target).then(()=>$('#wrTasks')?.scrollIntoView({block:'start',behavior:'smooth'}));
    }
    function init(){
        const data=$('.wr-data');if(!data)return;
        charts.forEach(c=>c.destroy());charts=[];state=JSON.parse(data.textContent);
        $$('[data-report-chart]').forEach(canvas=>{
            const chart=state.charts[canvas.dataset.reportChart];if(!chart)return;
            const raw=chart.series.map(s=>s.values),values=raw.map(row=>row.slice());
            if(chart.percent){
                if(chart.type==='horizontal' && values.length>1){for(let i=0;i<chart.labels.length;i++){const total=raw.reduce((sum,row)=>sum+(row[i]||0),0);values.forEach((row,d)=>row[i]=total?100*(raw[d][i]||0)/total:0);}}
                else values.forEach((row,d)=>{const total=chart.percentBase??raw[d].reduce((sum,v)=>sum+(v||0),0);row.forEach((v,i)=>row[i]=v==null?null:total?100*v/total:0);});
            }
            const datasets=chart.series.map((series,i)=>({label:series.label,data:values[i],backgroundColor:series.color,borderColor:series.color,borderWidth:2,borderRadius:3,tension:.2,pointRadius:3,spanGaps:false}));
            charts.push(WorkCharts.draw(canvas,chart.type,chart.labels,datasets,(i,d)=>chartClick(chart,i,d),{percent:chart.percent,stacked:chart.type==='horizontal' && datasets.length>1,maximum:chart.maximum,zeroIsData:chart.maximum!=null,samples:chart.samples||[]}));
            const legend=$('[data-legend="'+canvas.dataset.reportChart+'"]');
            if(chart.type==='doughnut' && legend){legend.replaceChildren();chart.labels.forEach((label,i)=>{const button=document.createElement('button');button.type='button';const dot=document.createElement('i');dot.style.background=WorkCharts.palette[i%WorkCharts.palette.length];const text=document.createElement('span');text.textContent=label;const count=document.createElement('strong');count.textContent=number.format(raw[0][i]||0)+(chart.percent?' · '+number.format(values[0][i]||0)+'%':'');button.append(dot,text,count);button.addEventListener('click',()=>chartClick(chart,i));legend.append(button);});}
        });
        $$('[data-bs-toggle="popover"]').forEach(e=>bootstrap.Popover.getOrCreateInstance(e,{container:'body',trigger:'focus'}));
    }
    root.addEventListener('submit',async event=>{
        const filter=event.target.closest('.wr-filter');
        if(filter){event.preventDefault();const from=filter.elements.From.value,to=filter.elements.To.value;if(from && to && from>to){error('Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.');return;}const target=new URL(root.dataset.indexUrl,location.origin);for(const [key,value] of new FormData(filter))if(String(value)!=='')target.searchParams.append(key,String(value));target.searchParams.set('Page','1');target.searchParams.set('GroupPage','1');await navigate(target);return;}
        const custom=event.target.closest('.wr-customize');if(!custom)return;event.preventDefault();
        const layout=structuredClone(state.layout),status=$('.wr-customize-status');status.textContent='Đang lưu…';
        layout.widgets=$$('[data-report-widget-option]',custom).map(row=>({...layout.widgets.find(w=>w.id===row.dataset.reportWidgetOption),enabled:$('[data-enabled]',row).checked,size:Number($('[data-size]',row).value)}));
        layout.columns=$$('[data-report-column-option]',custom).map(row=>({id:row.dataset.reportColumnOption,visible:$('[data-visible]',row).checked,width:Number($('[data-width]',row).value)}));
        try{await save(layout);await hideModal('wrCustomize');await navigate(url());}catch(e){status.textContent=e.message;}
    });
    async function hideModal(id){const node=document.getElementById(id),modal=bootstrap.Modal.getInstance(node);if(!modal || !node.classList.contains('show'))return;await new Promise(resolve=>{node.addEventListener('hidden.bs.modal',resolve,{once:true});modal.hide();});}
    root.addEventListener('change',event=>{const form=event.target.closest('.wr-filter');if(!form)return;if(['From','To'].includes(event.target.name))form.elements.DatePreset.value='custom';if(['Metric','Dimension'].includes(event.target.name))form.elements.Tab.value='details';if(event.target.name==='Dimension')for(const name of ['DrillDimension','DrillId','DrillRating','DrillTo','EventMetric','EventFrom','EventTo'])form.elements[name].value='';if(event.target.matches('#wr-period,#wr-branch'))form.requestSubmit();});
    root.addEventListener('click',async event=>{
        const subjectLink=event.target.closest('[data-wr-subject]');
        if(subjectLink){event.preventDefault();await openSubject(subjectLink.href,subjectLink);return;}
        if(event.target.closest('[data-wr-subject-close]')){event.preventDefault();closeSubject();return;}
        const subjectRow=event.target.closest('[data-wr-subject-row]');
        if(subjectRow?.dataset.wrSubjectRow && !event.target.closest('a,button,input,select,textarea,label') && !window.getSelection()?.toString()){
            event.preventDefault();await openSubject(subjectRow.dataset.wrSubjectRow,subjectRow);return;
        }
        const tab=event.target.closest('[data-wr-tab]'),link=event.target.closest('[data-wr-link]');
        if(tab || link){event.preventDefault();if(tab){const next=structuredClone(state.layout);next.tab=tab.dataset.wrTab;try{await save(next);}catch(e){error(e.message);return;}}await navigate((tab||link).href);return;}
        if(event.target.closest('[data-wr-refresh]')){await navigate(url({asOf:null}));return;}
        const collapse=event.target.closest('[data-wr-collapse]');
        if(collapse){const next=structuredClone(state.layout);next.widgets=next.widgets.map(w=>w.id===collapse.dataset.wrCollapse?{...w,collapsed:!w.collapsed}:w);try{await save(next);await navigate(url());}catch(e){error(e.message);}return;}
        const up=event.target.closest('[data-wr-up]'),down=event.target.closest('[data-wr-down]');
        if(up || down){const row=(up||down).closest('.wa-option');if(up && row.previousElementSibling && row.previousElementSibling.dataset.reportColumnOption!=='name')row.parentNode.insertBefore(row,row.previousElementSibling);if(down && row.nextElementSibling)row.nextElementSibling.after(row);return;}
        if(event.target.closest('[data-wr-reset]')){const next=structuredClone(state.defaults);next.tab=state.filter.tab;try{await save(next);await hideModal('wrCustomize');await navigate(url());}catch(e){$('.wr-customize-status').textContent=e.message;}return;}
        if(event.target.closest('[data-wr-export]')){
            const sheets=$$('[data-report-sheet]:checked').map(e=>e.dataset.reportSheet);if(!sheets.length){$('.wr-export-error').textContent='Chọn ít nhất một sheet.';return;}
            const button=event.target.closest('[data-wr-export]');button.disabled=true;
            try{const response=await fetch(url({sheets},'Export'),{cache:'no-store',credentials:'same-origin'});if(!response.ok || response.redirected)throw new Error(response.status===403?'Không có quyền xuất tập dữ liệu này.':await response.text());const blob=await response.blob(),href=URL.createObjectURL(blob),a=document.createElement('a');a.href=href;a.download='Bao-cao-cong-viec.xlsx';a.click();setTimeout(()=>URL.revokeObjectURL(href),1000);await hideModal('wrExport');}catch(e){$('.wr-export-error').textContent=e.message;}finally{button.disabled=false;}
        }
    });
    root.addEventListener('dragstart',event=>{const item=event.target.closest('.wa-option,th[data-report-col],.wr-widget');if(!item || item.dataset.reportCol==='name' || item.dataset.reportColumnOption==='name')return;if(item.matches('.wr-widget') && !event.target.closest('header')){event.preventDefault();return;}dragged=item;event.dataTransfer.setData('text/plain','report-layout');});
    root.addEventListener('dragover',event=>{if(dragged)event.preventDefault();});
    root.addEventListener('drop',async event=>{
        if(!dragged)return;event.preventDefault();const target=event.target.closest('.wa-option,th[data-report-col],.wr-widget');const source=dragged;dragged=null;
        if(!target || target===source || target.parentElement!==source.parentElement || target.dataset.reportCol==='name' || target.dataset.reportColumnOption==='name')return;
        target.before(source);const layout=structuredClone(state.layout);
        if(source.matches('.wa-option'))return;
        if(source.matches('th')){const order=$$('th[data-report-col]').map(e=>e.dataset.reportCol);layout.columns=order.map(id=>layout.columns.find(c=>c.id===id)).concat(layout.columns.filter(c=>!order.includes(c.id)));}
        else{const visible=$$('.wr-widget').map(e=>e.dataset.widget),all=layout.widgets;let i=0;layout.widgets=all.map(w=>visible.includes(w.id)?all.find(x=>x.id===visible[i++]):w);}
        try{await save(layout);await navigate(url());}catch(e){error(e.message);}
    });
    root.addEventListener('dragend',()=>dragged=null);
    root.addEventListener('pointerdown',event=>{
        const grip=event.target.closest('.wr-resize');if(!grip)return;event.preventDefault();const th=grip.closest('th'),col=$('col[data-report-col="'+th.dataset.reportCol+'"]'),start=event.clientX,width=th.getBoundingClientRect().width;
        const move=e=>col.style.width=Math.max(50,Math.min(600,Math.round(width+e.clientX-start)))+'px';
        const stop=async()=>{document.removeEventListener('pointermove',move);const layout=structuredClone(state.layout);layout.columns=layout.columns.map(c=>c.id===th.dataset.reportCol?{...c,width:parseInt(col.style.width)}:c);try{await save(layout);}catch(e){error(e.message);}};
        document.addEventListener('pointermove',move);document.addEventListener('pointerup',stop,{once:true});
    });
    root.addEventListener('keydown',async event=>{const grip=event.target.closest('.wr-resize');if(!grip || !['ArrowLeft','ArrowRight'].includes(event.key))return;event.preventDefault();const id=grip.closest('th').dataset.reportCol,layout=structuredClone(state.layout),col=layout.columns.find(c=>c.id===id);col.width=Math.max(50,Math.min(600,col.width+(event.key==='ArrowRight'?10:-10)));$('col[data-report-col="'+id+'"]').style.width=col.width+'px';try{await save(layout);}catch(e){error(e.message);}});
    document.addEventListener('work-list-refreshed',init);init();
})();
