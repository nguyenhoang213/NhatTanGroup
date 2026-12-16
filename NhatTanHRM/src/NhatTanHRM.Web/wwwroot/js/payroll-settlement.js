window.AppForms.register("payroll-settlement", scope => {
    'use strict';
    const slip=scope.querySelector('#my-payslip'),payments=scope.querySelector('#payroll-payments'),inquiries=scope.querySelector('#payroll-inquiries');
    const root=slip||payments||inquiries;if(!root)return;
    const recordUrl = window.RecordModal?.url;
    const refresh = async () => scope.workspaceRefresh ? scope.workspaceRefresh() : scope.matches?.('[data-record-fragment]') ? window.RecordModal.saved(scope, recordUrl) : location.reload();
    const error=scope.querySelector(slip?'#payslip-error':payments?'#payment-error':'#inquiry-error'),status=scope.querySelector(slip?'#payslip-status':payments?'#payment-status':'#inquiry-status');
    const token=root.querySelector('input[name="__RequestVerificationToken"]').value;let busy=false;
    async function request(url,data,multipart=false)
    {
        let response;
        try{response=await fetch(url,{method:'POST',cache:'no-store',headers:multipart?{'RequestVerificationToken':token}:{'RequestVerificationToken':token,'Content-Type':'application/json'},body:multipart?data:JSON.stringify(data)});}
        catch{throw new Error('Chưa nhận được xác nhận từ máy chủ. Kiểm tra mạng, đối chiếu lịch sử rồi thử lại.');}
        if(response.redirected||response.status===401)throw new Error('Phiên đăng nhập đã hết hạn. Đăng nhập lại để tiếp tục.');
        let result;try{result=await response.json();}catch{throw new Error(response.status===403?'Không có quyền thực hiện thao tác.':'Không đọc được phản hồi máy chủ; kiểm tra kích thước file hoặc dữ liệu.');}
        if(!response.ok)throw new Error(result.message||'Dữ liệu không hợp lệ.');return result;
    }
    async function run(action)
    {
        if(busy)return;busy=true;error.classList.add('d-none');status.textContent='Đang gửi…';
        const buttons=[...root.querySelectorAll('button')];buttons.forEach(b=>b.disabled=true);
        try{await action();status.textContent='Máy chủ đã xác nhận lưu thành công.';}
        catch(e){error.textContent=e.message;error.classList.remove('d-none');status.textContent='Chưa xác nhận lưu thành công.';}
        finally{busy=false;buttons.forEach(b=>b.disabled=false);}
    }
    if(slip)
    {
        scope.querySelector('#payslip-ack')?.addEventListener('click',()=>run(async()=>{await request('/MyPayslips/Acknowledge',{id:Number(slip.dataset.id)});scope.querySelector('#payslip-ack').remove();}));
        const inquiry=scope.querySelector('#payslip-inquiry');if(inquiry)inquiry.dataset.request=crypto.randomUUID();
        inquiry?.addEventListener('submit',event=>{event.preventDefault();if(!inquiry.reportValidity())return;run(async()=>{await request('/MyPayslips/Inquiry',{payslipId:Number(slip.dataset.id),requestId:inquiry.dataset.request,question:scope.querySelector('#payslip-question').value});await refresh();});});
    }
    if(payments)
    {
        payments.addEventListener('submit',event=>
        {
            const form=event.target;if(!form.matches('.payment-record,.payment-receipt'))return;event.preventDefault();if(!form.reportValidity())return;
            run(async()=>
            {
                if(form.matches('.payment-receipt')){const data=new FormData(form);data.append('paymentId',form.dataset.payment);await request('/PayrollPayments/Attach',data,true);}
                else
                {
                    const values=Object.fromEntries(new FormData(form));
                    await request('/PayrollPayments/Record',{resultId:Number(form.dataset.result),requestId:form.dataset.request,amount:values.amount,paidOn:values.paidOn,method:Number(values.method),status:Number(values.status),transactionCode:values.transactionCode||null,note:values.note||null,reconcilesPaymentId:values.reconcilesPaymentId?Number(values.reconcilesPaymentId):null});
                }
                await refresh();
            });
        });
    }
    inquiries?.addEventListener('submit',event=>
    {
        const form=event.target;if(!form.matches('.payroll-inquiry-response'))return;event.preventDefault();if(!form.reportValidity())return;
        run(async()=>{await request('/Payroll/Respond',{id:Number(form.dataset.id),rowVersion:form.dataset.token,response:form.elements.response.value});await refresh();});
    });
});
