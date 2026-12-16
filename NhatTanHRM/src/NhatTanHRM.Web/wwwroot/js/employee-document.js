window.AppForms.register("employee-document", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));

    const container = byId("documentContainer");
    const template = byId("documentTemplate");
    const addButton = byId("addDocument");

    if (!container || !template || !addButton) return;

    function updateIndexes() {
        const items = container.querySelectorAll(".document-item");

        items.forEach((item, index) => {
            item.querySelector(".document-title").textContent =
                "Tài liệu " + (index + 1);

            item.querySelectorAll("[data-name]").forEach(input => {
                const field = input.dataset.name;
                input.name = `NewDocuments[${index}].${field}`;
                input.id = `NewDocuments_${index}__${field}`;
            });
        });
    }

    addButton.addEventListener("click", function () {
        const clone = template.content.cloneNode(true);
        container.appendChild(clone);
        updateIndexes();
    });

    container.addEventListener("click", function (event) {
        const button = event.target.closest(".remove-document");

        if (!button) return;

        button.closest(".document-item").remove();
        updateIndexes();
    });

});
