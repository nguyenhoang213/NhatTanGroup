(() => {
    'use strict';
    const names = ['Ngón cái tay trái','Ngón trỏ tay trái','Ngón giữa tay trái','Ngón áp út tay trái','Ngón út tay trái','Ngón cái tay phải','Ngón trỏ tay phải','Ngón giữa tay phải','Ngón áp út tay phải','Ngón út tay phải'];
    const biometricName = slot => slot===0?'Khuôn mặt':names[slot-1];
    const titles = {Queued:'Đang chờ Worker',Running:'Đang kiểm tra thiết bị',WaitingForFinger:'Đang chờ đặt ngón tay',Captured:'Thu thập thành công',Saving:'Đang lưu và đăng ký',Verifying:'Đang xác nhận trên thiết bị',Completed:'Đã hoàn tất',Partial:'Đã lấy một phần · Cần đối chiếu',Failed:'Thao tác chưa thành công',Cancelled:'Đã xác nhận kết thúc phiên thu',StopUnconfirmed:'Chưa xác nhận cảm biến đã dừng',StoppedByOperator:'Đã xác nhận kết thúc tại máy',OverwriteConfirmationRequired:'Cần xác nhận ghi đè',VerificationRequired:'Chưa xác nhận trên thiết bị',Expired:'Đã hết hạn',Discarded:'Đã loại bỏ mẫu'};
    const syncTitles = {Synced:'Đã xác nhận',Outdated:'Cần cập nhật',Applying:'Đang ghi',Deleting:'Đang xóa',Deleted:'Đã xóa',DeviceCleared:'Đã xóa trên máy test',NeverApplied:'Chưa từng nhận mẫu',ReplacedExternally:'Đã giữ nguyên mẫu khác trên máy',Pending:'Chờ đồng bộ',WaitingForDevice:'Chờ máy online',Conflict:'Có mẫu khác',Incompatible:'Không tương thích',VerificationRequired:'Cần đối chiếu'};
    const date = value => value ? new Intl.DateTimeFormat('vi-VN',{dateStyle:'short',timeStyle:'short',timeZone:'Asia/Ho_Chi_Minh'}).format(new Date(value)) : '—';
    function node(tag,text,css) { const element=document.createElement(tag); if(text!==undefined)element.textContent=text; if(css)element.className=css; return element; }
    function initialize(fragment) {
        fragment.querySelectorAll('[data-employee-profile]').forEach(profile => {
            const root=profile.querySelector('[data-biometrics]'); if(!root || root.dataset.mounted)return; root.dataset.mounted='1';
            const employeeId=Number(root.dataset.employeeId), base=root.dataset.base;
            const q=selector=>root.querySelector(selector), qa=selector=>[...root.querySelectorAll(selector)];
            const captureDialog=q('[data-bio-capture]'), syncDialog=q('[data-bio-sync-dialog]'), logDialog=q('[data-bio-log-dialog]');
            let data=null, slot=1, job=null, captureBusy=false, syncBusy=false, loading=null, dead=false, selectedDevice=null;
            let syncFailures=[], syncRequests=new Map(), lastCaptureRequest=null, probing=false;
            const replacementInspections=new Map(), replacementRequests=new Map();
            const replaceUsersButton=node('button','Thay nhân viên trên máy','btn btn-outline-danger');
            replaceUsersButton.type='button';replaceUsersButton.dataset.bioReplaceUsers='';replaceUsersButton.hidden=true;
            q('[data-bio-sync-start]').before(replaceUsersButton);
            const removing=new Set();
            const records=()=>data?[...data.fingerprints,...(data.face?[data.face]:[])]:[];
            const recordForSlot=n=>n===0?data?.face:data?.fingerprints.find(f=>f.fingerSlot===n);
            const captures=d=>slot===0?d.faceCaptureSupported:d.captureSupported;
            const compatible=(f,d)=>!f||!d.capabilityFresh||(f.fingerSlot===0?d.faceEnrollmentSupported&&(f.dataFormat==='FaceJpeg'||f.compatibilityKey===d.compatibilityKey):d.enrollmentSupported&&f.compatibilityKey.split('/')[0].toLowerCase()===(d.model||'').toLowerCase()&&f.fingerSlot>=d.fingerMin&&f.fingerSlot<=d.fingerMax);
            const token=q('[name=__RequestVerificationToken]').value;
            function showError(error,target='[data-bio-error]') { const area=q(target); area.textContent=error?.message||String(error);area.hidden=false; }
            function clearError(target='[data-bio-error]'){q(target).hidden=true;}
            async function api(action,body,query={}) {
                if(!root.isConnected){dead=true;throw new DOMException('Fragment removed','AbortError');}
                const controller=new AbortController(), timer=setTimeout(()=>controller.abort(),15000);
                try {
                    const url=base+'/'+action+(body?'':'?'+new URLSearchParams({employeeId,...query}));
                    const response=await fetch(url,{method:body?'POST':'GET',credentials:'same-origin',cache:'no-store',signal:controller.signal,
                        headers:{'X-Requested-With':'XMLHttpRequest'},body:body?new URLSearchParams({...body,employeeId,__RequestVerificationToken:token}):undefined});
                    if(response.status===401||response.redirected&&new URL(response.url).pathname.toLowerCase().includes('/account/login'))throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
                    if(response.status===403)throw new Error('Bạn không có quyền thực hiện thao tác này.');
                    if(!response.headers.get('content-type')?.includes('application/json'))throw new Error('Không tải được chức năng sinh trắc học. Vui lòng liên hệ quản trị viên.');
                    const value=await response.json(); if(!response.ok)throw new Error(value.message||'Không thực hiện được thao tác.'); return value;
                } catch(error){
                    if(root.isConnected&&error.name==='AbortError')throw new Error('Chưa nhận được phản hồi đúng hạn. Giữ nguyên yêu cầu để kiểm tra trạng thái hoặc thử lại.');
                    if(error instanceof TypeError)throw new Error('Mất kết nối tới hệ thống. Kiểm tra mạng và thử lại yêu cầu đang có.');
                    throw error;
                } finally {clearTimeout(timer);}
            }
            async function status(id) {
                const controller=new AbortController(), timer=setTimeout(()=>controller.abort(),15000);
                try{
                    const response=await fetch(base+'/Status?'+new URLSearchParams({employeeId,id}),{credentials:'same-origin',cache:'no-store',signal:controller.signal});
                    if(!response.ok||response.redirected||!response.headers.get('content-type')?.includes('application/json'))throw new Error('Không đọc được trạng thái. Mở lại hồ sơ để tiếp tục; không tự gửi thêm lệnh ghi.');
                    return await response.json();
                }finally{clearTimeout(timer);}
            }
            function form(overrides={}) {return {deviceId:selectedDevice,fingerSlot:slot,timeoutSeconds:30,expectedRevision:recordForSlot(slot)?.revision||0,clientRequestId:crypto.randomUUID(),...overrides};}
            function paintOperation(op) {
                job=op;captureBusy=op.busy;
                q('[data-bio-state]').textContent=titles[op.state]||op.state;
                if(slot===0&&op.state==='WaitingForFinger')q('[data-bio-state]').textContent='Đang chờ thu khuôn mặt';
                q('[data-bio-instruction]').textContent=op.message;
                const box=q('.bio-capture-state');box.classList.toggle('waiting',op.state==='WaitingForFinger');box.classList.toggle('success',op.state==='Captured'||op.state==='Completed');
                const quality=q('[data-bio-quality]');quality.hidden=op.templateBytes<=0;
                quality.textContent='Chất lượng: '+(op.quality===null?'Thiết bị không cung cấp':op.quality+'/100')+' · Kích thước mẫu: '+op.templateBytes+' byte';
                q('[data-bio-save]').hidden=op.state!=='Captured';q('[data-bio-retry]').hidden=!['Captured','Failed','Expired','Discarded','Cancelled','StoppedByOperator'].includes(op.state);
                q('[data-bio-confirm-stopped]').hidden=op.state!=='StopUnconfirmed';
                q('[data-bio-start]').hidden=!!job;
                q('[data-bio-overwrite-row]').hidden=op.state!=='Captured';
                q('[data-bio-cancel]').disabled=false;
                lockSelection();
            }
            async function watch(op,render) {
                const until=Date.now()+150000;
                while(true){
                    if(dead||!root.isConnected)throw new DOMException('Fragment removed','AbortError');
                    if(render)render(op);
                    if(!op.busy)return op;
                    if(Date.now()>until)throw new Error('Chưa nhận kết quả cuối từ Worker. Mở lại hồ sơ hoặc thử lại cùng yêu cầu; không tự tạo thêm lệnh ghi.');
                    await new Promise(resolve=>setTimeout(resolve,650));op=await status(op.id);
                }
            }
            async function command(action,body,render) {return watch(await api(action,body),render);}
            function permissionButton(text,action,finger){const button=node('button',text,'btn btn-sm btn-outline-secondary');button.type='button';button.addEventListener('click',()=>action(finger));return button;}
            async function refresh() {
                if(loading)return loading;
                loading=(async()=>{
                    clearError();root.setAttribute('aria-busy','true');data=await api('Profile');
                    q('[data-bio-count]').textContent=data.fingerprints.length+'/10';
                    q('[data-bio-face-count]').textContent=data.face?'1/1':'0/1';
                    q('[data-bio-card-count]').textContent=String(data.cardCount??0);
                    const candidates=data.devices.filter(d=>records().some(f=>compatible(f,d)));
                    const complete=candidates.filter(d=>records().filter(f=>compatible(f,d)).every(f=>f.devices.some(s=>s.deviceId===d.id&&s.state==='Synced'&&s.revision===f.revision)));
                    q('[data-bio-synced]').textContent=candidates.length?complete.length+'/'+candidates.length:'—';
                    q('[data-bio-sync-summary]').textContent=candidates.length?(complete.length===candidates.length?'Đã xác nhận đầy đủ':'Đang tự đồng bộ hoặc cần xử lý từng máy'):'Chưa có máy tương thích đã xác nhận';
                    q('[data-bio-open]').hidden=!data.canRegister;q('[data-bio-face-open]').hidden=!data.canRegister;q('[data-bio-sync]').hidden=!data.canSync;q('[data-bio-history]').hidden=!data.canHistory;
                    replaceUsersButton.hidden=!data.canReplaceDeviceUser;
                    q('[data-bio-face-upload-open]').hidden=!data.canRegister||!data.canSync;
                    const pull=q('[data-bio-pull]');if(pull)pull.hidden=!data.canRegister||!data.canSync;
                    paintDeviceStatus();
                    const body=q('[data-bio-fingers]');body.replaceChildren();
                    data.fingerprints.forEach(f=>{
                        const tr=node('tr'), name=node('td');name.append(node('i',undefined,'bi bi-fingerprint text-success me-2'),node('span',f.fingerName));tr.append(name,node('td',f.sourceDevice),node('td',date(f.registeredAt)));
                        const synced=f.devices.filter(s=>s.state==='Synced'&&s.revision===f.revision).length;
                        tr.append(node('td',f.deletionRequested?'Đang xóa trên các máy':synced?('Đã xác nhận '+synced+' máy'):'Chờ tự động đồng bộ',f.deletionRequested?'text-warning':synced?'text-success':'text-warning'));
                        const actions=node('td'), group=node('div',undefined,'bio-row-actions');
                        if(data.canRegister&&!f.deletionRequested)group.append(permissionButton('Đăng ký lại',openCapture,f));
                        if(data.canSync&&!f.deletionRequested)group.append(permissionButton('Đồng bộ',openSync,f));
                        if(data.canDelete)group.append(permissionButton(f.deletionRequested?'Tiếp tục xóa':'Xóa',removeFingerprint,f));
                        actions.append(group);tr.append(actions);body.append(tr);
                    });
                    if(!data.fingerprints.length){const row=node('tr'),cell=node('td','Chưa có mẫu vân tay được lưu.','text-muted');cell.colSpan=5;row.append(cell);body.append(row);}
                    const faceArea=q('[data-bio-face-record]');faceArea.replaceChildren();
                    if(data.face){
                        const f=data.face, card=node('div',undefined,'bio-face-record');
                        card.append(node('strong','Đã lưu khuôn mặt'),node('div',(f.compatibilityKey==='FaceJpeg'?'Chụp/tải ảnh · Máy ưu tiên: ':'')+f.sourceDevice+' · '+date(f.registeredAt)),node('div',f.dataFormat==='FaceJpeg'?'Ảnh khuôn mặt':'Mẫu khuôn mặt từ máy'));
                        const confirmed=f.devices.filter(s=>s.state==='Synced'&&s.revision===f.revision).length;
                        card.append(node('div','Đã xác nhận trên '+confirmed+' máy.','text-success mb-2'));
                        const actions=node('div',undefined,'d-flex flex-wrap gap-2');
                        if(data.canRegister&&!f.deletionRequested)actions.append(permissionButton('Đăng ký lại',openCapture,f));
                        if(data.canSync&&!f.deletionRequested)actions.append(permissionButton('Đồng bộ',openSync,f));
                        if(data.canDelete)actions.append(permissionButton(f.deletionRequested?'Tiếp tục xóa':'Xóa khuôn mặt',removeFingerprint,f));
                        card.append(actions);faceArea.append(card);
                    }else faceArea.textContent='Chưa có khuôn mặt được lưu. Chỉ chọn máy có camera và đã xác nhận hỗ trợ thu khuôn mặt.';
                    paintFingers();if(document.activeElement!==q('[data-bio-device]'))paintDevices();
                    if(syncDialog.open&&!syncBusy){
                        const checked=[...q('[data-bio-sync-devices]').querySelectorAll('input:checked')].map(x=>x.value);
                        syncRows();q('[data-bio-sync-devices]').querySelectorAll('input:not(:disabled)').forEach(input=>input.checked=checked.includes(input.value));
                    }
                    if(data.activeCapture&&!job){job=data.activeCapture;slot=job.fingerSlot;selectedDevice=job.deviceId;}
                })();
                try{return await loading;}catch(error){showError(error);throw error;}finally{loading=null;root.removeAttribute('aria-busy');}
            }
            function paintFingers(){
                qa('[data-finger-slot]').forEach(element=>{const n=Number(element.dataset.fingerSlot);element.classList.toggle('registered',!!data?.fingerprints.some(f=>f.fingerSlot===n));element.classList.toggle('selected',n===slot);element.setAttribute('aria-pressed',String(n===slot));});
                q('[data-bio-selected-name]').textContent=biometricName(slot);
                q('[data-bio-hand-selection]').hidden=slot===0;q('[data-bio-face-guide]').hidden=slot!==0;
                q('[data-bio-dialog-title]').textContent=slot===0?'Đăng ký khuôn mặt':'Đăng ký vân tay';
                q('[data-bio-save]').textContent=slot===0?'Lưu khuôn mặt':'Lưu vân tay';
            }
            function paintDeviceStatus(){
                const body=q('[data-bio-device-status]');body.replaceChildren();
                const identities={Unassigned:'Chưa giữ ID',Reserved:'Đã giữ ID',UserVerified:'Đã xác minh',Cleared:'Đã xóa ID trên máy test',Conflict:'Xung đột · Dừng'};
                data.devices.forEach(device=>{
                    const row=node('tr');row.dataset.deviceStatus=device.id;
                    row.append(node('td',device.name+' · '+(device.online?'Online':'Offline')),
                        node('td',device.employeeDeviceCode||'Cấp sau khi kiểm tra máy'),node('td',identities[device.identityState]||device.identityState));
                    const result=node('td');result.append(node('div',titles[device.lastSyncState]||syncTitles[device.lastSyncState]||'Chưa đồng bộ'),node('small',device.lastSyncMessage,'text-muted'));row.append(result);
                    const action=node('td');
                    if(data.canSync&&data.canRegister&&device.canSync&&device.lastSyncKind==='Pull'){
                        const link=node('a','Lấy lại từ máy','btn btn-sm btn-outline-primary');const url=new URL(base+'/Import',location.origin);
                        url.searchParams.set('employeeId',employeeId);url.searchParams.set('deviceId',device.id);link.href=url.href;action.append(link);
                    }
                    else if(data.canSync&&device.canSync)action.append(permissionButton(device.lastSyncState?'Đồng bộ lại':'Đồng bộ',async()=>{
                        await openSync(device.lastSyncKind==='SyncUser'?null:recordForSlot(device.lastSyncFingerSlot));
                        const checkbox=q('[data-sync-device="'+device.id+'"] input');if(checkbox&&!checkbox.disabled)checkbox.checked=true;
                    }));
                    row.append(action);body.append(row);
                });
                if(!data.devices.length){const row=node('tr'),cell=node('td','Không có thiết bị trong phạm vi quyền.');cell.colSpan=5;row.append(cell);body.append(row);}
            }

            const uploadDialog=q('[data-bio-face-upload-dialog]');
            let camera=null,photo=null,photoUrl=null,uploadBusy=false,uploadRequest=null,cameraObserver=null,uploadRevision=0;
            function stopCamera(){
                if(cameraObserver){cameraObserver.disconnect();cameraObserver=null;}
                if(camera){camera.getTracks().forEach(track=>track.stop());camera=null;}
                const video=q('[data-bio-camera]');video.srcObject=null;video.hidden=true;q('[data-bio-camera-shutter]').hidden=true;
            }
            function releasePhoto(){if(photoUrl){URL.revokeObjectURL(photoUrl);photoUrl=null;}photo=null;}
            async function openUpload(){
                await refresh();if(!data.canRegister||!data.canSync)return;
                stopCamera();releasePhoto();uploadRequest=null;uploadRevision=data.face?.revision||0;clearError('[data-bio-face-upload-error]');
                q('[data-bio-face-image]').hidden=true;q('[data-bio-camera-retake]').hidden=true;q('[data-bio-face-upload-save]').disabled=true;
                q('[data-bio-face-upload-status]').textContent='';q('[data-bio-face-file]').value='';
                q('[data-bio-upload-overwrite-row]').hidden=uploadRevision===0;q('[data-bio-upload-overwrite]').checked=false;
                const select=q('[data-bio-face-source-device]');select.replaceChildren();data.devices.filter(d=>d.canSync&&(!d.capabilityFresh||d.faceEnrollmentSupported)).sort((a,b)=>Number(b.faceEnrollmentSupported)-Number(a.faceEnrollmentSupported)).forEach(d=>{const option=node('option',d.name+' · '+(d.online?'Online':'Offline – chờ kết nối'));option.value=d.id;select.append(option);});
                if(!select.options.length)throw new Error('Không có máy trong phạm vi quyền đồng bộ.');
                uploadDialog.showModal();
            }
            function previewPhoto(blob,name='face.jpg'){
                if(!blob||!['image/jpeg','image/png'].includes(blob.type)||blob.size>5*1024*1024)throw new Error('Chọn ảnh JPEG/PNG tối đa 5 MB.');
                releasePhoto();photo=new File([blob],name,{type:blob.type});photoUrl=URL.createObjectURL(photo);uploadRequest=crypto.randomUUID();
                const image=q('[data-bio-face-image]');image.src=photoUrl;image.hidden=false;
                q('[data-bio-camera-retake]').hidden=false;q('[data-bio-face-upload-save]').disabled=false;stopCamera();
            }
            async function startCamera(){
                if(!window.isSecureContext||!navigator.mediaDevices?.getUserMedia)throw new Error('Camera cần HTTPS hoặc localhost. Bạn có thể chọn ảnh trực tiếp nếu trình duyệt không hỗ trợ camera.');
                stopCamera();clearError('[data-bio-face-upload-error]');
                try{camera=await navigator.mediaDevices.getUserMedia({video:{facingMode:'user',width:{ideal:1280,max:1920},height:{ideal:720,max:1920}},audio:false});}
                catch(error){throw new Error(error.name==='NotAllowedError'?'Bạn chưa cho phép dùng camera. Hãy cấp quyền trong trình duyệt hoặc chọn ảnh trực tiếp.':'Không mở được camera. Kiểm tra kết nối hoặc chọn ảnh trực tiếp.');}
                if(!uploadDialog.open||!root.isConnected){stopCamera();return;}
                releasePhoto();q('[data-bio-face-upload-save]').disabled=true;
                const video=q('[data-bio-camera]');video.srcObject=camera;video.hidden=false;await video.play();
                cameraObserver=new MutationObserver(()=>{if(!root.isConnected)stopCamera();});cameraObserver.observe(document.body,{childList:true,subtree:true});
                q('[data-bio-face-image]').hidden=true;q('[data-bio-camera-shutter]').hidden=false;
            }
            async function takePhoto(){
                const video=q('[data-bio-camera]');if(!video.videoWidth)throw new Error('Camera chưa sẵn sàng, vui lòng chờ.');
                const canvas=document.createElement('canvas'),ratio=Math.min(1,1024/Math.max(video.videoWidth,video.videoHeight));
                canvas.width=Math.round(video.videoWidth*ratio);canvas.height=Math.round(video.videoHeight*ratio);
                canvas.getContext('2d').drawImage(video,0,0,canvas.width,canvas.height);
                const blob=await new Promise(resolve=>canvas.toBlob(resolve,'image/jpeg',0.9));previewPhoto(blob);
                canvas.width=canvas.height=0;
            }
            async function savePhoto(){
                if(uploadBusy||!photo)return;
                if(uploadRevision>0&&!q('[data-bio-upload-overwrite]').checked)throw new Error('Xác nhận thay hồ sơ khuôn mặt đang lưu trước khi tiếp tục.');
                uploadBusy=true;q('[data-bio-face-upload-save]').disabled=true;clearError('[data-bio-face-upload-error]');
                const formData=new FormData();formData.set('__RequestVerificationToken',token);formData.set('employeeId',employeeId);
                formData.set('deviceId',q('[data-bio-face-source-device]').value);formData.set('clientRequestId',uploadRequest);
                formData.set('expectedRevision',uploadRevision);formData.set('confirmOverwrite',q('[data-bio-upload-overwrite]').checked);formData.set('image',photo);
                const controller=new AbortController(),deadline=setTimeout(()=>controller.abort(),30000);
                try{
                    q('[data-bio-face-upload-status]').textContent='Đang kiểm tra và lưu ảnh an toàn…';
                    const response=await fetch(base+'/UploadFace',{method:'POST',credentials:'same-origin',headers:{'X-Requested-With':'XMLHttpRequest'},body:formData,signal:controller.signal});
                    if(response.status===401||response.redirected)throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại trước khi lưu.');
                    if(!response.headers.get('content-type')?.includes('application/json'))throw new Error('Không nhận được phản hồi hợp lệ. Giữ ảnh để thử lại.');
                    const result=await response.json();if(!response.ok)throw new Error(result.message||'Không lưu được ảnh.');
                    stopCamera();releasePhoto();uploadDialog.close();await refresh();
                }catch(error){
                    if(error.name==='AbortError'||error instanceof TypeError)throw new Error('Chưa nhận được kết quả lưu do mất kết nối. Ảnh vẫn được giữ tại đây; bấm Lưu lại để đối chiếu cùng yêu cầu, không tạo hồ sơ trùng.');
                    throw error;
                }finally{clearTimeout(deadline);uploadBusy=false;q('[data-bio-face-upload-save]').disabled=!photo;}
            }
            q('[data-bio-face-upload-open]').addEventListener('click',()=>openUpload().catch(e=>showError(e)));
            q('[data-bio-camera-start]').addEventListener('click',()=>startCamera().catch(e=>showError(e,'[data-bio-face-upload-error]')));
            q('[data-bio-camera-retake]').addEventListener('click',()=>startCamera().catch(e=>showError(e,'[data-bio-face-upload-error]')));
            q('[data-bio-camera-shutter]').addEventListener('click',()=>takePhoto().catch(e=>showError(e,'[data-bio-face-upload-error]')));
            q('[data-bio-face-file]').addEventListener('change',event=>{try{const file=event.target.files[0];if(file)previewPhoto(file,file.name);}catch(error){showError(error,'[data-bio-face-upload-error]');}});
            q('[data-bio-face-upload-save]').addEventListener('click',()=>savePhoto().catch(e=>showError(e,'[data-bio-face-upload-error]')));
            qa('[data-bio-face-upload-close]').forEach(button=>button.addEventListener('click',()=>{if(!uploadBusy)uploadDialog.close();}));
            uploadDialog.addEventListener('cancel',event=>{if(uploadBusy)event.preventDefault();});
            uploadDialog.addEventListener('close',()=>{stopCamera();releasePhoto();});
            document.addEventListener('visibilitychange',()=>{if(document.hidden)stopCamera();});
            window.addEventListener('pagehide',stopCamera,{once:true});
            function paintDevices(){
                const select=q('[data-bio-device]');select.replaceChildren(node('option','Chọn máy chấm công'));select.firstChild.value='';
                data?.devices.forEach(device=>{const option=node('option',device.name+' · '+device.deviceId+' · '+(device.online?'Online':'Offline')+(!device.capabilityFresh?' · Chưa kiểm tra':!captures(device)?' · Không hỗ trợ':''));option.value=device.id;option.disabled=!device.online||(device.capabilityFresh&&!captures(device));select.append(option);});
                if(selectedDevice&&[...select.options].some(o=>Number(o.value)===selectedDevice&&!o.disabled))select.value=String(selectedDevice);
                else if(!job){selectedDevice=data?.devices.find(d=>d.online&&captures(d))?.id||null;select.value=selectedDevice?String(selectedDevice):'';}
                const device=data?.devices.find(d=>d.id===selectedDevice);q('[data-bio-device-help]').textContent=device?(device.model||'')+' · '+(device.ipAddress||'')+' · '+device.message:'Chỉ chọn máy online và đã xác nhận hỗ trợ thu thập.';
                if(device?.employeeDeviceCode)q('[data-bio-device-help]').textContent+=' · ID trên máy này: '+device.employeeDeviceCode;
                else q('[data-bio-device-help]').textContent+=' · Chưa có ID riêng; Worker sẽ kiểm tra máy và giữ ID an toàn.';
                lockSelection();
            }
            function lockSelection(){
                const locked=!!job;
                q('[data-bio-device]').disabled=locked||captureBusy||probing;q('[data-bio-probe]').disabled=locked||captureBusy||probing;
                qa('[data-finger-slot]').forEach(el=>{el.setAttribute('aria-disabled',String(locked));if(el.tagName==='BUTTON')el.disabled=locked;});
                const device=data?.devices.find(d=>d.id===selectedDevice);
                q('[data-bio-start]').disabled=!device?.online||!captures(device)||captureBusy;
                q('[data-bio-save]').disabled=captureBusy;
            }
            function ready(message='Nhân viên cần có mặt tại máy được chọn.'){
                job=null;captureBusy=false;q('[data-bio-state]').textContent='Sẵn sàng thu thập';q('[data-bio-instruction]').textContent=message;
                q('[data-bio-start]').hidden=false;q('[data-bio-save]').hidden=true;q('[data-bio-retry]').hidden=true;q('[data-bio-quality]').hidden=true;
                q('[data-bio-confirm-stopped]').hidden=true;q('[data-bio-overwrite-row]').hidden=true;q('[data-bio-overwrite]').checked=false;
                q('.bio-capture-state').classList.remove('waiting','success');paintFingers();paintDevices();
            }
            async function openCapture(finger){
                try{
                    await refresh();clearError('[data-bio-dialog-error]');
                    if(data.activeCapture){job=data.activeCapture;slot=job.fingerSlot;selectedDevice=job.deviceId;paintOperation(job);}
                    else{slot=finger?.fingerSlot??(Array.from({length:10},(_,n)=>n+1).find(n=>!data.fingerprints.some(f=>f.fingerSlot===n))||1);ready();}
                    paintFingers();paintDevices();if(!captureDialog.open)captureDialog.showModal();
                    if(job?.busy)await watch(job,paintOperation);
                }catch(error){if(error.name!=='AbortError')showError(error,'[data-bio-dialog-error]');}
            }
            async function probeDevices(){
                if(probing)return;
                if(!selectedDevice)throw new Error('Chọn máy chấm công cần kiểm tra trước. Máy chưa kiểm tra có thể được chọn; chỉ bắt đầu thu sau khi Worker xác nhận hỗ trợ.');
                const device=data.devices.find(d=>d.id===selectedDevice);
                clearError('[data-bio-dialog-error]');probing=true;lockSelection();
                q('[data-bio-state]').textContent='Đang kiểm tra kết nối và khả năng hỗ trợ';
                try{
                    const result=await command('Probe',form({deviceId:selectedDevice}));
                    if(result.state!=='Completed')throw new Error((device?.name||'Thiết bị')+': '+result.message);
                    q('[data-bio-state]').textContent='Đã kiểm tra thiết bị';q('[data-bio-instruction]').textContent=result.message;
                }catch(error){q('[data-bio-state]').textContent='Chưa xác nhận được kết nối thiết bị';throw error;}
                finally{probing=false;try{await refresh();paintDevices();}finally{lockSelection();}}
            }
            async function startCapture(){
                const device=data?.devices.find(d=>d.id===selectedDevice);
                if(job||captureBusy||!device?.online||!captures(device))return;
                clearError('[data-bio-dialog-error]');captureBusy=true;lockSelection();
                try{lastCaptureRequest=lastCaptureRequest||form();const op=await api('Capture',lastCaptureRequest);job=op;await watch(op,paintOperation);lastCaptureRequest=null;}
                catch(error){captureBusy=false;showError(error,'[data-bio-dialog-error]');lockSelection();}
            }
            async function endCapture(discard=false){
                if(!job){captureDialog.close();return;}
                clearError('[data-bio-dialog-error]');
                const current=await status(job.id);
                if(current.state==='Captured'){
                    const outcome=await command(discard?'Discard':'Cancel',form({captureOperationId:job.id}));
                    if(outcome.state!=='Completed')throw new Error(outcome.message);
                    ready();await refresh();if(!discard)captureDialog.close();return;
                }
                if(current.state==='StopUnconfirmed'){paintOperation(current);return;}
                if(current.busy){await command('Cancel',form({captureOperationId:job.id}));await watch(await status(job.id),paintOperation);return;}
                if(['Cancelled','StoppedByOperator','Failed','Expired','Discarded','Saved'].includes(current.state)){ready();if(!discard)captureDialog.close();}
            }
            async function saveCapture(){
                if(job?.state!=='Captured'||captureBusy)return;
                clearError('[data-bio-dialog-error]');captureBusy=true;lockSelection();
                try{
                    const capture=job;const outcome=await command('Save',form({captureOperationId:capture.id,confirmOverwrite:q('[data-bio-overwrite]').checked}),op=>{
                        q('[data-bio-state]').textContent=titles[op.state]||op.state;q('[data-bio-instruction]').textContent=op.message;
                    });
                    await refresh();
                    if(outcome.state==='Completed'){ready('Đã xác nhận trên máy thu thập và tự đồng bộ đến tất cả máy trong phạm vi quyền. Máy offline chờ kết nối lại; máy có mẫu khác cần xác nhận ghi đè. Bạn có thể tiếp tục đăng ký.');q('[data-bio-state]').textContent='Đăng ký thành công';}
                    else{
                        const retained=await status(capture.id);
                        if(retained.state==='Captured')paintOperation(retained);else ready(outcome.message);
                        throw new Error(outcome.message);
                    }
                }catch(error){showError(error,'[data-bio-dialog-error]');}finally{captureBusy=false;lockSelection();}
            }
            function syncRows(){
                const finger=records().find(f=>f.fingerSlot===Number(q('[data-bio-sync-finger]').value));const tbody=q('[data-bio-sync-devices]');tbody.replaceChildren();
                const replacing=q('[data-bio-sync-finger]').value==='-2', consent=q('[data-bio-sync-overwrite]');
                consent.checked=false;consent.closest('label').hidden=!finger;
                q('[data-bio-sync-start]').textContent=replacing?'Đọc và xác nhận thay nhân viên':'Bắt đầu đồng bộ';
                q('[data-bio-sync-progress]').textContent=replacing?'Đọc người đang giữ ID trên từng máy. Bạn sẽ xác nhận danh sách trước khi xóa hồ sơ, vân tay, khuôn mặt và thẻ cũ.':finger?'Ghi đè chỉ thay mẫu đang chọn, sau khi xác minh đúng nhân viên tại ID trên máy.':'Chỉ đồng bộ hồ sơ; tên người khác tại cùng ID cần dùng “Thay nhân viên và toàn bộ sinh trắc học”.';
                data.devices.forEach(device=>{
                    const allowed=device.canSync&&compatible(finger,device);
                    const tr=node('tr');tr.dataset.syncDevice=device.id;const checkbox=node('input');checkbox.type='checkbox';checkbox.className='form-check-input';checkbox.value=device.id;checkbox.disabled=!allowed;checkbox.setAttribute('aria-label','Chọn '+device.name);
                    const choose=node('td');choose.append(checkbox);const title=node('td');title.append(node('span',device.branchName,'bio-device-branch'),node('span',device.name+' · '+device.deviceId,'bio-device-name'));
                    const existing=finger?.devices.find(s=>s.deviceId===device.id);
                    const state=node('td',!device.online?'Offline · Có thể xếp hàng':allowed?'Online · Kiểm tra trước khi ghi':'Chưa xác nhận tương thích',allowed?'text-success':'text-muted');
                    const result=node('td',existing?(syncTitles[existing.state]||existing.state)+' · '+(existing.message||''):(device.lastSyncMessage||'Chưa đồng bộ'));result.dataset.syncResult='';tr.append(choose,title,state,result);tbody.append(tr);
                });
                q('[data-bio-select-all]').checked=false;
            }
            async function openSync(finger){
                try{await refresh();
                    const select=q('[data-bio-sync-finger]');select.replaceChildren();const person=node('option','Chỉ thông tin nhân viên');person.value='-1';select.append(person);records().forEach(f=>{const option=node('option',f.fingerName);option.value=f.fingerSlot;select.append(option);});
                    if(data.canReplaceDeviceUser){const replace=node('option','Thay nhân viên và toàn bộ sinh trắc học');replace.value='-2';select.append(replace);}
                    select.value=finger?.fingerSlot??-1;syncRows();replacementInspections.clear();replacementRequests.clear();
                    q('[data-bio-sync-overwrite]').checked=false;q('[data-bio-sync-retry]').hidden=true;clearError('[data-bio-sync-error]');syncRequests.clear();if(!syncDialog.open)syncDialog.showModal();
                }catch(error){showError(error);}
            }
            async function synchronize(retry=false){
                if(syncBusy)return;
                const ids=retry?[...syncFailures]:[...q('[data-bio-sync-devices]').querySelectorAll('input:checked:not(:disabled)')].map(x=>Number(x.value));
                if(!ids.length){showError(new Error('Chọn ít nhất một máy tương thích.'),'[data-bio-sync-error]');return;}
                if(q('[data-bio-sync-finger]').value==='-2'){await replaceUsers(ids);return;}
                const finger=records().find(f=>f.fingerSlot===Number(q('[data-bio-sync-finger]').value));
                syncBusy=true;syncFailures=[];clearError('[data-bio-sync-error]');q('[data-bio-sync-start]').disabled=true;q('[data-bio-sync-finger]').disabled=true;
                q('[data-bio-sync-retry]').disabled=true;q('[data-bio-sync-overwrite]').disabled=true;replaceUsersButton.disabled=true;let finished=0;
                try{
                    const pending=[...ids];
                    await Promise.all(Array.from({length:Math.min(3,pending.length)},async()=>{while(pending.length){
                        const id=pending.shift(), area=q('[data-sync-device="'+id+'"] [data-sync-result]');
                        const body=syncRequests.get(id)||form({deviceId:id,fingerSlot:finger?.fingerSlot??1,expectedRevision:finger?.revision??0,confirmOverwrite:q('[data-bio-sync-overwrite]').checked});syncRequests.set(id,body);
                        try{
                            const result=await command(finger?'Sync':'SyncUser',body,op=>{area.textContent=titles[op.state]||op.state;});
                            area.textContent=result.message;
                            if(!['Completed','WaitingForDevice'].includes(result.state)){syncFailures.push(id);syncRequests.delete(id);}else syncRequests.delete(id);
                        }catch(error){area.textContent=error.message;syncFailures.push(id);}
                        finished++;q('[data-bio-sync-progress]').textContent='Đã có kết quả '+finished+'/'+ids.length+' máy · '+syncFailures.length+' máy cần thử lại.';
                    }}));
                    await refresh();
                }finally{syncBusy=false;q('[data-bio-sync-start]').disabled=false;q('[data-bio-sync-finger]').disabled=false;q('[data-bio-sync-retry]').disabled=false;q('[data-bio-sync-overwrite]').disabled=false;replaceUsersButton.disabled=false;q('[data-bio-sync-retry]').hidden=!syncFailures.length;}
            }
            function reviewReplacements(previews){
                return new Promise(resolve=>{
                    const dialog=node('dialog',undefined,'bio-dialog'), heading=node('div',undefined,'modal-header');
                    heading.append(node('h2','Xác nhận thay nhân viên trên máy','modal-title fs-6'));
                    const body=node('div',undefined,'modal-body');
                    body.append(node('p','Xóa hồ sơ cùng toàn bộ vân tay, khuôn mặt và thẻ của người cũ tại đúng ID trên các máy được chọn; sau đó tạo nhân viên mới và ghi các mẫu tương thích đang lưu trên server. Hồ sơ nhân sự trên server được giữ nguyên.'));
                    const table=node('table',undefined,'table table-sm'), tbody=node('tbody'), choices=[];
                    for(const preview of previews){
                        const tr=node('tr'), choose=node('td'), checkbox=node('input');checkbox.type='checkbox';checkbox.checked=true;checkbox.setAttribute('aria-label','Thay nhân viên trên '+preview.deviceName);choose.append(checkbox);
                        const detail=node('td');detail.append(node('strong',preview.deviceName+' · ID '+preview.code),node('div',preview.oldName+' → '+preview.newName));
                        detail.append(node('div',preview.fingerprints+' mẫu vân tay, '+(preview.face?'1':'0')+' mẫu khuôn mặt trên server; '+preview.unsupported+' mẫu không tương thích máy này.','small text-muted'));
                        if(!preview.fingerprints&&!preview.face)detail.append(node('div','Server chưa có mẫu của nhân viên mới. Sau khi thay, cần đăng ký vân tay/khuôn mặt mới.','text-danger small'));
                        tr.append(choose,detail);tbody.append(tr);choices.push({checkbox,preview});
                    }
                    table.append(tbody);const responsive=node('div',undefined,'table-responsive');responsive.append(table);body.append(responsive);
                    const acknowledgment=node('label',undefined,'form-check'), consent=node('input');consent.type='checkbox';consent.className='form-check-input';
                    acknowledgment.append(consent,node('span','Tôi xác nhận xóa dữ liệu người cũ trên đúng các máy và ID liệt kê ở trên.','form-check-label'));body.append(acknowledgment);
                    const footer=node('div',undefined,'modal-footer'), cancel=node('button','Hủy','btn btn-outline-secondary'), approve=node('button','Xác nhận thay nhân viên','btn btn-danger');
                    cancel.type=approve.type='button';approve.disabled=true;consent.addEventListener('change',()=>approve.disabled=!consent.checked);
                    let accepted=false;cancel.addEventListener('click',()=>dialog.close());approve.addEventListener('click',()=>{if(consent.checked){accepted=true;dialog.close();}});
                    footer.append(cancel,approve);dialog.append(heading,body,footer);root.append(dialog);
                    dialog.addEventListener('close',()=>{const selected=accepted?choices.filter(x=>x.checkbox.checked).map(x=>x.preview):[];dialog.remove();resolve(selected);},{once:true});dialog.showModal();
                });
            }
            async function replaceUsers(ids){
                syncBusy=true;syncFailures=[];clearError('[data-bio-sync-error]');
                replaceUsersButton.disabled=true;
                q('[data-bio-sync-start]').disabled=q('[data-bio-sync-finger]').disabled=q('[data-bio-sync-retry]').disabled=true;
                try{
                    const previews=[], pending=[...ids];
                    await Promise.all(Array.from({length:Math.min(3,pending.length)},async()=>{while(pending.length){
                        const id=pending.shift(), area=q('[data-sync-device="'+id+'"] [data-sync-result]');
                        try{
                            const request=replacementInspections.get(id)||form({deviceId:id,fingerSlot:0});replacementInspections.set(id,request);
                            const inspected=await command('InspectReplacement',request,op=>area.textContent=op.message);
                            if(inspected.state!=='Completed')throw new Error(inspected.message);
                            const preview=await api('ReplacementPreview',null,{id:inspected.id});preview.deviceName=data.devices.find(x=>x.id===id)?.name||String(id);
                            if(preview.oldName===preview.newName){area.textContent='Đã đúng nhân viên; không xóa hồ sơ. Có thể chọn mẫu để đồng bộ.';continue;}
                            previews.push(preview);area.textContent='Đã đọc '+preview.oldName+' tại ID '+preview.code+'; chờ bạn xác nhận thay.';
                        }catch(error){area.textContent=error.message;syncFailures.push(id);replacementInspections.delete(id);}
                    }}));
                    if(!previews.length)return;
                    const selected=await reviewReplacements(previews);
                    if(!selected.length){q('[data-bio-sync-progress]').textContent='Đã hủy thay nhân viên; chưa gửi lệnh xóa.';return;}
                    for(const preview of selected){
                        const id=preview.deviceId, area=q('[data-sync-device="'+id+'"] [data-sync-result]'), key=id+'|'+preview.id;
                        const request=replacementRequests.get(key)||form({deviceId:id,previewId:preview.id,confirmReplacement:true});replacementRequests.set(key,request);
                        try{
                            const result=await command('ReplaceDeviceUser',request,op=>area.textContent=op.message);area.textContent=result.message;
                            if(result.state!=='Completed'){
                                syncFailures.push(id);replacementRequests.delete(key);replacementInspections.delete(id);
                            }
                        }catch(error){area.textContent=error.message;syncFailures.push(id);}
                    }
                    q('[data-bio-sync-progress]').textContent='Đã xử lý '+selected.length+' máy đã xác nhận · '+syncFailures.length+' máy cần đối chiếu.';await refresh();
                }finally{
                    syncBusy=false;q('[data-bio-sync-start]').disabled=q('[data-bio-sync-finger]').disabled=q('[data-bio-sync-retry]').disabled=false;
                    replaceUsersButton.disabled=false;
                    q('[data-bio-sync-retry]').hidden=!syncFailures.length;
                }
            }
            async function removeFingerprint(finger){
                if(removing.has(finger.id))return;
                if(!confirm('Xóa '+finger.fingerName+' trên các máy đã quản lý và trong hồ sơ khi mọi máy xác nhận? Máy offline sẽ được giữ ở trạng thái chờ xử lý.'))return;
                removing.add(finger.id);
                try{
                    const ids=[...new Set(finger.devices.filter(x=>!['Deleted','NeverApplied','ReplacedExternally'].includes(x.state)).map(x=>x.deviceId))];
                    if(!finger.deletionRequested){
                        const preferred=data.devices.find(d=>d.id===finger.sourceDeviceId&&ids.includes(d.id))||data.devices.find(d=>ids.includes(d.id)&&d.online&&(finger.fingerSlot===0?d.faceDeleteSupported:d.deleteSupported));
                        const result=await command('Delete',form({deviceId:preferred?.id||finger.sourceDeviceId,fingerSlot:finger.fingerSlot,expectedRevision:finger.revision,deleteAll:true}));
                        await refresh();
                        if(!['Completed','WaitingForDevice','Queued'].includes(result.state))throw new Error(result.message);
                        return;
                    }
                    const failures=[];
                    for(const id of ids){
                        const device=data.devices.find(d=>d.id===id);
                        if(!device){failures.push('Máy ngoài phạm vi');continue;}
                        const op=await command('Delete',form({deviceId:id,fingerSlot:finger.fingerSlot,expectedRevision:finger.revision}));
                        if(!['Completed','WaitingForDevice','Queued'].includes(op.state))failures.push(device.name+': '+op.message);
                    }
                    await refresh();if(failures.length)throw new Error('Chưa xóa hoàn tất: '+failures.join('; '));
                }catch(error){showError(error);}finally{removing.delete(finger.id);}
            }
            function run(action,target='[data-bio-dialog-error]'){return()=>Promise.resolve().then(action).catch(error=>{if(error.name!=='AbortError')showError(error,target);});}
            qa('[data-finger-slot]').forEach(element=>{
                const select=()=>{if(job||captureBusy)return;slot=Number(element.dataset.fingerSlot);lastCaptureRequest=null;paintFingers();};
                element.addEventListener('click',select);if(element.tagName.toLowerCase()==='g')element.addEventListener('keydown',event=>{if(['Enter',' '].includes(event.key)){event.preventDefault();select();}});
            });
            q('[data-bio-device]').addEventListener('change',()=>{selectedDevice=Number(q('[data-bio-device]').value)||null;lastCaptureRequest=null;paintDevices();});
            q('[data-bio-open]').addEventListener('click',()=>openCapture());q('[data-bio-refresh]').addEventListener('click',run(refresh,'[data-bio-error]'));
            q('[data-bio-face-open]').addEventListener('click',()=>openCapture({fingerSlot:0}));
            qa('[data-bio-type]').forEach(button=>button.addEventListener('click',()=>{
                const type=button.dataset.bioType;q('[data-bio-face-panel]').hidden=type!=='face';q('[data-bio-fingerprint-panel]').hidden=type!=='fingerprint';q('[data-bio-card-panel]').hidden=type!=='card';q('[data-bio-common]').hidden=type==='card';
                qa('[data-bio-type]').forEach(other=>{const selected=other===button;other.classList.toggle('active',selected);other.setAttribute('aria-pressed',String(selected));});
            }));
            q('[data-bio-probe]').addEventListener('click',run(probeDevices));q('[data-bio-start]').addEventListener('click',startCapture);
            q('[data-bio-save]').addEventListener('click',saveCapture);q('[data-bio-retry]').addEventListener('click',run(()=>endCapture(true)));
            q('[data-bio-cancel]').addEventListener('click',run(()=>endCapture()));q('[data-bio-close]').addEventListener('click',run(()=>endCapture()));
            captureDialog.addEventListener('cancel',event=>{event.preventDefault();run(()=>endCapture())();});
            q('[data-bio-confirm-stopped]').addEventListener('click',run(async()=>{
                const result=await command('ConfirmStopped',form({captureOperationId:job.id,confirmOverwrite:true}));if(result.state!=='Completed')throw new Error(result.message);ready();await refresh();
            }));
            q('[data-bio-sync]').addEventListener('click',()=>openSync());q('[data-bio-sync-finger]').addEventListener('change',()=>{syncRequests.clear();replacementInspections.clear();replacementRequests.clear();syncFailures=[];q('[data-bio-sync-retry]').hidden=true;syncRows();});
            q('[data-bio-sync-overwrite]').addEventListener('change',()=>{if(!syncBusy)syncRequests.clear();});
            replaceUsersButton.addEventListener('click',run(async()=>{
                if(syncBusy)return;
                const selected=[...q('[data-bio-sync-devices]').querySelectorAll('input:checked:not(:disabled)')].map(x=>Number(x.value));
                if(!selected.length)throw new Error('Chọn ít nhất một máy cần thay nhân viên.');
                q('[data-bio-sync-finger]').value='-2';syncRequests.clear();syncRows();
                q('[data-bio-sync-devices]').querySelectorAll('input').forEach(input=>input.checked=selected.includes(Number(input.value)));
                await replaceUsers(selected);
            },'[data-bio-sync-error]'));
            q('[data-bio-select-all]').addEventListener('change',()=>q('[data-bio-sync-devices]').querySelectorAll('input:not(:disabled)').forEach(input=>input.checked=q('[data-bio-select-all]').checked));
            q('[data-bio-sync-start]').addEventListener('click',run(()=>synchronize(),'[data-bio-sync-error]'));q('[data-bio-sync-retry]').addEventListener('click',run(()=>synchronize(true),'[data-bio-sync-error]'));
            q('[data-bio-sync-close]').addEventListener('click',()=>{if(!syncBusy)syncDialog.close();});syncDialog.addEventListener('cancel',event=>{if(syncBusy)event.preventDefault();});
            q('[data-bio-history]').addEventListener('click',run(async()=>{
                logDialog.showModal();const rows=await api('History'), area=q('[data-bio-log]');area.replaceChildren();
                rows.forEach(row=>{const item=node('article');item.append(node('time',date(row.at)),node('div',row.action+' · '+(row.action.startsWith('Card')?'Thẻ':biometricName(row.fingerSlot))+' · Máy #'+row.deviceId,'fw-semibold'),node('div',row.message));area.append(item);});
                if(!rows.length)area.textContent='Chưa có thao tác sinh trắc học.';
            },'[data-bio-error]'));q('[data-bio-log-close]').addEventListener('click',()=>logDialog.close());
            const tabKey='employee-profile-tab-'+employeeId;
            profile.querySelectorAll('[data-profile-tab]').forEach(button=>button.addEventListener('shown.bs.tab',()=>{try{sessionStorage.setItem(tabKey,button.dataset.profileTab);}catch{}if(button.dataset.profileTab==='biometrics')refresh().catch(()=>{});}));
            try{if(profile.dataset.profileInitialTab){sessionStorage.setItem(tabKey,profile.dataset.profileInitialTab);}else if(sessionStorage.getItem(tabKey)==='biometrics'){const tab=profile.querySelector('[data-profile-tab="biometrics"]');if(tab)bootstrap.Tab.getOrCreateInstance(tab).show();}}catch{}
            if(profile.querySelector('[data-profile-tab="biometrics"]')?.classList.contains('active'))refresh().catch(()=>{});
            const poll=()=>setTimeout(async()=>{
                if(!root.isConnected){dead=true;stopCamera();releasePhoto();return;}
                if(profile.querySelector('[data-profile-tab="biometrics"]')?.classList.contains('active')&&!captureBusy&&!syncBusy&&!loading)
                    await refresh().catch(()=>{});
                poll();
            },4000);poll();
        });
    }
    if(window.AppForms)window.AppForms.register('employee-biometrics',initialize);
    else if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',()=>initialize(document),{once:true});else initialize(document);
})();
