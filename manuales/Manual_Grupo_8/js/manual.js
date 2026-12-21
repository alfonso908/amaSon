// La navegación y los capítulos funcionan también al abrir los HTML en local.
const chapters = document.querySelector('#chapters');
const mobile = matchMedia('(max-width: 899px)');
function resizeMenu() {
  chapters.open = !mobile.matches;
  chapters.querySelector('summary').tabIndex = mobile.matches ? 0 : -1;
  if (!mobile.matches) {
    const current = chapters.querySelector('[aria-current]');
    chapters.querySelector('nav').scrollTop = Math.max(0, current.offsetTop - 320);
  }
}
resizeMenu();
mobile.addEventListener('change', resizeMenu);
chapters.querySelector('summary').onclick = e => { if (!mobile.matches) e.preventDefault(); };
const english = document.documentElement.lang === 'en';
const language = document.querySelector('.langs [aria-current=false]');
function keepSection() { language.hash = location.hash; }
keepSection();
window.addEventListener('hashchange', keepSection);
try {
  if ((location.pathname.endsWith('/index.html') || location.pathname.endsWith('/')) && localStorage.getItem('amason-manual') === 'en' && !document.referrer && !location.hash) location.replace('index-en.html');
  document.querySelectorAll('.langs a').forEach(a => a.onclick = () => localStorage.setItem('amason-manual', a.lang));
} catch {}
const page = document.querySelector('#chapters [aria-current] small').textContent;
document.querySelectorAll('.bar nav a')[page === '12' ? 1 : page === '13' ? 2 : 0].classList.add('active');
// Búsqueda en todos los capítulos, sin distinguir tildes ni mayúsculas.
const input = document.querySelector('input');
const results = document.querySelector('#results');
const clean = s => s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'');
function findTopics() {
  const q = clean(input.value.trim());
  results.replaceChildren();
  results.hidden = !q;
  if (!q) return;
  const matches = entries.filter(([id,title,url,body]) => clean(id+' '+body).includes(q));
  matches.sort((a,b) => Number(clean(b[1]).includes(q)) - Number(clean(a[1]).includes(q)));
  for (const [id,title,url] of matches) {
    const a = document.createElement('a');
    a.textContent = id+' · '+title;
    a.href = url;
    results.append(a);
  }
  if (!matches.length) results.textContent = english ? 'No results. Try another word.' : 'Sin resultados. Prueba otra palabra.';
}
input.oninput = input.onfocus = findTopics;
input.onkeydown = e => { if(e.key==='Enter') results.querySelector('a')?.click(); };
document.onkeydown = e => { if(e.key==='Escape' && !results.hidden) { input.focus(); results.hidden=true; } };
document.addEventListener('click', e => { if(e.target!==input) results.hidden=true; });
document.addEventListener('focusin', e => { if(!e.target.closest('.search')) results.hidden=true; });
