window.AppForms.register("employee-contract-form", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));

    const startDate = byId("contractStartDate");
    const endDate = byId("contractEndDate");

    const salary = byId("contractSalary");
    const salaryPreview = byId("salaryPreview");

    const contractFile = byId("contractFile");
    const fileError = byId("contractFileError");

    // =====================================================
    // KIỂM TRA THỜI HẠN HỢP ĐỒNG
    // =====================================================

    if (startDate && endDate) {

        function updateEndDate() {

            endDate.min = startDate.value;

            if (startDate.value &&
                endDate.value &&
                endDate.value < startDate.value) {

                endDate.setCustomValidity(
                    "Ngày hết hạn không được trước ngày bắt đầu."
                );

            } else {

                endDate.setCustomValidity("");

            }

        }

        startDate.addEventListener("change", updateEndDate);
        endDate.addEventListener("change", updateEndDate);

        updateEndDate();

    }

    // =====================================================
    // HIỂN THỊ MỨC LƯƠNG THEO ĐỊNH DẠNG TIỀN VIỆT NAM
    // =====================================================

    if (salary && salaryPreview) {

        function updateSalaryPreview() {

            if (salary.value === "") {

                salaryPreview.textContent = "";
                return;

            }

            const amount = Number(salary.value);

            if (!Number.isFinite(amount) || amount < 0) {

                salaryPreview.textContent = "";
                return;

            }

            salaryPreview.textContent =
                new Intl.NumberFormat("vi-VN", {

                    style: "currency",
                    currency: "VND"

                }).format(amount);

        }

        salary.addEventListener("input", updateSalaryPreview);

        updateSalaryPreview();

    }

    // =====================================================
    // KIỂM TRA FILE HỢP ĐỒNG
    // =====================================================

    if (contractFile && fileError) {

        const allowedExtensions = [
            ".pdf",
            ".doc",
            ".docx",
            ".jpg",
            ".jpeg",
            ".png"
        ];

        const maxSize = 10 * 1024 * 1024;

        contractFile.addEventListener("change", function () {

            fileError.textContent = "";
            contractFile.setCustomValidity("");

            const file = contractFile.files[0];

            if (!file) return;

            const extension = file.name
                .substring(file.name.lastIndexOf("."))
                .toLowerCase();

            let message = "";

            if (!allowedExtensions.includes(extension)) {

                message = "Định dạng file không được hỗ trợ.";

            } else if (file.size === 0) {

                message = "File không có nội dung.";

            } else if (file.size > maxSize) {

                message = "Dung lượng file không được vượt quá 10MB.";

            }

            if (message) {

                fileError.textContent = message;

                contractFile.value = "";

            }

        });

    }

});
