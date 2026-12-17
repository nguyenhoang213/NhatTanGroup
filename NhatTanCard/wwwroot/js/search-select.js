(() => {
    if (!HTMLElement.prototype.showPopover) return;

    const selector = 'select:not([multiple]):not([size]):not([data-native-select])';
    const controls = new WeakMap();
    const popup = document.createElement('div');
    const search = document.createElement('input');
    const list = document.createElement('div');
    const empty = document.createElement('p');
    let current = null;
    let matches = [];
    let active = -1;

    popup.className = 'select-popup';
    popup.setAttribute('popover', 'manual');
    search.type = 'search';
    search.placeholder = 'Tìm trong danh sách…';
    search.autocomplete = 'off';
    search.setAttribute('role', 'combobox');
    search.setAttribute('aria-expanded', 'false');
    search.setAttribute('aria-autocomplete', 'list');
    search.setAttribute('aria-controls', 'search-select-options');
    list.id = 'search-select-options';
    list.className = 'select-options';
    list.setAttribute('role', 'listbox');
    empty.className = 'select-empty';
    empty.textContent = 'Không tìm thấy kết quả.';
    empty.setAttribute('role', 'status');
    popup.append(search, list, empty);

    const normalize = text => text.toLocaleLowerCase('vi')
        .normalize('NFD').replace(/\p{M}/gu, '').replace(/đ/g, 'd')
        .replace(/(?<=\d)[.,\s](?=\d)/g, '');
    const outsideCompany = option => Boolean(option.dataset.scopeCompany && option.closest('select')?.form?.querySelector('[name=CompanyId]')?.value &&
        option.dataset.scopeCompany !== option.closest('select').form.querySelector('[name=CompanyId]').value);
    const isDisabled = option => option.disabled || outsideCompany(option) ||
        option.parentElement instanceof HTMLOptGroupElement && option.parentElement.disabled;

    function controlLabel(select) {
        if (select.getAttribute('aria-label')) return select.getAttribute('aria-label');
        const label = select.labels?.[0];
        const text = label && Array.from(label.childNodes).map(node =>
            node.nodeType === Node.TEXT_NODE || node.classList?.contains('sr-only') ? node.textContent : '').join(' ').trim();
        return text || 'Chọn giá trị';
    }

    function refresh(select) {
        const control = controls.get(select);
        if (!control) return;
        control.text.textContent = select.selectedOptions[0]?.label || control.label;
        control.button.disabled = select.matches(':disabled');
        if (select.validity.valid) control.button.removeAttribute('aria-invalid');
    }

    function close(restoreFocus = false) {
        if (!current) return;
        const { button } = current;
        current = null;
        popup.hidePopover();
        popup.remove();
        button.setAttribute('aria-expanded', 'false');
        button.removeAttribute('aria-controls');
        search.setAttribute('aria-expanded', 'false');
        search.removeAttribute('aria-activedescendant');
        if (restoreFocus && button.isConnected) button.focus({ preventScroll: true });
    }

    function place() {
        if (!current) return;
        const field = current.button;
        if (!field.isConnected || !field.getClientRects().length) return close();
        const box = field.getBoundingClientRect();
        const viewport = window.visualViewport;
        const top = viewport?.offsetTop || 0;
        const left = viewport?.offsetLeft || 0;
        const bottom = top + (viewport?.height || window.innerHeight);
        const right = left + (viewport?.width || window.innerWidth);
        const outside = box.bottom < top || box.top > bottom;
        if (outside && document.activeElement !== search) return close();
        const width = Math.min(Math.max(230, box.width), right - left - 16);
        const below = bottom - box.bottom - 12;
        const above = box.top - top - 12;
        const openAbove = below < 210 && above > below;
        const space = outside ? bottom - top - 16 : openAbove ? above : below;
        const maxHeight = Math.min(330, Math.max(space, 75));
        popup.style.width = width + 'px';
        popup.style.left = Math.max(left + 8, Math.min(box.left, right - width - 8)) + 'px';
        popup.style.maxHeight = maxHeight + 'px';
        const anchor = openAbove ? box.top - popup.offsetHeight - 4 : box.bottom + 4;
        popup.style.top = Math.max(top + 8, Math.min(anchor, bottom - popup.offsetHeight - 8)) + 'px';
    }

    function setActive(index, scroll = false) {
        list.children[active]?.classList.remove('active');
        active = index;
        const item = list.children[active];
        if (!item) {
            search.removeAttribute('aria-activedescendant');
            return;
        }
        item.classList.add('active');
        search.setAttribute('aria-activedescendant', item.id);
        if (scroll) item.scrollIntoView({ block: 'nearest' });
    }

    function render() {
        const words = normalize(search.value).trim().split(/\s+/).filter(Boolean);
        matches = Array.from(current.select.options).filter(option => {
            if (option.hidden || isDisabled(option)) return false;
            const text = normalize(option.label);
            return words.every(word => text.includes(word));
        });
        list.replaceChildren(...matches.map((option, index) => {
            const item = document.createElement('div');
            item.id = 'search-select-option-' + index;
            item.className = 'select-option';
            item.dataset.index = index;
            item.setAttribute('role', 'option');
            item.setAttribute('aria-selected', String(option.selected));
            item.textContent = option.label;
            return item;
        }));
        empty.hidden = matches.length > 0;
        const selected = matches.findIndex(option => option.selected);
        active = -1;
        setActive(selected >= 0 ? selected : matches.length ? 0 : -1);
        list.scrollTop = 0;
        place();
    }

    function open(control) {
        if (control.button.disabled) return;
        if (current === control) return close(true);
        close();
        current = control;
        const host = control.button.closest('dialog[open]') || document.body;
        host.append(popup);
        search.value = '';
        search.setAttribute('aria-label', 'Tìm ' + control.label.toLocaleLowerCase('vi'));
        search.setAttribute('aria-expanded', 'true');
        list.setAttribute('aria-label', control.label);
        control.button.setAttribute('aria-expanded', 'true');
        control.button.setAttribute('aria-controls', list.id);
        popup.showPopover();
        render();
        search.focus({ preventScroll: true });
    }

    function choose(index) {
        const option = matches[index];
        if (!current || !option) return;
        const { select } = current;
        if (option.closest('select') !== select || isDisabled(option)) return;
        const changed = select.selectedIndex !== option.index;
        select.selectedIndex = option.index;
        refresh(select);
        close(true);
        if (changed) {
            select.dispatchEvent(new Event('input', { bubbles: true }));
            select.dispatchEvent(new Event('change', { bubbles: true }));
        }
    }

    function enhance(select) {
        if (controls.has(select)) return;
        const wrapper = document.createElement('div');
        const button = document.createElement('button');
        const text = document.createElement('span');
        const label = controlLabel(select);
        wrapper.className = 'search-select';
        button.type = 'button';
        button.className = 'select-trigger';
        button.setAttribute('aria-haspopup', 'listbox');
        button.setAttribute('aria-expanded', 'false');
        text.id = 'select-display-' + (++enhance.count);
        const accessibleLabel = document.createElement('span');
        accessibleLabel.id = text.id + '-label';
        accessibleLabel.className = 'sr-only';
        accessibleLabel.textContent = label;
        button.setAttribute('aria-labelledby', accessibleLabel.id + ' ' + text.id);
        button.append(accessibleLabel, text);
        select.before(wrapper);
        wrapper.append(select, button);
        select.classList.add('search-select-source');
        select.setAttribute('aria-hidden', 'true');
        select.tabIndex = -1;
        const control = { select, button, text, label };
        controls.set(select, control);
        refresh(select);
        button.addEventListener('click', () => open(control));
        button.addEventListener('keydown', event => {
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
                event.preventDefault();
                open(control);
            }
        });
        select.addEventListener('focus', () => button.focus());
        select.addEventListener('change', () => refresh(select));
        select.addEventListener('card:refresh', () => refresh(select));
        select.addEventListener('invalid', event => {
            event.preventDefault();
            button.setAttribute('aria-invalid', 'true');
            if (!current && !select.form?.querySelector(':invalid:not(select)')) open(control);
        });
    }
    enhance.count = 0;

    search.addEventListener('input', render);
    search.addEventListener('keydown', event => {
        if (event.isComposing) return;
        if (event.key === 'Tab') {
            close(true);
            return;
        }
        if (!['ArrowDown', 'ArrowUp', 'Enter', 'Escape'].includes(event.key)) return;
        event.preventDefault();
        event.stopPropagation();
        if (event.key === 'Escape') return close(true);
        if (event.key === 'Enter') return choose(active);
        if (matches.length) {
            const step = event.key === 'ArrowDown' ? 1 : -1;
            setActive(Math.max(0, Math.min(matches.length - 1, active + step)), true);
        }
    });
    list.addEventListener('mousedown', event => event.preventDefault());
    list.addEventListener('click', event => {
        const item = event.target.closest('.select-option');
        if (item) choose(Number(item.dataset.index));
    });
    const closeOutside = event => {
        if (current && !popup.contains(event.target) && !current.button.contains(event.target)) close();
    };
    document.addEventListener('pointerdown', closeOutside, true);
    document.addEventListener('focusin', closeOutside);
    document.addEventListener('reset', event => queueMicrotask(() => event.target.querySelectorAll(selector).forEach(refresh)));
    document.addEventListener('change', event => {
        if (event.target.name !== 'CompanyId' || !event.target.form) return;
        event.target.form.querySelectorAll('select').forEach(select => {
            if (!select.querySelector('option[data-scope-company]')) return;
            if (select.selectedOptions[0] && outsideCompany(select.selectedOptions[0])) { select.value = ''; select.dispatchEvent(new Event('change', { bubbles: true })); }
            refresh(select);
        });
    });
    document.addEventListener('close', event => {
        if (event.target.contains(current?.button)) close();
    }, true);
    window.addEventListener('scroll', event => {
        if (!popup.contains(event.target instanceof Node ? event.target : null)) place();
    }, { capture: true, passive: true });
    window.addEventListener('resize', place);
    window.visualViewport?.addEventListener('resize', place);
    window.visualViewport?.addEventListener('scroll', place);

    document.querySelectorAll(selector).forEach(enhance);
    new MutationObserver(records => {
        for (const record of records) {
            const select = record.target.closest?.('select');
            if (select) {
                refresh(select);
                if (current?.select === select) render();
            }
            for (const node of record.addedNodes) {
                if (!(node instanceof Element)) continue;
                if (node.matches(selector)) enhance(node);
                node.querySelectorAll(selector).forEach(enhance);
            }
        }
        if (current && !current.button.isConnected) close();
    }).observe(document.body, { subtree: true, childList: true, attributes: true, attributeFilter: ['disabled', 'selected'] });
})();
