(() => {
    'use strict';
    const root=document.getElementById('executiveDashboard');if(!root)return;
    const state=JSON.parse(root.querySelector('#edBootstrap').textContent),form=root.querySelector('#edFilters');
    const $=s=>root.querySelector(s), $$=s=>[...root.querySelectorAll(s)];
    const allowed=new Set(state.groups),hidden=new Set(state.hidden),data=new Map(),charts=new Map(),requests=new Map();
    const serverTime=Date.parse(state.filter.asOf),startTime=performance.now();
    let revision=0,asOf=state.filter.asOf,sort={key:'name',ascending:true},saving=false;
    let reportPage=Number(state.filter.page)||1,template=state.filter.templateId||'',schedule=state.filter.scheduleId||'';
    const collator=new Intl.Collator('vi',{numeric:true});
    const node=(tag,cls,text)=>{const n=document.createElement(tag);if(cls)n.className=cls;if(text!==undefined)n.textContent=text;return n;};
    const format=value=>{if(value===null||value===undefined)return '—';const raw=String(value);if(!/^-?\d+(\.\d+)?$/.test(raw))return '—';const [whole,fraction]=raw.split('.');return whole.replace(/\B(?=(\d{3})+(?!\d))/g,'.')+(fraction&&fraction.replace(/0+$/,'')?','+fraction.replace(/0+$/,''):'');};
    const freshTime=()=>new Date(serverTime+performance.now()-startTime).toISOString();
    function params(){const p=new URLSearchParams(new FormData(form));for(const [key,value] of [...p])if(!value)p.delete(key);p.set('asOf',asOf);if(template)p.set('templateId',template);if(schedule)p.set('scheduleId',schedule);p.set('page',reportPage);return p;}
    function url(path,extra={}){const target=new URL(path,location.origin);const p=params();for(const [key,value] of Object.entries(extra)){if(value===null||value===undefined||value==='')p.delete(key);else p.set(key,String(value));}for(const [key,value] of p)target.searchParams.set(key,value);return target.href;}
    function history(mode){const p=params();p.delete('asOf');const next=new URL(location.href);next.search=p.toString();window.history[mode+'State']({...window.history.state,executiveDashboard:true},'',next);}
    function errorMessage(response){return response.status===403?'Bạn chưa được cấp quyền xem nhóm dữ liệu hoặc nguồn này.':response.status===409?'Cấu hình đã thay đổi ở phiên khác. Tải lại trang trước khi lưu.':'Không tải được dữ liệu. Kiểm tra kết nối rồi thử lại.';}
    async function responseOk(response){if(response.redirected||response.status===401)throw new Error('Phiên đăng nhập đã hết hạn hoặc quyền truy cập đã thay đổi.');if(!response.ok){let message=errorMessage(response);if(response.status===400){try{message=(await response.json()).message||message;}catch{}}throw new Error(message);}return response;}
    function visible(group){return !hidden.has(group)&&(group==='comparison'||allowed.has(group));}
    function applyVisibility(){
        $$('[data-ed-section]').forEach(section=>section.hidden=!visible(section.dataset.edSection));
        $$('[data-ed-owner]').forEach(kpi=>kpi.hidden=!visible(kpi.dataset.edOwner));
        $$('[data-ed-column]').forEach(col=>col.hidden=!!col.dataset.edColumn&&!visible(col.dataset.edColumn));
        comparison();for(const list of charts.values())for(const chart of list)chart.resize();
    }
    function resetMetric(group,message='Đang tải dữ liệu'){
        $$('[data-ed-owner="'+group+'"]').forEach(card=>{card.setAttribute('aria-busy','true');card.querySelector('.ed-kpi-value').textContent='—';card.querySelector('.ed-kpi-value').classList.add('ed-skeleton');card.querySelector('.ed-kpi-note').textContent=message;});
    }
    function metrics(block){
        for(const metric of block.metrics){const card=$('[data-ed-metric="'+metric.key+'"]');if(!card)continue;
            card.removeAttribute('aria-busy');const value=card.querySelector('.ed-kpi-value');value.classList.remove('ed-skeleton');value.replaceChildren(document.createTextNode(format(metric.value)),node('small','',metric.unit));
            card.title=metric.basis;const note=card.querySelector('.ed-kpi-note');
            if(metric.value==null)note.textContent='Chưa có dữ liệu phù hợp';
            else if(metric.previous==null)note.textContent='Chưa đủ dữ liệu so sánh';
            else{const delta=Number(metric.value)-Number(metric.previous);note.textContent='Kỳ trước: '+format(metric.previous)+metric.unit+' · '+(delta>0?'+':'')+format(delta.toFixed(2))+(metric.unit==='%'?' điểm %':'');}
        }
    }
    function drawCharts(block,content){
        const grid=node('div','ed-charts'),instances=[];
        for(const chart of block.charts){const card=node('div','ed-chart');card.append(node('h3','',chart.title));const frame=node('div','ed-chart-frame');const canvas=node('canvas');canvas.setAttribute('role','img');frame.append(canvas);card.append(frame);
            if(window.WorkCharts&&window.Chart){const datasets=chart.series.map((s,i)=>({label:s.name,data:s.values.map(v=>v==null?null:Number(v)),borderColor:WorkCharts.palette[i%WorkCharts.palette.length],backgroundColor:chart.type==='line'?WorkCharts.palette[i%WorkCharts.palette.length]+'22':WorkCharts.palette[i%WorkCharts.palette.length],borderWidth:2,tension:.25}));
                const percent=chart.key==='attendance-status'||chart.key==='attendance-branches'||chart.key==='work-on-time';
                instances.push(WorkCharts.draw(canvas,chart.type,chart.labels,datasets,null,{percent,zeroIsData:true}));
                if(chart.type==='doughnut'){const legend=node('ul','ed-chart-legend');chart.labels.forEach((label,i)=>{const item=node('li'),dot=node('i');dot.style.background=WorkCharts.palette[i%WorkCharts.palette.length];item.append(dot,document.createTextNode(label+': '+format(chart.series[0]?.values[i])));legend.append(item);});card.append(legend);}
            }else frame.replaceChildren(node('p','ed-empty','Không tải được thư viện biểu đồ. Vui lòng thử tải lại trang.'));
            if(chart.note)card.append(node('p','ed-chart-note',chart.note));grid.append(card);
        }
        content.append(grid);charts.set(block.group,instances);
    }
    function renderItems(block,content){
        if(!block.items.length){if(block.group==='alerts')content.append(node('div','ed-empty','Không có cảnh báo trong các nguồn được phép xem.'));return;}
        const list=node('div','ed-items');let shown=0;
        function more(){for(const item of block.items.slice(shown,shown+24)){const row=node(item.url?'a':'div','ed-item');if(item.url){const target=new URL(item.url,location.origin);row.href=url(target.pathname,Object.fromEntries(target.searchParams));}
            const text=node('div');text.append(node('strong','',item.title),node('small','',item.detail));row.append(text);if(item.value!=null)row.append(node('span','ed-item-value',format(item.value)));list.append(row);}shown+=24;}
        more();content.append(list);if(block.items.length>24){const button=node('button','btn btn-outline-secondary btn-sm mt-3','Xem thêm');button.type='button';button.addEventListener('click',()=>{more();button.hidden=shown>=block.items.length;});content.append(button);}
    }
    function options(select,rows,value,label){select.replaceChildren(new Option(label,''));for(const row of rows)select.add(new Option(row.name,String(row.id)));if(value&&!rows.some(row=>String(row.id)===String(value)))select.add(new Option('Đã chọn #'+value,String(value)));select.value=String(value||'');}
    function reportTable(block,content){
        options($('#edTemplate'),block.templates,template,'Tất cả mẫu trong nguồn');options($('#edSchedule'),block.schedules,schedule,'Tất cả lịch trong nguồn');
        const wrap=node('div','table-responsive mt-3'),table=node('table','table table-hover ed-report-table'),head=node('thead'),header=node('tr');
        for(const text of ['Báo cáo / công việc','Cơ sở','Hạn nộp','Trạng thái'])header.append(node('th','',text));head.append(header);table.append(head);const body=node('tbody');
        for(const report of block.reports){const row=node('tr'),title=node('td'),link=node('a','',report.title);link.href=url('/ExecutiveDashboard/Report',{id:report.id,page:1});title.append(link);if(report.template)title.append(node('div','text-muted small',report.template));row.append(title,node('td','',report.branch),node('td','',report.dueAt?new Date(report.dueAt).toLocaleString('vi-VN'):'Chưa có hạn'));const status=node('td'),badge=node('span','ed-report-badge'+(report.overdue?' is-late':''),report.submittedAt?'Đã nộp':report.overdue?'Quá hạn chưa nộp':'Chưa nộp');status.append(badge);row.append(status);body.append(row);}
        if(!block.reports.length){const row=node('tr'),cell=node('td','ed-empty','Chưa có công việc có biểu mẫu phù hợp trong kỳ/phạm vi này.');cell.colSpan=4;row.append(cell);body.append(row);}table.append(body);wrap.append(table);content.append(wrap);
        const nav=node('div','ed-report-page');nav.append(node('span','small text-muted',format(block.total)+' báo cáo · trang '+reportPage));
        for(const [label,page] of [['Trang trước',reportPage-1],['Trang sau',reportPage+1]]){const button=node('button','btn btn-light btn-sm',label);button.type='button';button.disabled=page<1||label==='Trang sau'&&reportPage*25>=Number(block.total);button.addEventListener('click',()=>{reportPage=page;history('push');loadGroup('reports',revision);});nav.append(button);}content.append(nav);
    }
    function render(block){
        const section=$('[data-ed-section="'+block.group+'"]');if(!section)return;for(const chart of charts.get(block.group)||[])chart.destroy();
        const content=section.querySelector('.ed-block-content');content.replaceChildren();metrics(block);drawCharts(block,content);if(block.group==='reports')reportTable(block,content);renderItems(block,content);
        const notes=node('div','ed-notes');block.notes.forEach(note=>notes.append(node('p','',note)));content.append(notes);
        section.querySelector('.ed-section-state').textContent='Dữ liệu thực · '+new Date(block.asOf).toLocaleTimeString('vi-VN');section.removeAttribute('aria-busy');comparison();
    }
    async function loadGroup(group,version){
        if(!visible(group)||group==='comparison')return;
        requests.get(group)?.abort();const controller=new AbortController();requests.set(group,controller);
        const section=$('[data-ed-section="'+group+'"]');section.setAttribute('aria-busy','true');section.querySelector('.ed-section-state').textContent='Đang tải';resetMetric(group);
        try{const response=await fetch(url(root.dataset.blockUrl,{group}),{signal:controller.signal,cache:'no-store',credentials:'same-origin',headers:{'X-Requested-With':'XMLHttpRequest'}});await responseOk(response);const block=await response.json();if(version!==revision||controller.signal.aborted)return;data.set(group,block);render(block);}
        catch(error){if(error.name==='AbortError'||version!==revision)return;data.delete(group);for(const chart of charts.get(group)||[])chart.destroy();charts.delete(group);section.querySelector('.ed-block-content').replaceChildren(node('div','ed-failure',error.message));section.querySelector('.ed-section-state').textContent='Chưa tải được';section.removeAttribute('aria-busy');
            $$('[data-ed-owner="'+group+'"]').forEach(card=>{card.removeAttribute('aria-busy');card.querySelector('.ed-kpi-value').classList.remove('ed-skeleton');card.querySelector('.ed-kpi-value').textContent='—';card.querySelector('.ed-kpi-note').textContent='Không có dữ liệu đã xác nhận';});comparison();}
    }
    async function refresh(mode='push'){
        if(!form.reportValidity())return;const from=$('#edFrom').value,to=$('#edTo').value;if(!from||!to||from>to){$('#edError').hidden=false;$('#edError').textContent='Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.';return;}
        $('#edError').hidden=true;revision++;const version=revision;asOf=freshTime();for(const request of requests.values())request.abort();data.clear();comparison();
        if(mode!=='none')history(mode);const queue=[...allowed].filter(visible);
        await Promise.all(Array.from({length:Math.min(3,queue.length)},async()=>{while(queue.length&&version===revision)await loadGroup(queue.shift(),version);}));
        if(version===revision)$('#edUpdated').textContent='Mốc '+new Date(asOf).toLocaleString('vi-VN');
    }
    function compareNumbers(a,b){const split=value=>{const parts=String(value).split('.');return {negative:parts[0].startsWith('-'),whole:parts[0].replace('-','').replace(/^0+(?=\d)/,''),fraction:parts[1]||''};};const x=split(a),y=split(b);if(x.negative!==y.negative)return x.negative?-1:1;let result=x.whole.length-y.whole.length||x.whole.localeCompare(y.whole);if(!result){const len=Math.max(x.fraction.length,y.fraction.length);result=x.fraction.padEnd(len,'0').localeCompare(y.fraction.padEnd(len,'0'));}return x.negative?-result:result;}
    function comparison(){
        const body=$('#edComparisonBody');if(!body)return;const rows=new Map(state.branches.filter(b=>!$('#edBranch').value||String(b.id)===$('#edBranch').value).map(b=>[Number(b.id),{id:Number(b.id),name:b.name}]));
        for(const [group,block] of data){if(!visible(group))continue;for(const facts of block.branches){const id=Number(facts.branchId);if(!rows.has(id)){if(id!==0)continue;rows.set(id,{id,name:'Chưa phân chi nhánh'});}for(const [key,value] of Object.entries(facts)){if(key!=='branchId'&&value!==null&&value!==undefined)rows.get(id)[key]=value;}}}
        const columns=[['employees','personnel'],['attendance','attendance'],['inProgress','work'],['overdue','work'],['onTime','work'],['reports','reports'],['payroll','payroll'],['alerts','alerts']];
        for(const row of rows.values())for(const [key,group] of columns)if(row[key]==null&&data.has(group)&&visible(group)&&['employees','inProgress','overdue','alerts'].includes(key))row[key]=0;
        const sorted=[...rows.values()].sort((a,b)=>{if(sort.key==='name')return(sort.ascending?1:-1)*collator.compare(a.name,b.name);if(a[sort.key]==null)return b[sort.key]==null?collator.compare(a.name,b.name):1;if(b[sort.key]==null)return -1;return(sort.ascending?1:-1)*compareNumbers(a[sort.key],b[sort.key])||collator.compare(a.name,b.name);});
        body.replaceChildren();for(const row of sorted){const tr=node('tr'),name=node('td'),link=node(row.id?'button':'span','ed-branch-link',row.name);if(row.id){link.type='button';link.dataset.edBranch=row.id;}name.append(link);tr.append(name);
            for(const [key,group] of columns){const cell=node('td','',format(row[key])+(['attendance','onTime','reports'].includes(key)&&row[key]!=null?'%':''));cell.hidden=!visible(group);tr.append(cell);}body.append(tr);}
        if(!sorted.length){const tr=node('tr'),cell=node('td','ed-empty','Chưa có cơ sở phù hợp.');cell.colSpan=9;tr.append(cell);body.append(tr);}
        const stateEl=$('[data-ed-section="comparison"] .ed-section-state');if(stateEl)stateEl.textContent=data.size+' nhóm dữ liệu đã tải · chỉ tổng hợp số liệu được phép';
    }
    function period(value){const day=new Date(serverTime+7*3600000),year=day.getUTCFullYear(),month=day.getUTCMonth();let from,to;
        if(value==='month'){from=new Date(Date.UTC(year,month,1));to=new Date(Date.UTC(year,month+1,0));}else if(value==='last'){from=new Date(Date.UTC(year,month-1,1));to=new Date(Date.UTC(year,month,0));}else if(value==='quarter'){from=new Date(Date.UTC(year,Math.floor(month/3)*3,1));to=new Date(Date.UTC(year,Math.floor(month/3)*3+3,0));}else if(value==='year'){from=new Date(Date.UTC(year,0,1));to=new Date(Date.UTC(year,11,31));}else return;$('#edFrom').value=from.toISOString().slice(0,10);$('#edTo').value=to.toISOString().slice(0,10);}
    form.addEventListener('submit',event=>{event.preventDefault();reportPage=1;refresh();});
    form.addEventListener('change',event=>{if(event.target.id==='edPeriod')period(event.target.value);else if(['edFrom','edTo'].includes(event.target.id))$('#edPeriod').value='custom';if(['edBranch','edDepartment'].includes(event.target.id)){template='';schedule='';}reportPage=1;refresh();});
    $('#edRefresh').addEventListener('click',()=>refresh('replace'));
    root.addEventListener('click',event=>{
        const kpi=event.target.closest('[data-ed-metric]');if(kpi){window.RecordModal.open(url('/ExecutiveDashboard/Details',{metric:kpi.dataset.edMetric,page:1}));return;}
        const branch=event.target.closest('[data-ed-branch]');if(branch){$('#edBranch').value=branch.dataset.edBranch;template='';schedule='';reportPage=1;refresh();return;}
        const retry=event.target.closest('[data-ed-retry]');if(retry){loadGroup(retry.dataset.edRetry,revision);return;}
        const sorting=event.target.closest('[data-ed-sort]');if(sorting){sort={key:sorting.dataset.edSort,ascending:sort.key===sorting.dataset.edSort?!sort.ascending:true};$$('[data-ed-sort]').forEach(button=>button.closest('th').setAttribute('aria-sort',button===sorting?sort.ascending?'ascending':'descending':'none'));comparison();}
    });
    root.addEventListener('change',event=>{
        if(event.target.matches('[data-ed-group]')){const group=event.target.dataset.edGroup;if(event.target.checked){hidden.delete(group);if(group!=='comparison'&&!data.has(group))loadGroup(group,revision);}else hidden.add(group);applyVisibility();}
        if(event.target.id==='edTemplate'||event.target.id==='edSchedule'){template=$('#edTemplate').value;schedule=$('#edSchedule').value;reportPage=1;history('push');loadGroup('reports',revision);if(visible('alerts'))loadGroup('alerts',revision);}
    });
    $('#edPreferences').addEventListener('submit',async event=>{event.preventDefault();if(saving)return;saving=true;const status=$('#edPreferenceStatus'),button=event.target.querySelector('button[type=submit]');button.disabled=true;status.textContent='Đang lưu…';
        try{const payload=new FormData();for(const group of hidden)payload.append('Hidden',group);payload.set('RowVersion',state.rowVersion||'');payload.set('__RequestVerificationToken',event.target.querySelector('[name=__RequestVerificationToken]').value);
            const response=await fetch(root.dataset.saveUrl,{method:'POST',body:payload,credentials:'same-origin',cache:'no-store'});await responseOk(response);const result=await response.json();state.rowVersion=result.rowVersion;status.textContent='Đã lưu bố cục cho tài khoản của bạn.';
        }catch(error){status.textContent=error.message;}finally{saving=false;button.disabled=false;}
    });
    window.addEventListener('popstate',()=>{const query=new URLSearchParams(location.search);for(const name of ['from','to','branchId','departmentId'])form.elements[name].value=query.get(name)||(name==='from'||name==='to'?state.filter[name]:'')||'';template=query.get('templateId')||'';schedule=query.get('scheduleId')||'';reportPage=Number(query.get('page'))||1;$('#edPeriod').value='custom';refresh('none');});
    document.addEventListener('record-saved',()=>refresh('replace'));
    $('#edPeriod').value=location.search?'custom':'month';applyVisibility();refresh('replace');
})();
