
(() => {

    window.deleteEmployeeDocument = async function (employeeId, documentId, button) {

        if (!confirm("Bạn có chắc chắn muốn xóa tài liệu này không?")) {
            return;
        }

        const active = button?.closest("[data-record-fragment]") || document.querySelector("main.content") || document;
        const token = active.querySelector(
            'input[name="__RequestVerificationToken"]'
        );

        if (!token) {
            alert("Không tìm thấy mã xác thực. Vui lòng tải lại trang.");
            return;
        }

        const form = document.createElement("form");

        form.method = "POST";
        form.action = "/Employee/DeleteDocument";

        const fields = {
            "__RequestVerificationToken": token.value,
            "employeeId": employeeId,
            "documentId": documentId
        };

        Object.keys(fields).forEach(function (key) {

            const input = document.createElement("input");

            input.type = "hidden";
            input.name = key;
            input.value = fields[key];

            form.appendChild(input);
        });

        if (window.RecordModal?.contains(button)) {
            button.disabled = true;
            try {
                const response = await fetch(form.action, { method: 'POST', credentials: 'same-origin', cache: 'no-store', body: new FormData(form), headers: { 'X-Record-Modal': '1', 'X-Requested-With': 'XMLHttpRequest' } });
                if (!response.ok || response.redirected || !(response.headers.get('content-type') || '').includes('application/json')) throw new Error('Cannot confirm document deletion.');
                const result = await response.json();
                if (!result.success || Number(result.deletedDocumentId) !== Number(documentId)) throw new Error('Cannot confirm document deletion.');
                button.closest('tr')?.remove();
            } catch { alert('Không thể xóa tài liệu. Vui lòng kiểm tra quyền và thử lại.'); }
            finally { button.disabled = false; }
        } else {
            document.body.appendChild(form); form.submit();
        }
    };

})();
