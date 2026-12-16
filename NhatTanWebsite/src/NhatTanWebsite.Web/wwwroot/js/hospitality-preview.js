'use strict';
(()=>{
    const button=document.getElementById('prepare-cms-draft');
    if(!button)return;
    const vi=button.dataset.language==='vi',language=vi?'vi':'en';
    const module=['home','menus','layouts'].includes(button.dataset.module)?button.dataset.module:'pages';
    const sharedSlot=button.dataset.slug==='footer'?'footer':'header';
    const systemSlot=['sectors','brands','news','jobs','contact'].includes(button.dataset.slug)?button.dataset.slug:'brands';
    const design=module==='menus'?sharedSlot:module==='layouts'?'layout-'+systemSlot:module==='home'?'home':'hospitality';
    const slug=module==='menus'?sharedSlot:module==='layouts'?systemSlot:module==='home'?'home':'gioi-thieu';
    const status=document.getElementById('cms-import-status');
    const t=(vn,en)=>vi?vn:en;
    const parse=html=>new DOMParser().parseFromString(html,'text/html');
    class LoginRequired extends Error{}
    async function request(url,options){
        const response=await fetch(url,{credentials:'same-origin',...options});
        if(new URL(response.url).pathname.startsWith('/admin/account/login'))throw new LoginRequired();
        if(!response.ok){
            let error;try{error=(await response.json()).error;}catch{}
            throw new Error(error||t('CMS chưa cho phép thao tác này. Hãy kiểm tra quyền và thử lại.','The CMS did not allow this action. Check your permissions and retry.'));
        }
        return response;
    }
    function csrf(doc,selector){
        const token=doc.querySelector(selector+' input[name="__RequestVerificationToken"]')?.value;
        if(!token)throw new Error(t('Không lấy được phiên làm việc CMS. Hãy đăng nhập lại.','Could not load the CMS session. Sign in again.'));
        return token;
    }
    button.addEventListener('click',async()=>{
        // The existing Development host requires its secure authentication cookie.
        if(location.protocol==='http:'&&location.port==='5240'&&['localhost','127.0.0.1'].includes(location.hostname)){
            const secure=new URL(location.href);secure.protocol='https:';secure.hostname='localhost';secure.port='7240';location.assign(secure.href);return;
        }
        button.disabled=true;
        status.textContent=t('Đang chuẩn bị bản nháp trong CMS…','Preparing the CMS draft…');
        try{
            const payload=await (await request('/preview/'+design+'-'+language+'.json')).json();
            const marker=module==='menus'?(sharedSlot==='footer'?'site-footer':'site-header'):module==='layouts'?'hospitality-heading':module==='home'?'nt-home':'nta-hotels';
            if(payload.language!==language||payload.slug!==slug||(payload.module||'pages')!==module||!payload.page?.html?.includes(marker))throw new Error(t('Thiết kế không hợp lệ. Hãy tải lại bản xem trước.','Invalid design. Reload the preview.'));
            if(payload.requiresIsolatedStudio){
                const response=await fetch('/admin/designer/capabilities',{credentials:'same-origin'});
                if(new URL(response.url).pathname.startsWith('/admin/account/login'))throw new LoginRequired();
                let capability;try{capability=await response.json();}catch{}
                if(!response.ok||!capability?.isolatedStudio)throw new Error(t('Cần khởi động lại bản local đã cập nhật để mở Studio riêng cho từng phần.','Restart the updated local application to use isolated Studio designs.'));
            }
            const listing=parse(await (await request('/admin/content?module='+module+'&language='+language)).text());
            const ids=[...new Set([...listing.querySelectorAll('a[href^="/admin/designer/"]')].map(a=>a.getAttribute('href').split('/').pop()).filter(id=>/^[0-9a-f-]{36}$/i.test(id)))];
            const matches=[];
            for(const id of ids){
                const data=await (await request('/admin/designer/'+id+'/data')).json();
                if(data.module===module&&data.language===language&&data.slug===slug)matches.push(data);
            }
            if(matches.length>1)throw new Error(t('Có nhiều trang trùng nhau. Hãy chọn đúng trang trong CMS.','Multiple matching pages exist. Select the correct page in the CMS.'));
            let data=matches[0],editor;
            if(!data){
                const newPage=await request('/admin/designer/new?module='+module+'&language='+language);
                const form=parse(await newPage.text());
                const existingId=new URL(newPage.url).pathname.split('/').pop();
                let created;
                if(/^[0-9a-f-]{36}$/i.test(existingId)){
                    editor=form;
                    data=await (await request('/admin/designer/'+existingId+'/data')).json();
                }else{
                const fields=new URLSearchParams({__RequestVerificationToken:csrf(form,'form[action="/admin/designer/create"]'),module,language,title:payload.title,slug:payload.slug});
                created=await request('/admin/designer/create',{method:'POST',body:fields});
                const id=new URL(created.url).pathname.split('/').pop();
                if(!/^[0-9a-f-]{36}$/i.test(id))throw new Error(t('Chưa tạo được trang nội dung.','Could not create the page.'));
                editor=parse(await created.text());
                data=await (await request('/admin/designer/'+id+'/data')).json();
                }
            }
            if(data.module!==module||data.language!==language||data.slug!==slug)throw new Error(t('Trang trong CMS không khớp với thiết kế.','The CMS page does not match this design.'));
            if(!data.canPublish)throw new Error(t('Tài khoản cần quyền xuất bản nội dung để áp dụng.','Your account needs publication permission to apply this design.'));
            if(!editor)editor=parse(await (await request('/admin/designer/'+data.id)).text());
            const response=await request('/admin/designer/'+data.id+'/save',{
                method:'POST',headers:{'Content-Type':'application/json','RequestVerificationToken':csrf(editor,'#designer-csrf')},
                body:JSON.stringify({version:data.version,title:payload.title,slug:payload.slug,page:payload.page})
            });
            const saved=await response.json();
            const preview=new URL(saved.previewUrl,location.origin);
            if(preview.origin!==location.origin||!preview.pathname.startsWith('/admin/designer/preview/'))throw new Error(t('Liên kết xem trước không hợp lệ.','Invalid preview link.'));
            location.assign(preview.pathname+preview.search);
        }catch(error){
            if(error instanceof LoginRequired){
                location.assign('/admin/account/login?ReturnUrl='+encodeURIComponent(location.pathname));return;
            }
            status.textContent=error.message;
        }finally{button.disabled=false;}
    });
})();
