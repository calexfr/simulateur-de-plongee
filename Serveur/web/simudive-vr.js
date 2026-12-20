'use strict';
/* SIMUDIVE VR : relie la console Simudive aux casques.
   Les casques envoient leur état au serveur (UDP), qui le transmet ici par /events.
   Simudive ne simule plus les deux plongeurs : il suit les casques, et garde ses propres calculs
   (décompression, alarmes, journal, débriefing). Chargé avant le script principal de simudiveVR.html. */
window.SimudiveVR = (() => {
  const OFFLINE_MS = 4000;           // sans nouvelles au-delà : casque hors ligne
  const LIVE = ['e_courant', 'e_visib', 'e_tEau']; // réglages que le DP peut changer pendant la plongée
  const MSG_MS = 20000;              // un message part dans les consignes pendant ce temps, puis s'efface
  const PRESETS = ['Tout va bien ?', 'Vérifiez votre air', 'Restez près de votre binôme', 'Ralentissez la remontée', 'Faites demi-tour', 'Remontez à 5 m : palier', 'Remontez doucement, fin de plongée'];
  const NEAR = 5, FAR = 10;          // distance du binôme (m) : ensemble, s'éloigne, séparé
  const headsets = new Map();        // id -> {p: dernier paquet, seen, name}
  const slots = [null, null];        // id du casque suivi par P1 et P2
  const messages = [null, null];     // dernier message envoyé à chaque plongeur : {id, text, at, shown}
  let messageId = 0;
  let api = null, linkOk = false, t0 = 0;
  let session = 0, lastOrders = '', pending = false, ordersOk = true; // session : numéro de la plongée lancée par le DP

  const online = h => !!h && performance.now() - h.seen < OFFLINE_MS;
  const headset = i => (slots[i] ? headsets.get(slots[i]) : null) || null;
  // Le casque renvoie le numéro de la plongée dont il a appliqué les réglages. Avant, il finit encore l'ancienne.
  // L'appli d'origine de Fabrice ne l'envoie pas : on la suit telle quelle.
  const ready = h => h.p.session === undefined || h.p.session === session;
  const labelOf = (id, h) => (h && h.name) || ('Casque ' + id);

  /* ---------- réception ---------- */
  function receive(p, age) {
    if (!p || !p.id) return;
    const id = String(p.id);
    let h = headsets.get(id);
    if (!h) { h = { p: null, seen: -1e9, name: '', tissueTime: null }; headsets.set(id, h); }
    const now = performance.now();
    h.seen = Math.max(h.seen, now - (age || 0) * 1000);
    h.name = p.name || '';
    h.p = p;
    // Un casque en direct prend la première place libre. Les places déjà prises ne bougent pas toutes seules.
    if (online(h) && !slots.includes(id)) {
      const free = slots.indexOf(null);
      if (free >= 0) slots[free] = id;
    }
    const i = slots.indexOf(id);
    if (i >= 0) track(i, h);
  }

  /* Les tissus avancent avec le temps de plongée du casque, à chaque paquet :
     le calcul reste juste même si l'onglet de la console est caché. */
  function track(i, h) {
    const t = +h.p.time || 0, before = h.ready ? h.tissueTime : null;
    h.ready = ready(h);
    h.tissueTime = t;
    if (!api || before === null || !h.ready || api.state.phase !== 'dive') return;
    const d = api.divers()[i];
    if (!d) return;
    if (t + 1 < before) {
      api.logEvent(d, 'Le casque a recommencé une plongée', 'yel');
      return;
    }
    const dt = t - before;
    if (dt > 0) api.loadTissues(d, Math.max(0, +h.p.depth || 0), dt / 60);
  }

  function onMessage(m) {
    if (m.type === 'snapshot') m.divers.forEach(p => receive(p, p.age));
    else if (m.type === 'diver') receive(m.diver, 0);
    else if (m.type === 'presence') {
      const now = performance.now();
      for (const p of m.divers) { const h = headsets.get(p.id); if (h) h.seen = Math.max(h.seen, now - p.age * 1000); }
    } else if (m.type === 'rename') { const h = headsets.get(m.id); if (h) h.name = m.name || ''; }
  }

  function connect() {
    const es = new EventSource('events');
    es.onopen = () => { linkOk = true; lastOrders = ''; }; // serveur relancé : il a oublié les consignes
    es.onerror = () => { linkOk = false; };
    es.onmessage = e => { try { onMessage(JSON.parse(e.data)); } catch (err) { console.error(err); } };
  }

  /* ---------- remplace la physique de Simudive ---------- */
  function step(d, dt) {
    const h = headset(d.i);
    if (!h || !h.p || !ready(h)) return;
    const p = h.p, depth = Math.max(0, +p.depth || 0), env = api.env();
    // Lissage court entre deux paquets (5 par seconde).
    d.depth += (depth - d.depth) * (1 - Math.exp(-dt / 0.12));
    d.rate = online(h) ? (+p.ascent || 0) : 0;
    d.v = -d.rate / 60;
    d.bar = +p.tank || 0;
    d.outOfAir = d.bar <= 0;
    if (d.outOfAir) d.stats.outOfAir = true;
    d.bcdN = (+p.bcd || 0) * api.pamb(d.depth);
    d.Bnet = +p.buoyancy || 0;
    d.maxDepth = Math.max(d.maxDepth, depth);
    if (depth > 1.2) d.dived = true;
    d.dtime = +p.time || 0;
    if (d.dived && depth > env.profMax) d.stats.maxOver = Math.max(d.stats.maxOver, depth);
    if (d.dived && depth > 1 && d.rate > d.stats.maxRate) { d.stats.maxRate = d.rate; d.stats.maxRateDepth = depth; }

    if (online(h) && depth > 0.5 && !d.outOfAir) {
      const P = api.pamb(depth);
      d.stats.gasL += (+p.lpm || 0) / 60 * P * dt;
      d.stats.pInt += P * dt / 60;
    }
    api.safetyStop(d, dt);
    if (d.al.palier && d.al.palier.on) d.stats.decoMiss += dt;
    api.updateVars(d, dt);
    // Consommation voulue par Simudive (fatigue, froid, essoufflement, panique) : elle part vers le casque.
    d.sacVoulu = d.sac;
    // La consommation affichée est celle que le casque mesure, effort du palmage compris.
    d.sac = +p.lpm || d.sac;
    if (d.modes.conso !== 'M') d.vars.conso = Math.max(0, Math.min(100, (d.sac - 10) / 0.4));

    if (p.breaths > h.breaths && online(h) && depth > 0.3) for (let n = 0; n < 6; n++) api.spawnBubble(d);
    h.breaths = p.breaths;
    if (h.wasOnline !== undefined && h.wasOnline !== online(h)) {
      api.logEvent(d, online(h) ? 'Casque de nouveau en direct' : 'Casque hors ligne', online(h) ? 'ok' : 'red');
    }
    h.wasOnline = online(h);
  }

  /* Distances entre les deux plongeurs, en mètres ; null si l'un des deux manque. */
  function distance() {
    const a = headset(0), b = headset(1);
    if (!online(a) || !online(b) || !a.p || !b.p) return null;
    const dx = a.p.x - b.p.x, dz = a.p.z - b.p.z, dy = a.p.depth - b.p.depth;
    return { total: Math.hypot(dx, dy, dz), flat: Math.hypot(dx, dz) };
  }
  const distanceColor = m => (m > FAR ? '#ef476f' : m > NEAR ? '#ffd166' : '#3ddc84');

  /* ---------- consignes du DP vers les casques ---------- */
  // Même calcul de flottabilité que Simudive : le casque reçoit la part fixe et celle de la combinaison.
  function consigne(d) {
    const env = api.env(), p = d.p, b = api.ballast(p);
    return {
      v: 1, session, phase: api.state.phase,
      // fixés au départ
      profMax: env.profMax, dureeMax: env.dureeMax, miPression: env.miPression, reserve: env.reserve, dtrMax: env.dtrMax,
      rho: env.rhoW, fixe: b.fixed, combiLitres: b.suitLitres, etanche: b.dry,
      bloc: d.vol, pression: p.pression, fO2: d.fO2, ppo2: d.ppo2max, pmu: d.pmu, gfL: d.gfL, gfH: d.gfH,
      // modifiables pendant la plongée
      sac: Math.round((d.sacVoulu || d.sac) * 10) / 10,
      essouf: Math.round(d.vars.essouf), panique: Math.round(d.vars.panique),
      sansAide: document.body.classList.contains('noaid') ? 1 : 0,
      courant: env.courant, tEau: env.tEau, visib: Math.max(3, Math.min(35, env.visib)),
      ...currentMessage(d.i),
    };
  }

  /* ---------- messages du DP ---------- */
  function sendMessage(text, targets) {
    text = text.trim();
    if (!text) return;
    messageId = Math.max(messageId + 1, Math.floor(Date.now() / 1000));
    for (const i of targets) {
      messages[i] = { id: messageId, text, at: performance.now(), shown: false };
      const d = api.divers()[i];
      if (d && api.state.phase === 'dive') api.logEvent(d, 'message du DP « ' + text + ' »', '');
    }
    sendOrders();
  }
  const currentMessage = i => { const m = messages[i]; return m && performance.now() - m.at < MSG_MS ? { msgId: m.id, msg: m.text } : {}; };

  function sendOrders() {
    if (!api || pending) return;
    if (!session) session = Math.floor(Date.now() / 1000); // avant la première mise à l'eau, seuls les messages comptent
    const casques = {};
    for (const d of api.activeDivers()) if (slots[d.i]) casques[slots[d.i]] = consigne(d);
    const body = JSON.stringify({ casques });
    if (body === lastOrders) return; // le serveur répète lui-même les consignes aux casques
    pending = true;
    fetch('dp', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body })
      .then(r => { ordersOk = r.ok; if (r.ok) lastOrders = body; })
      .catch(() => { ordersOk = false; })
      .finally(() => { pending = false; });
  }

  /* ---------- interface ---------- */
  function buildUI() {
    document.body.classList.add('vr');
    for (let i = 0; i < 2; i++) {
      const box = document.createElement('div');
      box.className = 'sec vrlink';
      const dot = document.createElement('span'), sel = document.createElement('select'), info = document.createElement('span');
      dot.className = 'vrdot'; info.className = 'vrinfo';
      sel.title = 'Casque suivi par ce plongeur';
      sel.onchange = () => {
        const id = sel.value || null, other = 1 - i;
        if (id && slots[other] === id) slots[other] = slots[i]; // échange P1 / P2
        slots[i] = id;
      };
      box.append(dot, sel, info);
      document.querySelector('#col' + (i + 1) + ' h2').after(box);
    }
    const list = document.createElement('datalist');
    list.id = 'vrPresets';
    list.append(...PRESETS.map(t => new Option(t, t)));
    document.body.append(list);
    document.querySelectorAll('.vrlink').forEach((link, i) => {
      const box = document.createElement('div'), input = document.createElement('input'), info = document.createElement('span');
      box.className = 'sec vrmsg'; info.className = 'vrinfo';
      input.maxLength = 80; input.placeholder = 'Message au plongeur ' + (i + 1); input.setAttribute('list', 'vrPresets');
      const button = (label, targets) => {
        const b = document.createElement('button');
        b.className = 'tbtn'; b.textContent = label;
        b.onclick = () => { sendMessage(input.value, targets()); input.value = ''; };
        return b;
      };
      const one = button('Envoyer', () => [i]), both = button('Aux deux', () => api.activeDivers().map(d => d.i));
      input.onkeydown = e => { if (e.key === 'Enter') one.click(); };
      box.append(input, one, both, info);
      link.after(box);
    });
    for (const id of LIVE) {
      const el = document.getElementById(id);
      el.addEventListener('change', () => {
        if (api.state.phase !== 'dive') return;
        const label = document.querySelector(`label[for="${id}"]`).textContent;
        api.logEvent(null, 'Imprévu · ' + label + ' : ' + (el.selectedOptions ? el.selectedOptions[0].textContent : el.value), 'yel');
      });
    }
    setInterval(refreshUI, 500);
    refreshUI();
  }

  function refreshUI() {
    document.querySelectorAll('.vrlink').forEach((box, i) => {
      const [dot, sel, info] = box.children, h = headset(i), on = online(h);
      const wanted = [['', 'Aucun casque']].concat([...headsets].map(([id, x]) => [id, labelOf(id, x)]));
      const key = JSON.stringify(wanted);
      if (sel.dataset.key !== key && document.activeElement !== sel) {
        sel.replaceChildren(...wanted.map(([v, l]) => new Option(l, v)));
        sel.dataset.key = key;
      }
      if (document.activeElement !== sel) sel.value = slots[i] || '';
      dot.style.background = on ? '#3ddc84' : h ? '#ef476f' : '#6b7785';
      const battery = h && h.p && h.p.battery > 0 ? ' · ' + Math.round(h.p.battery * 100) + ' %' : '';
      info.textContent = !linkOk ? 'serveur injoignable' : !ordersOk ? 'consignes non transmises' : !h ? 'en attente' : (!on ? 'hors ligne' : api.state.phase === 'dive' && !ready(h) ? 'réglages en attente' : 'en direct') + battery;
    });
  }

  function refreshMessages() {
    document.querySelectorAll('.vrmsg').forEach((box, i) => {
      const m = messages[i], h = headset(i);
      if (m && h && h.p.msgId === m.id) m.shown = true;
      box.lastChild.textContent = !m ? '' : m.shown ? '✓ affiché dans le casque' : performance.now() - m.at < MSG_MS ? 'envoi…' : 'non reçu';
    });
  }

  return {
    LIVE,
    init(hooks) { api = hooks; buildUI(); connect(); setInterval(sendOrders, 500); setInterval(refreshMessages, 300); },
    start() { t0 = performance.now(); session = Math.floor(Date.now() / 1000); for (const h of headsets.values()) { h.wasOnline = undefined; h.breaths = h.p ? h.p.breaths : 0; } },
    time: () => (performance.now() - t0) / 1000,
    step, distance, distanceColor, NEAR, FAR,
  };
})();
