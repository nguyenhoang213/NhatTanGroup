document.addEventListener('click', event => {
    const button = event.target.closest('#exportEmployees');
    if (button) {
        const url = new URL(button.dataset.url, location.origin);
        url.searchParams.set('keyword', document.getElementById('searchEmployee').value.trim());
        url.searchParams.set('branchId', document.getElementById('filterBranch').value);
        url.searchParams.set('active', document.getElementById('filterEmployeeStatus').value);
        location.href = url.href;
    }
});
