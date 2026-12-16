'use strict';
function node(tag,props={},text){const el=document.createElement(tag);Object.assign(el,props);if(text!==undefined)el.textContent=text;return el;}
function richEditor(source){
    const toolbar=node('div',{className:'rich-toolbar',role:'toolbar'}),surface=node('div',{className:'rich-surface',contentEditable:'true',role:'textbox'});surface.setAttribute('aria-multiline','true');surface.setAttribute('aria-label','Nội dung có định dạng');
    // Source is sanitized on every server save; browser content is never trusted by the server.
    const parsed=new DOMParser().parseFromString(source.value,'text/html');
    const allowed=new Set(['P','BR','STRONG','EM','UL','OL','LI','H2','H3','H4','BLOCKQUOTE','A']);
    const copy=(from,to)=>{for(const child of from.childNodes){if(child.nodeType===Node.TEXT_NODE){to.append(document.createTextNode(child.textContent));continue;}if(child.nodeType!==Node.ELEMENT_NODE)continue;if(!allowed.has(child.tagName)){to.append(document.createTextNode(child.textContent));continue;}const clean=document.createElement(child.tagName.toLowerCase());if(child.tagName==='A'&&/^(https?:\/\/|\/(?!\/))/.test(child.getAttribute('href')||''))clean.setAttribute('href',child.getAttribute('href'));copy(child,clean);to.append(clean);}};
    copy(parsed.body,surface);source.hidden=true;source.before(toolbar,surface);
    const sync=()=>{source.value=surface.innerHTML;source.dispatchEvent(new Event('input'));};
    for(const [label,command,arg] of [['B','bold',null],['I','italic',null],['H2','formatBlock','h2'],['H3','formatBlock','h3'],['¶','formatBlock','p'],['•','insertUnorderedList',null],['1.','insertOrderedList',null],['↗','createLink',null],['Bỏ định dạng','removeFormat',null]]){
        const b=node('button',{type:'button'},label);b.setAttribute('aria-label',label);b.addEventListener('mousedown',e=>e.preventDefault());b.addEventListener('click',()=>{let value=arg;if(command==='createLink'){value=prompt('Liên kết (https:// hoặc /đường-dẫn)');if(!value||!(/^(https?:\/\/|\/(?!\/))/.test(value)))return;}surface.focus();document.execCommand(command,false,value);sync();});toolbar.append(b);
    }
    surface.addEventListener('input',sync);surface.addEventListener('paste',e=>{e.preventDefault();document.execCommand('insertText',false,e.clipboardData.getData('text/plain'));sync();});
    return {surface,sync};
}
document.querySelectorAll('[data-rich-editor]').forEach(richEditor);
const builder=document.getElementById('section-builder'),data=document.getElementById('sections-json');
if(builder){
    const types=JSON.parse(builder.dataset.types),media=JSON.parse(builder.dataset.media);let sections=JSON.parse(data.value||'[]');let dragged=null;
    function sync(){data.value=JSON.stringify(sections);}
    function field(parent,label,key,obj,{options,type='text',rich=false}={}){
        const id='f-'+crypto.randomUUID(),lab=node('label',{htmlFor:id},label);let input;
        if(options){input=node('select',{id});for(const [value,text] of options)input.append(node('option',{value,selected:String(obj[key]??'')===String(value)},text));}
        else input=node(type==='textarea'?'textarea':'input',{id,...(type==='textarea'?{rows:3}:{type}),value:obj[key]??''});
        input.addEventListener('input',()=>{obj[key]=type==='checkbox'?input.checked:input.value;sync();});parent.append(lab,input);if(rich)richEditor(input);return input;
    }
    const imageOptions=[['','Chưa chọn'],...media.map(x=>[x.Id,x.Name])];
    const fresh=type=>({Id:crypto.randomUUID(),Type:type,Visible:true,Title:'',Eyebrow:'',Body:'',ImageId:null,Images:[],Background:'cream',Align:'left',Spacing:'normal',Layout:'standard',ButtonText:'',ButtonUrl:'',VideoUrl:'',MapQuery:'',Entries:[]});
    function render(){builder.replaceChildren();sections.forEach((s,index)=>{
        const block=node('details',{className:'builder-block'+(!s.Visible?' section-hidden':'')});block.dataset.id=s.Id;const summary=node('summary'),handle=node('span',{className:'drag-handle',draggable:true,title:'Kéo để đổi thứ tự'},'⠿'),name=node('strong',{className:'builder-title'},`${String(index+1).padStart(2,'0')} · ${types[s.Type]}${s.Title?' — '+s.Title:''}`),controls=node('span',{className:'builder-controls'});
        for(const [text,label,action] of [['↑','Di chuyển lên',()=>{if(index>0)[sections[index-1],sections[index]]=[sections[index],sections[index-1]];}],['↓','Di chuyển xuống',()=>{if(index<sections.length-1)[sections[index+1],sections[index]]=[sections[index],sections[index+1]];}],[s.Visible?'Ẩn':'Hiện','Ẩn hoặc hiện section',()=>s.Visible=!s.Visible],['Nhân bản','Nhân bản section',()=>{const copy=structuredClone(s);copy.Id=crypto.randomUUID();sections.splice(index+1,0,copy);}],['Xóa','Xóa section',()=>{if(confirm('Xóa section này khỏi bản nháp?'))sections.splice(index,1);}]] ){
            const b=node('button',{type:'button'},text);b.setAttribute('aria-label',label);b.addEventListener('click',e=>{e.preventDefault();action();sync();render();});controls.append(b);
        }
        summary.append(handle,name,controls);block.append(summary);const fields=node('div',{className:'block-fields'});block.append(fields);
        field(fields,'Tiêu đề','Title',s);field(fields,'Dòng giới thiệu nhỏ','Eyebrow',s);field(fields,'Nội dung','Body',s,{type:'textarea',rich:true});
        if(['hero','split','image','cta'].includes(s.Type))field(fields,'Hình ảnh','ImageId',s,{options:imageOptions}).addEventListener('change',e=>{s.ImageId=e.target.value||null;sync();});
        if(['hero','gallery'].includes(s.Type)){const selected=new Set(s.Images??[]);const picker=field(fields,'Chọn nhiều ảnh (Ctrl/⌘ + click)','_images',{}, {options:media.map(x=>[x.Id,x.Name])});picker.multiple=true;picker.size=5;[...picker.options].forEach(o=>o.selected=selected.has(o.value));picker.addEventListener('change',()=>{s.Images=[...picker.selectedOptions].map(o=>o.value);sync();});}
        if(['hero','video'].includes(s.Type))field(fields,'URL video (HTTPS hoặc đường dẫn nội bộ)','VideoUrl',s);
        if(s.Type==='map')field(fields,'Địa chỉ tìm trên Google Maps','MapQuery',s);
        const row=node('div',{className:'builder-row'});fields.append(row);const col1=node('div'),col2=node('div');row.append(col1,col2);
        field(col1,'Nền','Background',s,{options:[['cream','Kem'],['white','Trắng'],['dark','Đen'],['red','Đỏ thương hiệu']]});field(col2,'Căn lề','Align',s,{options:[['left','Trái'],['center','Giữa'],['right','Phải']]});
        field(col1,'Khoảng cách','Spacing',s,{options:[['compact','Gọn'],['normal','Tiêu chuẩn'],['large','Rộng']]});field(col2,'Bố cục','Layout',s,{options:[['standard','Tiêu chuẩn'],['reverse','Đảo cột'],['wide','Toàn chiều rộng']]});
        field(fields,'Nhãn nút','ButtonText',s);field(fields,'Liên kết nút','ButtonUrl',s);
        if(['stats','timeline'].includes(s.Type)){
            const entries=node('div');fields.append(entries);function renderEntries(){entries.replaceChildren();(s.Entries??=[]).forEach((entry,i)=>{const row=node('div',{className:'entry-row'});field(row,s.Type==='stats'?'Số liệu':'Mốc thời gian','Value',entry);field(row,'Nhãn','Label',entry);if(s.Type==='timeline')field(row,'Mô tả','Text',entry,{type:'textarea'});const up=node('button',{type:'button',className:'button'},'↑'),down=node('button',{type:'button',className:'button'},'↓'),del=node('button',{type:'button',className:'button danger'},'Xóa mục');up.onclick=()=>{if(i>0)[s.Entries[i-1],s.Entries[i]]=[s.Entries[i],s.Entries[i-1]];sync();renderEntries();};down.onclick=()=>{if(i<s.Entries.length-1)[s.Entries[i+1],s.Entries[i]]=[s.Entries[i],s.Entries[i+1]];sync();renderEntries();};del.onclick=()=>{s.Entries.splice(i,1);sync();renderEntries();};row.append(up,down,del);entries.append(row);});}renderEntries();const add=node('button',{type:'button',className:'button'},'+ Thêm mục');add.onclick=()=>{s.Entries.push({Value:'',Label:'',Text:''});sync();renderEntries();};fields.append(add);
        }
        handle.addEventListener('click',e=>e.preventDefault());handle.addEventListener('dragstart',e=>{e.stopPropagation();dragged=s.Id;block.classList.add('dragging');e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain',s.Id);});handle.addEventListener('dragend',()=>{dragged=null;block.classList.remove('dragging');});block.addEventListener('dragover',e=>{if(dragged){e.preventDefault();e.dataTransfer.dropEffect='move';block.classList.add('drag-over');}});block.addEventListener('dragleave',()=>block.classList.remove('drag-over'));block.addEventListener('drop',e=>{e.preventDefault();const from=sections.findIndex(x=>x.Id===(dragged||e.dataTransfer.getData('text/plain'))),to=sections.findIndex(x=>x.Id===s.Id);if(from>=0&&to>=0&&from!==to){const [entry]=sections.splice(from,1);sections.splice(to,0,entry);sync();render();}});builder.append(block);
    });}
    document.getElementById('add-section').onclick=()=>{if(sections.length>=60){alert('Tối đa 60 section.');return;}sections.push(fresh(document.getElementById('section-type').value));sync();render();builder.lastElementChild.open=true;builder.lastElementChild.scrollIntoView({block:'center'});};
    document.getElementById('content-form').addEventListener('submit',sync);render();
}
const navBuilder=document.getElementById('navigation-builder'),navData=document.getElementById('links-json');
if(navBuilder){
    const links=JSON.parse(navData.value||'[]'),sync=()=>navData.value=JSON.stringify(links);let navDragged=null;
    const nestedHeight=item=>1+Math.max(0,...(item.Children||[]).map(nestedHeight));
    const contains=(item,target)=>item===target||(item.Children||[]).some(child=>contains(child,target));
    function move(target,index,depth,parentItem=null){
        if(!navDragged||parentItem&&contains(navDragged.item,parentItem)||depth+nestedHeight(navDragged.item)>3)return;
        const origin=navDragged.items.indexOf(navDragged.item);if(origin<0)return;
        navDragged.items.splice(origin,1);if(target===navDragged.items&&origin<index)index--;
        target.splice(Math.max(0,index),0,navDragged.item);navDragged=null;sync();draw(navBuilder,links,0);
    }
    function draw(parent,items,depth){
        parent.replaceChildren();items.forEach((item,i)=>{
            const row=node('div',{className:'nav-entry'}),handle=node('span',{className:'nav-drag-handle',draggable:true,title:'Kéo để sắp xếp menu'},'⠿');
            handle.setAttribute('role','button');handle.setAttribute('aria-label','Kéo sắp xếp '+(item.Label||'mục menu'));handle.tabIndex=0;
            handle.ondragstart=event=>{event.stopPropagation();navDragged={item,items};event.dataTransfer.effectAllowed='move';event.dataTransfer.setData('text/plain','nhat-tan-menu');row.classList.add('nav-dragging');};
            handle.ondragend=()=>{navDragged=null;document.querySelectorAll('.nav-drag-over').forEach(element=>element.classList.remove('nav-drag-over'));row.classList.remove('nav-dragging');};row.append(handle);
            for(const[key,label]of[['Label','Tên hiển thị'],['Url','Liên kết']]){const id=crypto.randomUUID(),input=node('input',{id,value:item[key]});input.oninput=()=>{item[key]=input.value;sync();};row.append(node('label',{htmlFor:id},label),input);}
            row.ondragover=event=>{if(navDragged&&navDragged.item!==item){event.preventDefault();event.stopPropagation();row.classList.add('nav-drag-over');}};
            row.ondragleave=event=>{if(!row.contains(event.relatedTarget))row.classList.remove('nav-drag-over');};
            row.ondrop=event=>{event.preventDefault();event.stopPropagation();row.classList.remove('nav-drag-over');if(!navDragged||navDragged.item===item)return;const middle=row.getBoundingClientRect().top+row.getBoundingClientRect().height/2;move(items,i+(event.clientY>middle?1:0),depth);};
            const children=node('div',{className:'nav-children'});row.append(children);
            if(depth<2){
                const drop=node('div',{className:'nav-child-drop'},'Thả vào đây để tạo mục con');
                drop.ondragover=event=>{if(navDragged&&!contains(navDragged.item,item)){event.preventDefault();event.stopPropagation();drop.classList.add('nav-drag-over');}};
                drop.ondragleave=()=>drop.classList.remove('nav-drag-over');drop.ondrop=event=>{event.preventDefault();event.stopPropagation();move(item.Children??=[],item.Children.length,depth+1,item);};row.append(drop);
                const add=node('button',{type:'button',className:'button'},'+ Mục con');add.onclick=()=>{(item.Children??=[]).push({Label:'',Url:'',Children:[]});sync();draw(navBuilder,links,0);};row.append(add);
            }
            for(const[label,action]of[['↑',()=>{if(i>0)[items[i-1],items[i]]=[items[i],items[i-1]];}],['↓',()=>{if(i<items.length-1)[items[i+1],items[i]]=[items[i],items[i+1]];}],['Xóa',()=>items.splice(i,1)]]){const button=node('button',{type:'button',className:'button'},label);button.onclick=()=>{action();sync();draw(navBuilder,links,0);};row.append(button);}
            draw(children,item.Children??=[],depth+1);parent.append(row);
        });
    }
    document.getElementById('add-nav').onclick=()=>{links.push({Label:'',Url:'',Children:[]});sync();draw(navBuilder,links,0);};draw(navBuilder,links,0);
}
