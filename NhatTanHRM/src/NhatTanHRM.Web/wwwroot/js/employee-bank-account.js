window.AppForms.register("employee-bank-account", scope => {
    const byId = id => scope.querySelector("#" + CSS.escape(id));

    const container = byId("bankAccountContainer");
    const template = byId("bankAccountTemplate");
    const addButton = byId("addBankAccount");

    if (!container || !template || !addButton) return;

    function updateIndexes() {
        const items = container.querySelectorAll(".bank-account-item");

        items.forEach((item, index) => {
            item.querySelector(".bank-account-title").textContent =
                "Tài khoản ngân hàng " + (index + 1);

            item.querySelectorAll("[data-name]").forEach(input => {
                const field = input.dataset.name;
                input.name = `BankAccounts[${index}].${field}`;
                input.id = `BankAccounts_${index}__${field}`;
            });
        });
    }

    addButton.addEventListener("click", function () {
        const clone = template.content.cloneNode(true);
        container.appendChild(clone);
        updateIndexes();
    });

    container.addEventListener("click", function (event) {
        const button = event.target.closest(".remove-bank-account");

        if (!button) return;

        button.closest(".bank-account-item").remove();
        updateIndexes();
    });

});
