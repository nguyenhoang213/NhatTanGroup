
document.addEventListener("DOMContentLoaded", function () {

    const searchInput = document.getElementById("searchContractType");
    const table = document.getElementById("contractTypeTable");

    if (!searchInput || !table) return;

    searchInput.addEventListener("input", function () {

        const keyword = this.value.toLowerCase().trim();

        const rows = table.querySelectorAll("tr");

        rows.forEach(row => {

            const text = row.innerText.toLowerCase();

            row.style.display = text.includes(keyword)
                ? ""
                : "none";
        });

    });

});
