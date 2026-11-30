// Aplica o tema salvo antes de o Angular carregar (sem piscar). Fica em arquivo próprio, e não inline no
// index.html, por causa da Content-Security-Policy do Nginx (script-src 'self').
(function () {
  try {
    var t = localStorage.getItem('financas_poo_theme');
    document.documentElement.setAttribute('data-theme', t === 'light' ? 'light' : 'dark');
  } catch (e) {
    document.documentElement.setAttribute('data-theme', 'dark');
  }
})();
