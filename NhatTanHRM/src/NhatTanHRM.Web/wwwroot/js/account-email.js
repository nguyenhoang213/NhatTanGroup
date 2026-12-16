window.AppForms.register('account-email', scope => {
    const source = scope.querySelector('[data-account-email-map]');
    const employee = scope.querySelector('select[name="EmployeeID"]');
    const email = scope.querySelector('input[name="Email"]');
    if (!source || !employee || !email) return;
    const emails = JSON.parse(source.textContent);
    employee.addEventListener('change', () => {
        if (Object.hasOwn(emails, employee.value)) {
            email.value = emails[employee.value] || '';
            email.dispatchEvent(new Event('input', { bubbles: true }));
        }
    });
});
