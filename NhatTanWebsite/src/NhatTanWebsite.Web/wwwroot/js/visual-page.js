'use strict';
(()=>{
    const initialized=new WeakSet();
    const observed=new WeakSet();let fitTask=null;
    function fitFreeStages(){
        fitTask=null;
        [...document.querySelectorAll('.nt-page .nt-free-stage')].reverse().forEach(stage=>{
            const rect=stage.getBoundingClientRect(),style=getComputedStyle(stage);let bottom=rect.height;
            [...stage.children].forEach(child=>{if(child.classList.contains('nt-free-position')&&getComputedStyle(child).position==='absolute')bottom=Math.max(bottom,child.getBoundingClientRect().bottom-rect.top+(parseFloat(style.borderBottomWidth)||0));});
            if(bottom>rect.height+1){const extra=style.boxSizing==='border-box'?0:['paddingTop','paddingBottom','borderTopWidth','borderBottomWidth'].reduce((sum,key)=>sum+(parseFloat(style[key])||0),0);stage.style.minHeight=Math.ceil(bottom-extra)+'px';}
        });
    }
    const queueFit=()=>{if(fitTask===null)fitTask=requestAnimationFrame(fitFreeStages);};
    const sizeObserver=window.ResizeObserver?new ResizeObserver(queueFit):null;
    function init(root=document){
        root.querySelectorAll('.nt-page .nt-free-position').forEach(element=>{if(!observed.has(element)){observed.add(element);sizeObserver?.observe(element);}});queueFit();
        root.querySelectorAll('.nt-slideshow').forEach(show=>{
            if(initialized.has(show))return;initialized.add(show);
            const slides=[...show.querySelectorAll(':scope > .nt-slide')];if(!slides.length)return;
            let current=0;show.classList.add('nt-initialized');slides.forEach((slide,index)=>slide.classList.toggle('active',index===0));
            const move=delta=>{slides[current].classList.remove('active');current=(current+delta+slides.length)%slides.length;slides[current].classList.add('active');};
            const controls=document.createElement('div');controls.className='nt-slide-controls';
            for(const [label,text,delta] of [['Banner trước','←',-1],['Banner sau','→',1]]){const button=document.createElement('button');button.type='button';button.setAttribute('aria-label',label);button.textContent=text;button.addEventListener('click',()=>move(delta));controls.append(button);}show.append(controls);
            if(slides.length>1&&!matchMedia('(prefers-reduced-motion:reduce)').matches){const timer=setInterval(()=>{if(!show.isConnected){clearInterval(timer);return;}if(!document.hidden&&!show.matches(':hover'))move(1);},7000);}
        });
        root.querySelectorAll('.nt-tabs').forEach(tabs=>{
            if(initialized.has(tabs))return;initialized.add(tabs);tabs.classList.add('nt-initialized');
            const buttons=[...tabs.querySelectorAll('[data-nt-tab]')],panels=[...tabs.querySelectorAll('[data-nt-panel]')];
            const activate=key=>{buttons.forEach(button=>{const active=button.dataset.ntTab===key;button.classList.toggle('active',active);button.setAttribute('aria-selected',String(active));button.type='button';});panels.forEach(panel=>panel.classList.toggle('active',panel.dataset.ntPanel===key));};
            buttons.forEach(button=>button.addEventListener('click',()=>activate(button.dataset.ntTab)));if(buttons.length)activate(buttons[0].dataset.ntTab);
        });
    }
    if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',()=>init());else init();
    window.NhatTanComponents={init};
    window.addEventListener('resize',queueFit);document.addEventListener('load',queueFit,true);
})();
