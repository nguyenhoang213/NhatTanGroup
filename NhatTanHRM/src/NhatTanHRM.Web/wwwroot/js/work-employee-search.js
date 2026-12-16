(() => {
    const input = document.getElementById('employeeSearch');
    const assignee = document.getElementById('AssignedToEmployeeId');
    const reviewer = document.getElementById('ReviewerEmployeeId');
    if (!input || !assignee || !reviewer) return;
    const createForm = assignee.closest('form');
    if (createForm) createForm.id = 'workCreateForm';
    let timer;
    input.addEventListener('input', () => {
        clearTimeout(timer);
        timer = setTimeout(async () => {
            const response = await fetch(`${input.dataset.url}${input.dataset.url.includes('?') ? '&' : '?'}q=${encodeURIComponent(input.value.trim())}`, { credentials: 'same-origin' });
            if (!response.ok) return;
            const people = await response.json();
            const selectedAssignee = assignee.value, selectedReviewer = reviewer.value;
            assignee.replaceChildren();
            reviewer.replaceChildren(new Option('Người giao', ''));
            for (const person of people) {
                const label = `${person.name} (${person.code}) · ${person.department ?? ''} · ${person.branch ?? ''}`;
                assignee.add(new Option(label, person.id));
                reviewer.add(new Option(label, person.id));
            }
            if ([...assignee.options].some(x => x.value === selectedAssignee)) assignee.value = selectedAssignee;
            if ([...reviewer.options].some(x => x.value === selectedReviewer)) reviewer.value = selectedReviewer;
        }, 250);
    });
})();
