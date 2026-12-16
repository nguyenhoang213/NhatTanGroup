(() => {
  const form = document.querySelector('[data-review-filters]');
  if (!form) return;
  form.addEventListener('change', () => form.requestSubmit());
})();
