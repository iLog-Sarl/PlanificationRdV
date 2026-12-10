// Date au format suisse : 2026-12-10 -> 10.12.2026
window.fmtDate = function (iso) {
  if (!iso) return '';
  const [y, m, d] = iso.split('-');
  return d + '.' + m + '.' + y;
};

// Entête commune : mode jour/nuit, largeur du texte, choix du thème, réduction au défilement.
(function () {
  const ICON_MOON = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z"/></svg>';
  const ICON_SUN = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4"/></svg>';
  const ICON_LAYOUT = '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6"/></svg>';

  // Variable CSS de chaque partie du thème.
  const THEME_VARS = { bg: '--bg', surface: '--surface', text: '--text', accent: '--accent', border: '--border', hover: '--hover', menuBg: '--menu-bg', menuText: '--menu-text' };

  const $ = id => document.getElementById(id);
  const topbar = document.querySelector('.topbar');
  const status = topbar.querySelector('.status');

  status.insertAdjacentHTML('beforeend', `
    <button id="site-night" class="icon" title="Mode jour / nuit : alterne entre thème clair et sombre sur cette page" aria-label="Mode jour / nuit"></button>
    <button id="site-layout" class="icon" title="Affichage : largeur du texte et choix du thème sur cette page" aria-label="Affichage" aria-expanded="false"></button>
    <div id="site-panel" class="panel" hidden>
      <label class="f" for="site-width">Largeur du texte : <output id="site-width-val"></output></label>
      <input id="site-width" type="range" min="40" max="100" step="5" aria-label="Largeur du texte">
      <p class="f" style="margin:12px 0 6px">Thème</p>
      <div id="site-themes"></div>
    </div>`);
  $('site-layout').innerHTML = ICON_LAYOUT;

  // Préférences de ce navigateur. themeId vide : thème défini par l'admin dans Settings.
  let prefs = { night: false, width: 100, themeId: null };
  try { prefs = { ...prefs, ...JSON.parse(localStorage.getItem('planif-prefs') || '{}') }; } catch (e) { /* stockage indisponible */ }
  const savePrefs = () => { try { localStorage.setItem('planif-prefs', JSON.stringify(prefs)); } catch (e) { /* stockage indisponible */ } };

  // Liste des thèmes et thème actif, lus depuis le serveur.
  let siteThemes = null; // { active, themes: [{ id, name, colors }] }

  function chosenTheme() {
    if (window.pageTheme) return { colors: window.pageTheme };
    if (!siteThemes) return null;
    return siteThemes.themes.find(t => t.id === prefs.themeId) || siteThemes.themes.find(t => t.id === siteThemes.active) || null;
  }

  // Le thème s'applique en mode jour ; le mode nuit garde ses couleurs.
  function applyTheme() {
    const style = document.documentElement.style;
    const theme = chosenTheme();
    Object.entries(THEME_VARS).forEach(([key, cssVar]) => {
      if (theme && !prefs.night) style.setProperty(cssVar, theme.colors[key]);
      else style.removeProperty(cssVar);
    });
  }

  window.applySiteTheme = applyTheme;

  function renderThemeList() {
    const box = $('site-themes');
    const active = siteThemes && siteThemes.themes.find(t => t.id === siteThemes.active);
    const choices = [{ id: null, name: 'Thème du site' + (active ? ' (' + active.name + ')' : ''), colors: active ? active.colors : null }]
      .concat(siteThemes ? siteThemes.themes : []);
    box.replaceChildren();
    choices.forEach(t => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'ghost theme-choice';
      b.setAttribute('aria-pressed', String((t.id || null) === (prefs.themeId || null)));
      const dot = document.createElement('span');
      dot.className = 'dot';
      dot.setAttribute('aria-hidden', 'true');
      if (t.colors) dot.style.background = t.colors.accent;
      b.append(dot, document.createTextNode(' ' + t.name));
      b.onclick = () => { prefs.themeId = t.id; savePrefs(); applyPrefs(); };
      box.appendChild(b);
    });
  }

  function applyPrefs() {
    const root = document.documentElement;
    root.classList.toggle('night', !!prefs.night);
    root.style.setProperty('--w', prefs.width / 100);
    $('site-width').value = prefs.width;
    $('site-width-val').textContent = prefs.width + ' %';
    $('site-night').innerHTML = prefs.night ? ICON_SUN : ICON_MOON;
    applyTheme();
    renderThemeList();
  }

  $('site-night').onclick = () => { prefs.night = !prefs.night; savePrefs(); applyPrefs(); };
  $('site-layout').onclick = () => {
    const panel = $('site-panel');
    panel.hidden = !panel.hidden;
    $('site-layout').setAttribute('aria-expanded', String(!panel.hidden));
  };
  $('site-width').oninput = e => { prefs.width = Number(e.target.value); savePrefs(); applyPrefs(); };
  document.addEventListener('click', e => {
    const panel = $('site-panel');
    if (!panel.hidden && !panel.contains(e.target) && !e.target.closest('#site-layout')) panel.hidden = true;
  });
  window.addEventListener('scroll', () => topbar.classList.toggle('shrink', window.scrollY > 40), { passive: true });
  applyPrefs();

  fetch('/api/theme')
    .then(r => (r.ok ? r.json() : null))
    .then(t => {
      if (!t) return;
      if (typeof t.fontScale === 'number') document.documentElement.style.setProperty('--fs', String(t.fontScale / 100));
      if (Array.isArray(t.themes)) { siteThemes = t; applyPrefs(); }
    })
    .catch(() => { /* pas de thème : couleurs par défaut */ });
})();
