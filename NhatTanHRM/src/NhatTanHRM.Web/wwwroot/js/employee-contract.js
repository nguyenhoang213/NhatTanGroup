
document.addEventListener("DOMContentLoaded", function () {

    const searchInput = document.getElementById("searchContract");
    const filterStatus = document.getElementById("filterStatus");
    const table = document.getElementById("contractTable");

    if (!searchInput || !filterStatus || !table) return;

    function filterContracts() {

        const keyword = searchInput.value.toLowerCase().trim();
        const status = filterStatus.value;

        const rows = table.querySelectorAll("tr[data-status]");

        rows.forEach(row => {

            const text = row.innerText.toLowerCase();

            const matchKeyword = text.includes(keyword);

            const matchStatus =
                status === "" || row.dataset.status === status;

            row.style.display =
                matchKeyword && matchStatus ? "" : "none";

        });

    }

    searchInput.addEventListener("input", filterContracts);

    filterStatus.addEventListener("change", filterContracts);

});
