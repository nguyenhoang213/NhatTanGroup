(() => {
    'use strict';
    const formats=new Set(['dd','MM','yyyy','yy','dd/MM','dd/MM/yyyy','MM/yyyy','yyyy-MM-dd','yyyy-MM','dd-MM-yyyy']);
    const defaults={Day:'{dd}/{MM}/{yyyy}',Week:'{start:dd/MM}–{end:dd/MM/yyyy}',Month:'Tháng {MM}/{yyyy}',Quarter:'Quý {Q}/{yyyy}',Year:'{yyyy}'};
    const utc=(y,m,d)=>new Date(Date.UTC(y,m,d));
    const shift=(date,days)=>new Date(date.getTime()+days*86400000);
    const pad=n=>String(n).padStart(2,'0');
    function dateText(date,format){return format.replace(/yyyy|yy|dd|MM/g,token=>({yyyy:String(date.getUTCFullYear()),yy:pad(date.getUTCFullYear()%100),dd:pad(date.getUTCDate()),MM:pad(date.getUTCMonth()+1)})[token]);}
    function period(date,unit,offset){
        const y=date.getUTCFullYear(),m=date.getUTCMonth();let start,end;
        if(unit==='Day')start=shift(date,offset);
        else if(unit==='Week')start=shift(date,-(date.getUTCDay()+6)%7+offset*7);
        else if(unit==='Month')start=utc(y,m+offset,1);
        else if(unit==='Quarter')start=utc(y,Math.floor(m/3)*3+offset*3,1);
        else start=utc(y+offset,0,1);
        end=unit==='Week'?shift(start,6):unit==='Month'?shift(utc(start.getUTCFullYear(),start.getUTCMonth()+1,1),-1):unit==='Quarter'?shift(utc(start.getUTCFullYear(),start.getUTCMonth()+3,1),-1):unit==='Year'?shift(utc(start.getUTCFullYear()+1,0,1),-1):start;
        return {start,end};
    }
    function render(format,start,end){
        if(!format || format.length>100 || /[<>\r\n]/.test(format))throw Error('Định dạng dài tối đa 100 ký tự, không dùng thẻ HTML hoặc xuống dòng.');
        const pattern=formats.has(format)?'{'+format+'}':format;
        const tokenPattern=/\{([^{}]+)\}/g;
        const matches=[...pattern.matchAll(tokenPattern)];
        if(!matches.length || /[{}]/.test(pattern.replace(tokenPattern,'')))throw Error('Nhập mã ngày như {dd}/{MM}/{yyyy}.');
        const thursday=shift(start,4-(start.getUTCDay()||7));
        const weekYear=thursday.getUTCFullYear();
        const week=Math.ceil(((thursday-utc(weekYear,0,1))/86400000+1)/7);
        return pattern.replace(tokenPattern,(_,token)=>{
            if(token==='ww')return pad(week);
            if(token==='weekYear')return String(weekYear);
            if(token==='Q')return String(Math.floor(start.getUTCMonth()/3)+1);
            const parts=token.split(':');
            if(parts.length>2 || parts.length===2 && !['start','end'].includes(parts[0]) || !formats.has(parts.at(-1)))throw Error('Mã ngày không hợp lệ: {'+token+'}.');
            return dateText(parts.length===2&&parts[0]==='end'?end:start,parts.at(-1));
        });
    }
    function refresh(form){
        const block=form.querySelector('[data-recurring-title]');if(!block)return;
        const unit=form.elements.TitlePeriodUnit.value,enabled=unit!=='None';
        const choice=block.querySelector('[data-recurring-title-format-choice]'),input=form.elements.TitleDateFormat;
        if(form.dataset.titleUnit && form.dataset.titleUnit!==unit && (form.dataset.titleUnit==='None'||input.value===defaults[form.dataset.titleUnit]) && defaults[unit])choice.value=defaults[unit];
        form.dataset.titleUnit=unit;
        const offsetChoice=block.querySelector('[data-recurring-title-offset-choice]'),offset=form.elements.TitlePeriodOffset;
        if(offsetChoice.value!=='custom')offset.value=offsetChoice.value;
        if(choice.value!=='custom')input.value=choice.value;
        block.querySelectorAll('[data-recurring-title-options]').forEach(label=>label.hidden=!enabled);
        block.querySelector('[data-recurring-title-custom-offset]').hidden=!enabled||offsetChoice.value!=='custom';
        block.querySelector('[data-recurring-title-custom-format]').hidden=!enabled||choice.value!=='custom';
        const error=block.querySelector('[data-recurring-title-error]'),example=block.querySelector('[data-recurring-title-example]'),anchor=block.querySelector('[data-recurring-title-anchor]');
        error.textContent='';input.setCustomValidity('');offset.setCustomValidity('');
        const name=form.elements.Name.value.trim()||'Tên công việc';example.textContent=name;
        const dateValue=form.elements.StartDate.value;
        anchor.textContent=enabled&&dateValue?'Ví dụ kỳ ngày '+dateValue.split('-').reverse().join('/')+':':'Tên công việc khi sinh:';
        if(!enabled||!dateValue)return;
        try{
            const count=Number(offset.value);
            if(!offset.value.trim()||!Number.isInteger(count)||count < -120||count>120){offset.setCustomValidity('Nhập số nguyên từ -120 đến 120.');throw Error('Nhập số kỳ dịch chuyển từ -120 đến 120.');}
            const [y,m,d]=dateValue.split('-').map(Number),dates=period(utc(y,m-1,d),unit,count);
            example.textContent=name+' · '+render(input.value,dates.start,dates.end);
        }catch(reason){error.textContent=reason.message;if(!offset.validationMessage)input.setCustomValidity(reason.message);}
    }
    window.workRecurringTitle={refresh};
    for(const type of ['input','change'])document.addEventListener(type,event=>{
        const form=event.target.closest('#wmRecurringForm');
        if(form && (event.target.closest('[data-recurring-title]') || ['Name','StartDate'].includes(event.target.name)))refresh(form);
    });
    document.addEventListener('work-tools-updated',()=>{const form=document.querySelector('#wmRecurringForm');if(form)refresh(form);});
    const form=document.querySelector('#wmRecurringForm');if(form)refresh(form);
})();
