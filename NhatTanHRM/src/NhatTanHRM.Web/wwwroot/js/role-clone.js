document.addEventListener("DOMContentLoaded", () => {
    const modal = document.getElementById("cloneRoleModal");
    if (!modal) return;

    const roleId = modal.querySelector("[data-clone-role-id-input]");
    const roleName = modal.querySelector("[data-clone-role-source]");
    const nameInput = modal.querySelector('input[name="name"]');

    modal.addEventListener("show.bs.modal", (event) => {
        const trigger = event.relatedTarget;
        if (!trigger || !roleId || !roleName || !nameInput) return;
        roleId.value = trigger.dataset.cloneRoleId || "";
        roleName.textContent = `Sao chép quyền từ: ${trigger.dataset.cloneRoleName || ""}`;
        nameInput.value = "";
    });

    modal.addEventListener("shown.bs.modal", () => nameInput?.focus());
});
