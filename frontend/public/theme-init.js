(function () {
  try {
    var t =
      localStorage.getItem('norte_theme') ||
      localStorage.getItem('lume_theme') ||
      localStorage.getItem('verba_theme');
    document.documentElement.setAttribute('data-theme', t === 'dark' ? 'dark' : 'light');
  } catch (e) {
    document.documentElement.setAttribute('data-theme', 'light');
  }
})();
