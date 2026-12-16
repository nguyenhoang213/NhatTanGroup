'use strict';
document.querySelectorAll('.nt-about figure img').forEach(image=>{
    const unavailable=()=>{
        if(image.parentElement.classList.contains('nta-image-unavailable'))return;
        image.hidden=true;
        image.parentElement.classList.add('nta-image-unavailable');
        const label=document.createElement('span');label.className='nta-image-message';
        label.textContent=document.documentElement.lang==='vi'?'Hình ảnh đang cập nhật':'Photography coming soon';
        image.parentElement.append(label);
    };
    image.addEventListener('error',unavailable,{once:true});
    if(image.complete&&image.naturalWidth===0)unavailable();
});
const toggle=document.querySelector('.menu-toggle');
const nav=document.getElementById('primary-navigation');
function closeMenu(){nav?.classList.remove('open');toggle?.setAttribute('aria-expanded','false');toggle?.focus();}
toggle?.addEventListener('click',()=>{const open=nav.classList.toggle('open');toggle.setAttribute('aria-expanded',String(open));if(open)nav.querySelector('button,a')?.focus();});
document.querySelector('.drawer-close')?.addEventListener('click',closeMenu);
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&nav?.classList.contains('open'))closeMenu();if(e.key==='Tab'&&nav?.classList.contains('open')){const els=[...nav.querySelectorAll('a,button')].filter(x=>x.getClientRects().length);if(e.shiftKey&&document.activeElement===els[0]){e.preventDefault();els.at(-1).focus();}else if(!e.shiftKey&&document.activeElement===els.at(-1)){e.preventDefault();els[0].focus();}}});
document.querySelectorAll('.submenu-toggle').forEach(button=>button.addEventListener('click',()=>{const open=button.parentElement.classList.toggle('open');button.setAttribute('aria-expanded',String(open));}));
document.querySelectorAll('[data-carousel]').forEach(carousel=>{const slides=[...carousel.querySelectorAll('img')];if(!slides.length)return;let index=0;slides[0].classList.add('active');const next=()=>{slides[index].classList.remove('active');index=(index+1)%slides.length;slides[index].classList.add('active');};carousel.closest('section').querySelector('.carousel-next')?.addEventListener('click',next);if(slides.length>1&&!matchMedia('(prefers-reduced-motion:reduce)').matches){setInterval(()=>{if(!document.hidden)next();},7000);}});
document.querySelector('[data-share]')?.addEventListener('click',async e=>{try{await navigator.clipboard.writeText(location.href);e.target.textContent='Đã sao chép';}catch{e.target.textContent='Hãy sao chép URL trên thanh địa chỉ';}});
const analyticsId=document.querySelector('meta[name=analytics-id]')?.content;
if(analyticsId&&/^G-[A-Z0-9]{4,20}$/.test(analyticsId)){window.dataLayer=window.dataLayer||[];const gtag=function(){window.dataLayer.push(arguments);};gtag('js',new Date());gtag('config',analyticsId);const script=document.createElement('script');script.async=true;script.src='https://www.googletagmanager.com/gtag/js?id='+encodeURIComponent(analyticsId);document.head.append(script);}

