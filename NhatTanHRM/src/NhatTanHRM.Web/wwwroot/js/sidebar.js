(() => {
  const sidebar = document.querySelector('[data-sidebar]');
  if (!sidebar) return;
  const userKey = sidebar.dataset.userKey || 'anonymous';
  const stateKey = `nt-hrms-sidebar:${userKey}`;
  const groups = [...sidebar.querySelectorAll('[data-sidebar-group]')];
  const links = [...sidebar.querySelectorAll('[data-sidebar-link]')];
  const search = sidebar.querySelector('[data-sidebar-search]');
  const isDesktop = () => window.matchMedia('(min-width:768px)').matches;
  const mobileFunctions = document.querySelector('[data-mobile-functions]');
  const functionsActive = mobileFunctions?.classList.contains('active');
  sidebar.addEventListener('show.bs.offcanvas',()=>{mobileFunctions?.setAttribute('aria-expanded','true');mobileFunctions?.classList.add('active');});
  sidebar.addEventListener('hidden.bs.offcanvas',()=>{mobileFunctions?.setAttribute('aria-expanded','false');mobileFunctions?.classList.toggle('active',!!functionsActive);});
  const normalize = value => (value || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd').toLocaleLowerCase('vi').trim();
  let stored = {};
  try { stored = JSON.parse(localStorage.getItem(stateKey) || '{}') || {}; } catch { stored = {}; }
  const storedOpen = Array.isArray(stored.open) ? stored.open : [];
  const save = () => {
    try { localStorage.setItem(stateKey, JSON.stringify({ compact: document.body.classList.contains('sidebar-compact'),
      open: groups.filter(group => group.open).map(group => group.dataset.sidebarGroup) })); } catch { /* Storage may be unavailable. */ }
  };
  const activeGroup = group => group.dataset.activeGroup === 'true';
  if (isDesktop() && stored.compact) document.body.classList.add('sidebar-compact');
  groups.forEach(group => {
    group.open = activeGroup(group) || storedOpen.includes(group.dataset.sidebarGroup);
    group.addEventListener('toggle', () => {
      if (document.body.classList.contains('sidebar-compact'))
        document.body.classList.toggle('sidebar-compact-group-open', groups.some(item => item.open));
      if (!search?.value) save();
    });
  });
  const collapse = sidebar.querySelector('[data-sidebar-collapse]');
  collapse?.addEventListener('click', () => {
    document.body.classList.toggle('sidebar-compact');
    document.body.classList.remove('sidebar-compact-group-open');
    collapse.setAttribute('aria-label', document.body.classList.contains('sidebar-compact') ? 'Mở rộng sidebar' : 'Thu nhỏ sidebar');
    collapse.title = collapse.getAttribute('aria-label');
    save();
  });
  const openBeforeSearch = new Map();
  search?.addEventListener('input', () => {
    const term = normalize(search.value);
    if (term && openBeforeSearch.size === 0) groups.forEach(group => openBeforeSearch.set(group, group.open));
    links.forEach(link => { link.hidden = !!term && !normalize(link.textContent).includes(term); });
    groups.forEach(group => {
      const visible = !!group.querySelector('[data-sidebar-link]:not([hidden])');
      group.hidden = !!term && !visible;
      if (term && visible) group.open = true;
      if (!term && openBeforeSearch.has(group)) group.open = activeGroup(group) || openBeforeSearch.get(group);
    });
    sidebar.querySelectorAll('.menu-title').forEach(title => {
      const next = title.nextElementSibling;
      let item = next, visible = false;
      while (item && !item.classList.contains('menu-title')) {
        if (!item.hidden && (item.matches('[data-sidebar-link]') || item.matches('[data-sidebar-group]'))) visible = true;
        item = item.nextElementSibling;
      }
      title.hidden = !!term && !visible;
    });
    const empty = sidebar.querySelector('[data-sidebar-empty]');
    if (empty) empty.hidden = !term || links.some(link => !link.hidden);
    if (!term) openBeforeSearch.clear();
  });
  links.forEach(link => link.addEventListener('click', () => {
    if (isDesktop()) return;
    const instance = window.bootstrap?.Offcanvas.getInstance(sidebar);
    instance?.hide();
  }));
  sidebar.addEventListener('hidden.bs.offcanvas', () => {
    if (!document.querySelector('.offcanvas.show')) {
      document.querySelectorAll('.offcanvas-backdrop').forEach(backdrop => backdrop.remove());
      document.body.classList.remove('modal-open');
      document.body.style.removeProperty('overflow');
      document.body.style.removeProperty('padding-right');
    }
  });
})();

(() => {
  'use strict';
  const mobile = window.matchMedia('(max-width: 767.98px)');
  let overlay, timeout;
  const reset = () => {
    clearTimeout(timeout);
    document.body.classList.remove('mobile-navigation-loading');
    document.querySelector('main.content')?.removeAttribute('aria-busy');
    if (overlay) overlay.hidden = true;
  };
  window.addEventListener('click', event => {
    const link = event.target.closest?.('.mobile-bottom-nav a[href]');
    if (!link || !mobile.matches || event.defaultPrevented || event.button !== 0 ||
        event.ctrlKey || event.metaKey || event.shiftKey || event.altKey ||
        link.hasAttribute('download') || (link.target && link.target !== '_self')) return;
    const url = new URL(link.href, location.href);
    if (url.origin !== location.origin || !/^https?:$/.test(url.protocol) ||
        (url.pathname === location.pathname && url.search === location.search && url.hash)) return;
    if (document.body.classList.contains('mobile-navigation-loading')) {
      event.preventDefault();
      return;
    }
    if (!overlay) {
      overlay = document.createElement('div');
      overlay.className = 'mobile-navigation-loader';
      overlay.setAttribute('role', 'status');
      overlay.setAttribute('aria-live', 'polite');
      const spinner = document.createElement('span');
      spinner.className = 'mobile-navigation-spinner';
      spinner.setAttribute('aria-hidden', 'true');
      const label = document.createElement('span');
      label.textContent = 'Đang tải…';
      overlay.append(spinner, label);
      document.body.append(overlay);
    }
    overlay.hidden = false;
    document.body.classList.add('mobile-navigation-loading');
    document.querySelector('main.content')?.setAttribute('aria-busy', 'true');
    timeout = setTimeout(reset, 15000);
  });
  window.addEventListener('pageshow', reset);
  window.addEventListener('pagehide', reset);
  mobile.addEventListener('change', reset);
})();
