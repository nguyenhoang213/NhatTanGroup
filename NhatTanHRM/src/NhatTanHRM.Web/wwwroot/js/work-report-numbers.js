(() => {
    'use strict';
    if(window.workReportNumbers)return;
    function format(raw,percent=false){
        if(!raw)return '';
        const [integer,fraction]=raw.split('.');
        const grouped=integer.replace(/\B(?=(\d{3})+(?!\d))/g,',');
        return grouped+(fraction!==undefined?'.'+fraction:'')+(percent?'%':'');
    }
    function sync(input,blur=false){
        const source=input.value.trim().replaceAll(',','').replace(/%$/,'').trim();
        let error='';
        if(source && !/^-?\d+(\.\d*)?$/.test(source))error='Chỉ nhập số; dùng dấu chấm cho phần thập phân.';
        const value=Number(source),precision=input.dataset.numberPrecision;
        if(!error && source){
            if(!Number.isFinite(value) || Math.abs(value)>1e15)error='Số vượt giới hạn cho phép.';
            else if(input.dataset.numberMin && value<Number(input.dataset.numberMin))error='Giá trị tối thiểu: '+format(input.dataset.numberMin);
            else if(input.dataset.numberMax && value>Number(input.dataset.numberMax))error='Giá trị tối đa: '+format(input.dataset.numberMax);
            else if(precision && (source.split('.')[1]||'').length>Number(precision))error='Chỉ nhập tối đa '+precision+' chữ số thập phân.';
        }
        input.setCustomValidity(error);
        input.setAttribute('aria-invalid',String(!!error));
        const raw=input.dataset.numberTarget?input.form?.querySelector('#'+CSS.escape(input.dataset.numberTarget)):null;
        if(raw)raw.value=error?'':source.replace(/\.$/,'');
        if(!error){
            const before=input.value.slice(0,input.selectionStart??0).replaceAll(',','').replace('%','').length;
            input.value=format(source,blur && input.dataset.numberPercent==='true');
            if(!blur && document.activeElement===input){let chars=0,at=0;while(at<input.value.length&&chars<before){if(input.value[at]!==',')chars++;at++;}input.setSelectionRange(at,at);}
        }
        let feedback=input.nextElementSibling;
        if(!feedback?.hasAttribute('data-number-feedback')){feedback=document.createElement('small');feedback.className='text-danger d-block';feedback.dataset.numberFeedback='';input.after(feedback);}
        feedback.textContent=error;
    }
    function initialize(root){for(const input of root.querySelectorAll('[data-report-number]:not([data-number-ready])')){input.dataset.numberReady='';sync(input,true);}for(const output of root.querySelectorAll('[data-report-number-display]:not([data-number-ready])')){output.dataset.numberReady='';const value=output.textContent.trim();if(/^-?\d+(\.\d+)?$/.test(value))output.textContent=format(value,output.dataset.numberPercent==='true');}}
    document.addEventListener('input',event=>{if(event.target.matches('[data-report-number]'))sync(event.target);});
    document.addEventListener('focusout',event=>{if(event.target.matches('[data-report-number]'))sync(event.target,true);});
    document.addEventListener('submit',event=>{for(const input of event.target.querySelectorAll('[data-report-number]')){sync(input,true);if(input.validity.customError){event.preventDefault();event.stopImmediatePropagation();input.reportValidity();return;}}},true);
    initialize(document);new MutationObserver(()=>initialize(document)).observe(document.documentElement,{childList:true,subtree:true});
    window.workReportNumbers={format,sync};
})();
