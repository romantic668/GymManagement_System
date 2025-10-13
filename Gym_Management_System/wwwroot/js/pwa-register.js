(function () {
  if (!('serviceWorker' in navigator)) return;
  window.addEventListener('load', function () {
    navigator.serviceWorker.register('/service-worker.js')
      .then(() => console.log('[PWA] SW registered'))
      .catch(err => console.error('[PWA] SW registration failed', err));
  });

  let deferred;
  window.addEventListener('beforeinstallprompt', (e) => {
    e.preventDefault();
    deferred = e;
    const btn = document.querySelector('#pwa-install-btn');
    if (btn) btn.hidden = false;
  });
  window.addEventListener('appinstalled', () => {
    const btn = document.querySelector('#pwa-install-btn');
    if (btn) btn.hidden = true;
    deferred = null;
  });
  document.addEventListener('click', async (e) => {
    if (e.target && e.target.id === 'pwa-install-btn') {
      if (!deferred) return;
      const result = await deferred.prompt();
      console.log('[PWA] install outcome:', result && result.outcome);
      deferred = null;
      e.target.hidden = true;
    }
  });
})();