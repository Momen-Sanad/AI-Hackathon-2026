// Runs before the page is drawn, so that nobody sees the wrong language first.
try {
  var lang = localStorage.getItem('thoth.lang') || ((navigator.language || '').toLowerCase().startsWith('ar') ? 'ar' : 'en');
  document.documentElement.lang = lang;
  document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
} catch (e) { /* storage is switched off */ }
