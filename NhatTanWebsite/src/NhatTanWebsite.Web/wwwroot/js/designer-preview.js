'use strict';
(()=>{
    const body=document.body,workspace=document.querySelector('.preview-workspace'),dialog=document.getElementById('apply-dialog');
    const csrf=document.querySelector('#preview-csrf input[name=__RequestVerificationToken]').value;
    let applied=false,stale=false;
    const draftFrame=document.getElementById('draft-frame'),applyButton=document.getElementById('apply-draft');
    function viewingDraft(){try{const url=new URL(draftFrame.contentWindow.location.href);return url.origin===location.origin&&url.pathname===`/admin/designer/render/${body.dataset.pageId}`&&url.searchParams.get('mode')==='draft'&&url.searchParams.get('version')===body.dataset.version;}catch{return false;}}
    function checkDraft(){if(!applyButton||applied)return;const valid=viewingDraft();applyButton.disabled=!valid;const message=document.getElementById('preview-message');let blank=false;try{blank=draftFrame.contentWindow.location.href==='about:blank';}catch{}if(valid){message.hidden=true;}else if(!blank){message.hidden=false;message.textContent='Bạn đang kiểm tra liên kết. Chọn Bản nháp để quay lại đúng nội dung trước khi áp dụng.';}}
    draftFrame.addEventListener('load',checkDraft);
    if(applyButton)applyButton.disabled=true;
    setTimeout(checkDraft,0);
    document.querySelectorAll('[data-device]').forEach(button=>{if(button.tagName!=='BUTTON')return;button.addEventListener('click',()=>{workspace.dataset.device=button.dataset.device;document.querySelectorAll('button[data-device]').forEach(item=>item.classList.toggle('active',item===button));});});
    document.querySelectorAll('button[data-mode]').forEach(button=>button.addEventListener('click',()=>{
        const mode=button.dataset.mode;workspace.dataset.mode=mode;document.querySelector('.current-pane').hidden=mode==='draft';document.querySelector('.draft-pane').hidden=mode==='current';
        if(mode!=='current'&&!applied&&!viewingDraft())draftFrame.src=`/admin/designer/render/${body.dataset.pageId}?version=${body.dataset.version}&mode=draft`;
        document.querySelectorAll('button[data-mode]').forEach(item=>item.classList.toggle('active',item===button));
    }));
    document.getElementById('apply-draft')?.addEventListener('click',()=>dialog.showModal());
    document.getElementById('cancel-apply').addEventListener('click',()=>dialog.close());
    document.getElementById('reload-preview').addEventListener('click',()=>location.href='/admin/designer/preview/'+body.dataset.pageId);
    document.getElementById('confirm-apply').addEventListener('click',async event=>{
        const button=event.currentTarget,error=document.getElementById('apply-error');button.disabled=true;error.hidden=true;
        try{
            const response=await fetch(`/admin/designer/${body.dataset.pageId}/apply`,{method:'POST',headers:{'Content-Type':'application/json','RequestVerificationToken':csrf,'X-Requested-With':'XMLHttpRequest'},body:JSON.stringify({version:Number(body.dataset.version),fingerprint:body.dataset.fingerprint})});
            if(response.status===409){stale=true;document.getElementById('reload-preview').hidden=false;}
            if(!(response.headers.get('content-type')||'').includes('application/json'))throw new Error('Phiên đăng nhập hoặc quyền xuất bản chưa hợp lệ. Hãy mở lại CMS.');
            const result=await response.json();if(!response.ok)throw new Error(result.error||'Không thể áp dụng bản nháp.');
            if(window.BroadcastChannel){const channel=new BroadcastChannel('nt-designer-'+body.dataset.pageId);channel.postMessage({type:'published',version:result.version,previousVersion:Number(body.dataset.version),fingerprint:body.dataset.fingerprint});channel.close();}
            dialog.close();applied=true;body.dataset.version=String(result.version);document.getElementById('apply-draft').disabled=true;
            const message=document.getElementById('preview-message');message.hidden=false;message.textContent='Đã áp dụng bản nháp. Website đã được cập nhật.';
            document.querySelector('.preview-warning').textContent='Bản nháp này đã được xuất bản thành công.';
            document.getElementById('current-frame').src=`/admin/designer/render/${body.dataset.pageId}?version=${result.version}&mode=current`;
            const draft=document.getElementById('draft-frame');draft.src=`/admin/designer/render/${body.dataset.pageId}?version=${result.version}&mode=current`;
        }catch(problem){error.hidden=false;error.textContent=problem.message;}finally{button.disabled=stale;}
    });
})();
