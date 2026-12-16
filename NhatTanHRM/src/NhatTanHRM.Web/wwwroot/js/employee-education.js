window.AppForms.register("employee-education", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));

    const container = byId("educationContainer");
    const template = byId("educationTemplate");
    const addButton = byId("addEducation");

    // Kiểm tra trang hiện tại có phần học vấn không
    if (!container || !template || !addButton) return;



    // Cập nhật số thứ tự học vấn
    function updateEducationTitles() {
        const items = container.querySelectorAll(".education-item");

        items.forEach((item, index) => {
            item.querySelectorAll('input,select,textarea').forEach(input => {
                if (input.name) input.name = input.name.replace(/Educations\[\d+\]/, 'Educations[' + index + ']');
                if (input.id) input.id = input.id.replace(/Educations_\d+__/, 'Educations_' + index + '__');
            });
            item.querySelector(".education-title").textContent =
                "Học vấn " + (index + 1);
        });
    }

    // Thêm vùng nhập học vấn
    addButton.addEventListener("click", function () {

        const educationIndex = container.querySelectorAll(".education-item").length;
        const clone = template.content.cloneNode(true);
        const item = clone.querySelector(".education-item");

        item.querySelectorAll("[data-name]").forEach(input => {
            const field = input.dataset.name;

            input.name = `Educations[${educationIndex}].${field}`;
            input.id = `Educations_${educationIndex}__${field}`;
        });



        container.appendChild(clone);

        updateEducationTitles();
    });

    // Xóa vùng nhập học vấn
    container.addEventListener("click", function (event) {

        const removeButton = event.target.closest(".remove-education");

        if (!removeButton) return;

        removeButton.closest(".education-item").remove();

        updateEducationTitles();
    });

});
