window.AppForms.register("employee-emergency-contact", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));

    const container = byId("emergencyContactContainer");
    const template = byId("emergencyContactTemplate");
    const addButton = byId("addEmergencyContact");

    if (!container || !template || !addButton) return;

    function updateIndexes() {
        const items = container.querySelectorAll(".emergency-contact-item");

        items.forEach((item, index) => {
            item.querySelector(".emergency-contact-title").textContent =
                "Người thân " + (index + 1);

            item.querySelectorAll("[data-name]").forEach(input => {
                const field = input.dataset.name;
                input.name = `EmergencyContacts[${index}].${field}`;
                input.id = `EmergencyContacts_${index}__${field}`;
            });
            item.querySelectorAll("[data-label-for]").forEach(label => {
                label.htmlFor = `EmergencyContacts_${index}__${label.dataset.labelFor}`;
            });
            item.querySelectorAll("[data-validation-for]").forEach(message => {
                message.dataset.valmsgFor = `EmergencyContacts[${index}].${message.dataset.validationFor}`;
            });
        });
    }

    addButton.addEventListener("click", function () {
        const clone = template.content.cloneNode(true);
        container.appendChild(clone);
        updateIndexes();
    });

    container.addEventListener("click", function (event) {
        const button = event.target.closest(".remove-emergency-contact");

        if (!button) return;

        button.closest(".emergency-contact-item").remove();
        updateIndexes();
    });

    updateIndexes();

});
