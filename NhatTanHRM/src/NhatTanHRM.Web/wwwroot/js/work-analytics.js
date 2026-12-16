(() => {
    const page=document.querySelector('.wa-page');
    if(!page)return;
    let state,charts=[],saveQueue=Promise.resolve(),dragged;
    const folded=new Set();
    const number=new Intl.NumberFormat('vi-VN',{maximumFractionDigits:1});
    const camel=key=>key[0].toLowerCase()+key.slice(1);
    function error(message){
        let box=page.querySelector('.wa-error');
        if(!box){box=document.createElement('div');box.className='wa-error alert alert-danger';box.setAttribute('role','alert');page.prepend(box);}
        box.textContent=message;
    }
    function link(patch={}){
        const data={...state.filter,...patch};const url=new URL(page.dataset.indexUrl,location.origin);
        for(const [key,value] of Object.entries(data)){
            if(value===null || value===undefined)continue;
            if(Array.isArray(value))value.forEach(v=>url.searchParams.append(key,String(v)));
            else url.searchParams.set(key,String(value));
        }
        return url;
    }
    async function navigate(url){
        page.setAttribute('aria-busy','true');
        try{await window.refreshWorkList(url,true);page.querySelector('.wa-error')?.remove();}
        catch(e){if(e.name!=='AbortError')error(e.message);}
        finally{page.removeAttribute('aria-busy');}
    }
    function formUrl(form){
        const url=new URL(page.dataset.indexUrl,location.origin);
        for(const [key,value] of new FormData(form))if(String(value)!=='')url.searchParams.append(key,String(value));
        url.searchParams.set('page','1');url.searchParams.delete('asOf');
        return url;
    }
    async function save(layout,refresh=true){
        const snapshot=structuredClone(layout);
        const work=saveQueue.catch(()=>{}).then(async()=>{
            const payload=new FormData();payload.set('configuration',JSON.stringify(snapshot));payload.set('rowVersion',state.preferenceVersion||'');
            payload.set('__RequestVerificationToken',page.querySelector('#wmKanbanToken input').value);
            const response=await fetch(page.dataset.saveUrl,{method:'POST',body:payload,credentials:'same-origin',cache:'no-store',headers:{'X-Work-Ajax':'1'}});
            if(!response.ok || response.redirected)throw new Error(response.status===409?'Cấu hình đã thay đổi ở phiên khác. Hãy làm mới và lưu lại.':'Không lưu được tùy chỉnh. Hãy kiểm tra quyền và thử lại.');
            const result=await response.json();state.preferenceVersion=result.rowVersion;state.layout=snapshot;
            if(refresh)await navigate(link());
        });
        saveQueue=work;return work;
    }
    function draw(canvas,type,labels,datasets,click,stacked=false){
        charts.push(WorkCharts.draw(canvas,type,labels,datasets,click,{percent:state.filter.percent && type==='horizontal',stacked}));
    }
    function groupChart(canvas,groups,dimension){
        canvas.parentElement.style.height=Math.max(220,Math.min(600,groups.length*38+80))+'px';
        const pieces=[['Chưa thực hiện (chưa quá hạn)','#94a3b8',g=>g.todo-g.overdueTodo],['Đang thực hiện (chưa quá hạn)','#3b82f6',g=>g.inProgress-g.overdueInProgress],['Hoàn thành','#22c55e',g=>g.completed],['Đang quá hạn','#ef4444',g=>g.overdue],['Trạng thái khác','#c4b5fd',g=>Math.max(0,g.total-g.completed-g.overdue-(g.todo-g.overdueTodo)-(g.inProgress-g.overdueInProgress))]];
        const datasets=pieces.map(([label,color,get])=>({label,backgroundColor:color,data:groups.map(g=>state.filter.percent?(g.total?100*get(g)/g.total:0):get(g)),borderRadius:3}));
        draw(canvas,'horizontal',groups.map(g=>g.name),datasets,i=>{
            const group=groups[i];const patch={tab:'all',page:1};
            if(dimension==='employee'){patch.personId=group.id;patch.role=state.filter.role;}
            else patch[dimension==='branch'?'branchIds':'workspaceIds']=[group.id??0];
            navigate(link(patch));
        },true);
    }
    function init(){
        charts.forEach(c=>c.destroy());charts=[];
        const data=page.querySelector('.wa-data');if(!data)return;
        state=JSON.parse(data.textContent);
        page.querySelectorAll('canvas[data-chart]').forEach(canvas=>{
            const kind=canvas.dataset.chart;
            if(kind==='status')draw(canvas,'doughnut',state.statuses.map(g=>g.name),[{label:'Công việc',data:state.statuses.map(g=>g.total),backgroundColor:state.statuses.map(g=>g.color),borderWidth:3,borderColor:'#fff'}],i=>navigate(link({tab:'all',page:1,statuses:[Number(state.statuses[i].code)],customStatusIds:[state.statuses[i].id??0]})));
            else if(['branch','workspace','employee'].includes(kind))groupChart(canvas,state[kind==='branch'?'branches':kind==='workspace'?'workspaces':'employees'],kind);
            else if(kind==='priority')draw(canvas,'doughnut',state.priorities.map(g=>g.name),[{label:'Công việc',data:state.priorities.map(g=>g.total),backgroundColor:state.priorities.map(g=>g.color),borderWidth:3,borderColor:'#fff'}],i=>navigate(link({tab:'all',page:1,priorities:[state.priorities[i].id],workspaceIds:[Number(state.priorities[i].code)]})));
            else if(kind==='overdue')draw(canvas,'horizontal',state.overdue.map(g=>g.name),[{label:'Đang quá hạn',data:state.overdue.map(g=>g.total),backgroundColor:'#f87171',borderRadius:4}],i=>navigate(link({tab:'all',page:1,metric:'overdue',overdueBand:state.overdue[i].id})));
            else if(kind==='onTime')draw(canvas,'doughnut',['Đúng hạn','Trễ hạn','Không deadline'],[{label:'Công việc',data:[state.summary.onTime,state.summary.late,state.summary.completedNoDeadline],backgroundColor:['#22c55e','#f87171','#cbd5e1'],borderWidth:3,borderColor:'#fff'}],i=>navigate(link({tab:'all',page:1,metric:['onTime','late','noCompletedDeadline'][i]})));
            else if(kind==='timeline'){
                const series=[['Tạo mới','created','#64748b','created','all'],['Hoàn thành','completed','#16a34a','completed','all'],['Đến hạn','due','#3b82f6','due','all'],['Đúng hạn','onTime','#86b74a','completed','onTime'],['Trễ hạn','late','#ef4444','completed','late']];
                draw(canvas,'line',state.timeline.map(t=>t.label),series.map(([label,key,color])=>({label,data:state.timeline.map(t=>t[key]),borderColor:color,backgroundColor:color,tension:.25,pointRadius:3,borderWidth:2})),(i,d)=>{
                    const point=state.timeline[i];navigate(link({tab:'all',page:1,datePreset:'custom',fromDate:point.from,toDate:point.to,dateBasis:series[d][3],metric:series[d][4]}));
                });
            }
        });
        applyTree();
    }
    function applyTree(){
        const rows=[...page.querySelectorAll('[data-wa-row]')];const map=new Map(rows.map(r=>[r.dataset.waRow,r]));
        for(const row of rows){let parent=row.dataset.parent,hide=false;for(let depth=0;parent && depth<8;depth++){if(folded.has(parent)){hide=true;break;}parent=map.get(parent)?.dataset.parent;}row.hidden=hide;const button=row.querySelector('[data-wa-tree]');if(button){const open=!folded.has(row.dataset.waRow);button.setAttribute('aria-expanded',String(open));button.querySelector('i').className='bi '+(open?'bi-chevron-down':'bi-chevron-right');}}
    }
    page.addEventListener('submit',async event=>{
        const filters=event.target.closest('.wa-filters');
        if(filters){event.preventDefault();navigate(formUrl(filters));return;}
        const custom=event.target.closest('.wa-customize-form');if(!custom)return;event.preventDefault();
        const status=custom.querySelector('.wa-customize-status');status.textContent='Đang lưu…';
        const next=structuredClone(state.layout);
        next.widgets=[...custom.querySelectorAll('[data-widget-option]')].map(row=>({...next.widgets.find(w=>w.id===row.dataset.widgetOption),enabled:row.querySelector('[data-enabled]').checked,size:Number(row.querySelector('[data-size]').value)}));
        next.columns=[...custom.querySelectorAll('[data-column-option]')].map(row=>({id:row.dataset.columnOption,width:Number(row.querySelector('[data-width]').value),visible:row.querySelector('[data-visible]').checked}));
        const title=next.columns.find(c=>c.id==='title');next.columns=[title,...next.columns.filter(c=>c.id!=='title')];
        try{await save(next,false);status.textContent='Đã lưu';const modal=document.getElementById('waCustomize');const instance=bootstrap.Modal.getInstance(modal);if(instance){await new Promise(resolve=>{modal.addEventListener('hidden.bs.modal',resolve,{once:true});instance.hide();});}await navigate(link());}
        catch(e){status.textContent=e.message;}
    });
    page.addEventListener('change',event=>{
        const form=event.target.closest('.wa-filters');if(!form)return;
        if(['fromDate','toDate'].includes(event.target.name))form.elements.namedItem('datePreset').value='custom';
        const start=form.elements.namedItem('fromDate'),end=form.elements.namedItem('toDate');
        end.setCustomValidity(form.elements.namedItem('datePreset').value==='custom' && start.value && end.value && start.value>end.value?'Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.':'');
        if(!form.reportValidity())return;
        if(event.target.closest('#waAdvanced,.wa-branch-picker'))return;
        navigate(formUrl(form));
    });
    page.addEventListener('click',async event=>{
        const menuAction=event.target.closest('.wa-row-menu a,.wa-row-menu button');
        if(menuAction)menuAction.closest('details').open=false;
        const tab=event.target.closest('[data-wa-tab]');
        const anchor=event.target.closest('[data-wa-link]');
        if(tab||anchor){event.preventDefault();const url=(tab||anchor).href;if(tab){const next=structuredClone(state.layout);next.tab=tab.dataset.waTab;try{await save(next,false);}catch(e){error(e.message);}}await navigate(url);return;}
        if(event.target.closest('[data-wa-refresh]')){const url=link({asOf:null});await navigate(url);return;}
        const archive=event.target.closest('[data-wa-archive]');
        if(archive){
            if(!confirm('Lưu trữ công việc và giữ lịch sử?'))return;
            archive.disabled=true;
            const payload=new FormData();payload.set('id',archive.dataset.waArchive);payload.set('rowVersion',archive.dataset.version);payload.set('__RequestVerificationToken',page.querySelector('#wmKanbanToken input').value);
            try{const response=await fetch(archive.dataset.url,{method:'POST',body:payload,credentials:'same-origin',headers:{'X-Work-Ajax':'1'}});if(!response.ok || response.redirected)throw new Error(response.status===409?'Công việc đã thay đổi. Hãy tải lại.':await response.text());await navigate(link());}catch(e){error(e.message);archive.disabled=false;}return;
        }
        const chip=event.target.closest('[data-wa-remove]');
        if(chip){const key=camel(chip.dataset.waRemove),old=state.filter[key];await navigate(link({[key]:Array.isArray(old)?old.filter(v=>String(v)!==chip.dataset.value):null,page:1}));return;}
        if(event.target.closest('[data-wa-clear-metric]')){await navigate(link({metric:'all',overdueBand:null,page:1}));return;}
        const tree=event.target.closest('[data-wa-tree]');if(tree){const id=tree.dataset.waTree;folded.has(id)?folded.delete(id):folded.add(id);applyTree();return;}
        if(event.target.closest('[data-wa-expand-all]')){folded.clear();applyTree();return;}
        if(event.target.closest('[data-wa-fold-all]')){page.querySelectorAll('[data-wa-tree]').forEach(b=>folded.add(b.dataset.waTree));applyTree();return;}
        const collapse=event.target.closest('[data-wa-collapse]');
        if(collapse || event.target.closest('[data-wa-collapse-all]')){const next=structuredClone(state.layout);if(collapse)next.widgets=next.widgets.map(w=>w.id===collapse.dataset.waCollapse?{...w,collapsed:!w.collapsed}:w);else next.collapsed=!next.collapsed;save(next).catch(e=>error(e.message));return;}
        const up=event.target.closest('[data-wa-up]'),down=event.target.closest('[data-wa-down]');
        if(up||down){const row=(up||down).closest('.wa-option');if(up && row.previousElementSibling)row.parentNode.insertBefore(row,row.previousElementSibling);else if(down && row.nextElementSibling)row.parentNode.insertBefore(row.nextElementSibling,row);return;}
        if(event.target.closest('[data-wa-reset-layout]')){
            const enabled=['stats','status','timeline','branch'];const next=structuredClone(state.defaults);next.tab=state.filter.tab;
            next.widgets=next.widgets.map(w=>({...w,enabled:enabled.includes(w.id)}));
            try{await save(next,false);bootstrap.Modal.getInstance(document.getElementById('waCustomize'))?.hide();setTimeout(()=>navigate(link()),250);}catch(e){error(e.message);}
        }
    });
    page.addEventListener('dragstart',event=>{
        const item=event.target.closest('.wa-option,th[data-col],.wa-widget[data-widget]');if(!item)return;
        if(item.matches('.wa-widget') && !event.target.closest('header')){event.preventDefault();return;}
        dragged=item;item.classList.add('wa-dragging');event.dataTransfer.effectAllowed='move';event.dataTransfer.setData('text/plain','work-layout');
    });
    page.addEventListener('dragover',event=>{if(dragged && event.target.closest('.wa-option,th[data-col],.wa-widget[data-widget]'))event.preventDefault();});
    page.addEventListener('drop',event=>{
        if(!dragged)return;const target=event.target.closest('.wa-option,th[data-col],.wa-widget[data-widget]');
        if(!target || target===dragged || target.parentNode!==dragged.parentNode)return;event.preventDefault();target.parentNode.insertBefore(dragged,target);
        if(dragged.matches('.wa-widget')){const next=structuredClone(state.layout),order=[...page.querySelectorAll('.wa-widget[data-widget]')].map(w=>w.dataset.widget);next.widgets.sort((a,b)=>(order.indexOf(a.id)<0?99:order.indexOf(a.id))-(order.indexOf(b.id)<0?99:order.indexOf(b.id)));save(next).catch(e=>error(e.message));}
        if(dragged.matches('th')){const next=structuredClone(state.layout),order=[...dragged.parentNode.querySelectorAll('[data-col]')].map(c=>c.dataset.col);next.columns.sort((a,b)=>a.id==='title'?-1:b.id==='title'?1:(order.indexOf(a.id)<0?99:order.indexOf(a.id))-(order.indexOf(b.id)<0?99:order.indexOf(b.id)));save(next).catch(e=>error(e.message));}
    });
    page.addEventListener('dragend',()=>{dragged?.classList.remove('wa-dragging');dragged=null;});
    page.addEventListener('pointerdown',event=>{
        const grip=event.target.closest('.wa-resize');if(!grip)return;event.preventDefault();event.stopPropagation();
        const id=grip.closest('th').dataset.col,start=event.clientX,original=state.layout.columns.find(c=>c.id===id).width;
        let width=original;const move=e=>{width=Math.max(50,Math.min(600,original+e.clientX-start));page.querySelector('col[data-col="'+id+'"]').style.width=width+'px';};
        const stop=()=>{document.removeEventListener('pointermove',move);const next=structuredClone(state.layout);next.columns=next.columns.map(c=>c.id===id?{...c,width}:c);save(next,false).catch(e=>error(e.message));};
        document.addEventListener('pointermove',move);document.addEventListener('pointerup',stop,{once:true});
    });
    page.addEventListener('keydown',event=>{const grip=event.target.closest('.wa-resize');if(!grip || !['ArrowLeft','ArrowRight'].includes(event.key))return;event.preventDefault();const id=grip.closest('th').dataset.col,next=structuredClone(state.layout),col=next.columns.find(c=>c.id===id);col.width=Math.max(50,Math.min(600,col.width+(event.key==='ArrowRight'?10:-10)));page.querySelector('col[data-col="'+id+'"]').style.width=col.width+'px';save(next,false).catch(e=>error(e.message));});
    document.addEventListener('pointerdown',event=>page.querySelectorAll('.wa-row-menu[open]').forEach(menu=>{if(!menu.contains(event.target))menu.open=false;}));
    page.addEventListener('toggle',event=>{
        const menu=event.target;if(!menu.matches('.wa-row-menu') || !menu.open)return;
        const box=menu.querySelector('div'),rect=menu.querySelector('summary').getBoundingClientRect();
        box.style.position='fixed';box.style.left=Math.max(8,Math.min(innerWidth-box.offsetWidth-8,rect.right-box.offsetWidth))+'px';
        box.style.top=Math.max(8,Math.min(innerHeight-box.offsetHeight-8,rect.bottom+5))+'px';box.style.zIndex='1040';
    },true);
    page.addEventListener('scroll',event=>{if(event.target.matches('.wa-table-scroll'))page.querySelectorAll('.wa-row-menu[open]').forEach(m=>m.open=false);},true);
    document.addEventListener('keydown',event=>{if(event.key==='Escape')page.querySelectorAll('.wa-row-menu[open]').forEach(m=>m.open=false);});
    document.addEventListener('work-list-refreshed',init);
    init();
})();
