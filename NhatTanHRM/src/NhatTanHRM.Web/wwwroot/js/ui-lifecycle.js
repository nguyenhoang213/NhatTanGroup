(() => {
    'use strict';
    const initializers = new Map();
    const mounted = new WeakSet();
    const current = () => document.querySelector('#recordModal [data-record-fragment]') || document.querySelector('main.content') || document;
    function run(entry, root) {
        if (entry.roots.has(root)) return;
        entry.roots.add(root);
        entry.initialize(root);
    }
    window.AppForms = {
        register(name, initialize) {
            if (initializers.has(name)) return;
            const entry = { initialize, roots: new WeakSet() }; initializers.set(name, entry);
            if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => run(entry, current()), { once: true });
            else run(entry, current());
        },
        mount(root) {
            if (!mounted.has(root)) {
                mounted.add(root);
                root.addEventListener('invalid', event => {
                    const form = event.target.form;
                    const invalid = form && [...form.elements].find(input => input.willValidate && !input.validity.valid);
                    const pane = invalid?.closest('.tab-pane');
                    if (pane) root.querySelector('[data-bs-target="#' + CSS.escape(pane.id) + '"]')?.click();
                }, true);
            }
            for (const entry of initializers.values()) run(entry, root);
            if (window.jQuery?.validator?.unobtrusive) window.jQuery.validator.unobtrusive.parse(root);
            const error = root.querySelector('.input-validation-error');
            const pane = error?.closest('.tab-pane');
            if (pane) root.querySelector('[data-bs-target="#' + CSS.escape(pane.id) + '"]')?.click();
        }
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => window.AppForms.mount(current()), { once: true });
    else queueMicrotask(() => window.AppForms.mount(current()));
})();
