// OUR OWN numbers, which the game has only while Bf1Guns.On is false; what is in it now: bf1.js.
// How long each gun takes to down a man (100 health), at each range: reads the numbers out of
// WeaponProfiles.cs, EliteRules.cs and BoltActionRifle.cs and lets it be shot out 4000 times, with
// the game's own spread, recoil, damage bands, hitboxes and reloads and a player of middling skill.
// node tools/Balance/balance.js [folder of another copy of the three files]; ELITES=1 = only the fights with the elites
const fs = require('fs'), path = require('path');
const here = path.resolve(__dirname, '../..'), from = process.argv[2];
const read = (dir, name) => fs.readFileSync(from ? path.join(from, name) : path.join(here, 'Assets/Scripts', dir, name), 'utf8');
const guns = {};
const text = read('Weapons', 'WeaponProfiles.cs');
for (const m of text.matchAll(/(?:case WeaponId\.(\w+)|default):\s*return new WeaponProfile\s*\{([\s\S]*?)\n\s*\};/g)) {
  const g = {}; for (const f of m[2].matchAll(/^\s*(\w+) = ([^,\n]+),?\s*$/gm)) { const v = f[2].trim(); g[f[1]] = /^[\d.]+f?$/.test(v) ? parseFloat(v) : v; }
  guns[m[1] || 'BoltAction'] = g;
}
const kits = {}, rules = read('Networking', 'EliteRules.cs');
for (const m of rules.matchAll(/case EliteKind\.(\w+):\s*return new EliteKit\s*\{([\s\S]*?)\n\s*\};/g)) {
  const k = {}; for (const f of m[2].matchAll(/(\w+) = ([\w.]+?)f?(?=[,\s}])/g)) k[f[1]] = isNaN(parseFloat(f[2])) ? f[2] : parseFloat(f[2]); k.Health = 100 / (1 - parseFloat(process.env.ARMOUR || rules.match(new RegExp(k.Armour + ' = ([\\d.]+)f'))?.[1] || 0)); kits[m[1]] = k; // 100, and the armour takes most of a bullet: as many as this much health would
}
const rifle = read('Weapons', 'BoltActionRifle.cs'), setUp = n => parseFloat(rifle.match(new RegExp('public float deployed' + n + 'Multiplier = ([\\d.]+)'))[1]);
const steadySpread = setUp('Spread'), steadyKick = setUp('Recoil');
const arm = (g, k) => {
  g = { ...g }; const x = (v, b) => b ? v * b : v;
  if (k.GunAutomatic) g.fireMode = 'WeaponFireMode.Automatic', g.useRapidFirePenalty = 'false';
  if (/Automatic/.test(g.fireMode) && !k.GunAutomatic) { g.hipRecoilMultiplier = x(g.hipRecoilMultiplier, k.GunInterval); g.aimRecoilMultiplier = x(g.aimRecoilMultiplier, k.GunInterval); }
  g.fireInterval = x(g.fireInterval, k.GunInterval); g.clipSize = Math.round(x(g.clipSize, k.GunRounds)); g.reloadTime = x(g.reloadTime, k.GunReload);
  g.baseInaccuracyAngle = x(g.baseInaccuracyAngle, k.GunSpread);
  if (k.GunView) { g.aimFieldOfView = k.GunView; g.low = true; }                     // held by its handle: steadying tames the kick alone
  if (k.GunDamage) { const s = k.GunDamage / g.damageClose; g.damageClose *= s; g.damageMid *= s; g.damageLong *= s; }
  return g;
};
const says = (n, or) => { const m = text.match(new RegExp('const float ' + n + ' = ([\\d.]+)')); return m ? parseFloat(m[1]) : or; };
for (const n in guns) { const shot = /hotgun|SawnOff/.test(n), slow = /Bolt|Tank|Flame/.test(n); guns[n].limbs = slow ? 0.75 : says(shot ? 'BuckshotLimbs' : 'OtherLimbs', 0.75); guns[n].belly = /Bolt|Tank/.test(n) ? says('BoltActionBelly', 1) : 1; guns[n].headTimes = shot ? says('BuckshotHead', 2) : 2; }
const burn = parseFloat(rules.match(/FlameBurnPerSecond = ([\d.]+)/)[1]); guns.Flamethrower.burns = true; guns.TankGewehr.pierces = guns.Flamethrower.pierces = true; // an elite's armour (DamageRules)
const metresOf = v => typeof v === 'number' ? v : /Buckshot/.test(v) ? 250 : /Flame/.test(v) ? 15 : 700;
for (const n in guns) guns[n].range = metresOf(guns[n].range);
let seed = 7; const rnd = () => (seed = (seed * 48271) % 2147483647) / 2147483647, gauss = () => Math.sqrt(-2 * Math.log(rnd() + 1e-12)) * Math.cos(6.28318 * rnd());
const rad = Math.PI / 180;
// Metres right and up of where he is aimed at (1.3 m up): 2 his head, 1 his chest, 0.5 his belly, 0.75 a limb.
const part = (x, y) => { if (x * x + (y - 0.38) ** 2 < 0.0169) return 2; const w = Math.abs(x); if (y > -0.4 && y < 0.24 && w < 0.19) return y > -0.03 ? 1 : 0.5; if (y > -0.45 && y < 0.2 && w < 0.31) return 0.75; if (y > -1.3 && y <= -0.4 && w > 0.03 && w < 0.2) return 0.75; return 0; };
// told: every hit is written down there (when, how much), as many as it takes.
function fight(g, metres, how, health = 100, head = 1, told = null) {
  const pen = [1, 0.5, 0.25], auto = /Automatic/.test(g.fireMode), pellets = g.pelletsPerShot || 1, rapid = /true/.test(g.useRapidFirePenalty);
  let spread = g.baseInaccuracyAngle + (how.walk ? g.movingInaccuracyPenalty : 0); if (how.aim) spread *= g.aimingInaccuracyMultiplier; else spread += g.hipInaccuracyPenalty || 0; if (how.setup && !g.low) spread *= steadySpread;
  const kick = g.cameraPitchKick * (how.aim ? g.aimRecoilMultiplier : g.hipRecoilMultiplier) * (how.setup ? steadyKick : 1);
  const own = how.aim ? Math.max(0.05, 0.4 * g.aimFieldOfView / 60) : 1.1;         // degrees his own hand is off by
  const lead = 3 * metres / g.muzzleVelocity * 0.2;                                  // a man walking across, a fifth misjudged
  let t = 0, left = g.clipSize, up = 0, chain = 0, hurt = 0, lit = 0;
  if (metres > g.range) return 20;
  if (g.pierces) health = Math.min(health, 100);
  for (let n = 0; n < 400 && t < 20; n++) {
    if (lit > 0) hurt += burn * g.fireInterval;
    const before = hurt;
    const s = spread * (rapid && chain > 0 ? 1 + Math.max(0.25, 1 - 0.5 * (chain - 1)) : 1);
    const a = rnd() * 6.28318, r = rnd() * Math.tan(s * rad) * metres;
    const x0 = Math.cos(a) * r + gauss() * Math.tan(own * rad) * metres + gauss() * lead, y0 = Math.sin(a) * r + gauss() * Math.tan(own * rad) * metres + Math.tan(up * rad) * metres;
    const band = metres <= g.closeRangeEnd ? g.damageClose : metres <= g.midRangeEnd ? g.damageMid : g.damageLong;
    for (let p = 0; p < pellets; p++) { let x = x0, y = y0; if (pellets > 1) { const b = rnd() * 6.28318, q = rnd() * Math.tan(g.pelletSpreadAngle * 0.5 * rad) * metres; x += Math.cos(b) * q; y += Math.sin(b) * q; } const k = part(x, y); hurt += k === 2 ? (1 + head * (g.headTimes - 1)) * g.damageClose : (k === 0.75 ? g.limbs : k === 0.5 ? g.belly : k) * band; if (k && g.burns) lit = 1; }
    if (told && hurt > before) told.push([t, hurt - before]);
    if (hurt >= health - 0.01) return t;
    up += kick * (auto ? 0.3 : 1) + gauss() * 0.2 * kick; chain = g.fireInterval <= 1 ? chain + 1 : 0;
    let wait = g.fireInterval;
    if (--left <= 0) { wait = Math.max(wait, /true/.test(g.shellByShellReload) ? g.reloadTime * Math.min(2, g.clipSize) : g.reloadTime); left = /true/.test(g.shellByShellReload) ? Math.min(2, g.clipSize) : g.clipSize; chain = 0; }
    t += wait; up *= Math.exp(-wait / 0.18);
  }
  return 20;
}
const ranges = [5, 10, 20, 35, 50, 75, 100, 150, 200];
const row = (name, g, how, health) => { const cells = ranges.map(m => { let all = 0; for (let i = 0; i < 4000; i++) all += fight(g, m, how, health); const s = all / 4000; return (s > 9.9 ? '-' : s.toFixed(2)).padStart(6); }); console.log(name.padEnd(34) + cells.join('')); };
const aim = { aim: true }, setup = { aim: true, setup: true }, hip = { walk: true };
if (require.main !== module) { module.exports = { guns, kits, fight, part, gauss, rnd, rad, aim, setup, hip, steadySpread, steadyKick }; return; } // bf1.js
const head = w => console.log('\n' + w.padEnd(34) + ranges.map(r => (r + ' m').padStart(6)).join(''));
if (process.env.ELITES) { elites(); process.exit(); }
head('AIMED, seconds till he is down');
for (const [n, id] of [['Submachine gun', 'Mp18'], ['Shotgun', 'Shotgun'], ['Sawn-off', 'SawnOff'], ['Semi-auto rifle', 'SemiAutoRifle'], ['Bolt-action rifle', 'BoltAction'], ['Scoped rifle', 'ScopedBoltAction'], ['Machine gun, not set up', 'Lmg'], ['Pistol', 'Pistol']]) row(n, guns[id], aim);
row('Machine gun, set up', guns.Lmg, setup);
head('AIMED, till he is dead (150)');
for (const [n, id] of [['Submachine gun', 'Mp18'], ['Shotgun', 'Shotgun'], ['Sawn-off', 'SawnOff'], ['Semi-auto rifle', 'SemiAutoRifle'], ['Bolt-action rifle', 'BoltAction'], ['Machine gun, not set up', 'Lmg'], ['Pistol', 'Pistol']]) row(n, guns[id], aim, 150);
head('WALKING, FROM THE HIP');
for (const [n, id] of [['Submachine gun', 'Mp18'], ['Shotgun', 'Shotgun'], ['Sawn-off', 'SawnOff'], ['Semi-auto rifle', 'SemiAutoRifle'], ['Bolt-action rifle', 'BoltAction'], ['Scoped rifle', 'ScopedBoltAction'], ['Machine gun', 'Lmg'], ['Pistol', 'Pistol']]) row(n, guns[id], hip);
head('ELITES, aimed');
row('Assault', arm(guns.Mp18, kits.TrenchRaider), aim); row('Medic', arm(guns.Mp18, kits.FieldSurgeon), aim); row('Support (held low)', arm(guns.Lmg, kits.Sentry), aim); row('Support, steady', arm(guns.Lmg, kits.Sentry), setup);
row('Officer', arm(guns.Pistol, kits.Infiltrator), aim); row('Scout (Tankgewehr)', guns.TankGewehr, aim);
console.log('\nHits to down him, body, close / mid / far, and rounds a minute:');
for (const [n, g] of [['Submachine gun', guns.Mp18], ['Semi-auto rifle', guns.SemiAutoRifle], ['Bolt-action rifle', guns.BoltAction], ['Machine gun', guns.Lmg], ['Pistol', guns.Pistol], ['Elite Assault', arm(guns.Mp18, kits.TrenchRaider)]]) console.log('  ' + n.padEnd(20) + [g.damageClose, g.damageMid, g.damageLong].map(d => Math.ceil(100 / d - 1e-9)).join(' / ') + '   ' + Math.round(60 / g.fireInterval));

// ---- Against the elites: their health, what a head counts for on them, their own guns ----
function elites() {
  const who = [['Assault', 'TrenchRaider', arm(guns.Mp18, kits.TrenchRaider), aim], ['Assault at 450', 'TrenchRaider', { ...arm(guns.Mp18, kits.TrenchRaider), fireInterval: 60 / 450 }, aim], ['Medic', 'FieldSurgeon', arm(guns.Mp18, kits.FieldSurgeon), aim],
    ['Support', 'Sentry', arm(guns.Lmg, kits.Sentry), aim], ['Officer', 'Infiltrator', arm(guns.Pistol, kits.Infiltrator), aim], ['Scout', 'TankHunter', guns.TankGewehr, aim], ['Engineer', 'FlameTrooper', guns.Flamethrower, aim]];
  const normal = [['Submachine gun', guns.Mp18, aim], ['Shotgun', guns.Shotgun, aim], ['Semi-auto', guns.SemiAutoRifle, aim], ['Bolt-action', guns.BoltAction, aim], ['Scoped rifle', guns.ScopedBoltAction, aim], ['LMG not set up', guns.Lmg, aim], ['LMG set up', guns.Lmg, setup], ['Pistol', guns.Pistol, aim]];
  const n = 3000, at = [10, 25, 50], many = (g, m, how, hp, hd) => Array.from({ length: n }, () => fight(g, m, how, hp, hd)), mean = a => a.reduce((x, y) => x + y, 0) / a.length;
  const line = (a, b) => console.log(a.padEnd(17) + b.map(c => c.padStart(16)).join(''));
  const own = {}; for (const [w, , g, how] of who) own[w] = at.map(m => many(g, m, how));
  console.log('Seconds to down each elite at ' + at.join(' / ') + ' m');
  const men = who.filter(w => w[0] !== 'Assault at 450'), took = {};
  line('', men.map(w => w[0] + ' ' + Math.round(kits[w[1]].Health)));
  for (const [name, g, how] of normal) line(name, men.map(([w, k]) => { took[name + w] = at.map(m => many(g, m, how, kits[k].Health, kits[k].HeadDamage)); return took[name + w].map(a => { const s = mean(a); return s > 9.9 ? '-' : s.toFixed(1); }).join('/'); }));
  console.log('\nBoth fire at once: how often the ordinary man wins, %, at ' + at.join(' / ') + ' m');
  line('', who.map(w => w[0]));
  const wins = {};
  for (const [name] of normal) line(name, who.map(([w]) => at.map((m, i) => { const a = took[name + w.replace(' at 450', '')][i], b = own[w][i]; let s = 0; for (let q = 0; q < n; q++) s += a[q] < b[q] ? 1 : a[q] === b[q] ? 0.5 : 0; (wins[w] ||= []).push([i, s / n]); return Math.round(100 * s / n); }).join('/')));
  line('all guns', who.map(([w]) => at.map((m, i) => Math.round(100 * mean(wins[w].filter(x => x[0] === i).map(x => x[1])))).join('/')));
  // So many ordinary men at once, with the guns people carry, each at him from the start; he takes them one by one.
  const crowd = [guns.Mp18, guns.SemiAutoRifle, guns.SemiAutoRifle, guns.BoltAction, guns.Shotgun, guns.Lmg];
  const near = m => ([w, k, g, how], men) => {
    let won = 0;
    for (let q = 0; q < 1500; q++) {
      let t = 0, hurts = [];
      for (let i = 0; i < men; i++) { t += fight(g, m, how) + (i ? Math.max(0.3, g.clipSize === 1 ? g.reloadTime : g.fireInterval) : 0); const told = []; fight(crowd[Math.floor(rnd() * crowd.length)], m, aim, kits[k].Health, kits[k].HeadDamage, told); for (const h of told) if (h[0] < t) hurts.push(h); }
      let sum = 0; for (const h of hurts) sum += h[1]; if (sum < kits[k].Health) won++;
    }
    return Math.round(won / 15) + '';
  };
  for (const [m, list] of [[6, who], [10, who], [25, who.filter(w => w[0] !== 'Engineer')]]) {
    console.log('\nHe against 1 / 2 / 3 / 4 ordinary men at once, ' + m + ' m (0.3 s, or his reload, till the next): how often he wins, %');
    line('', list.map(w => w[0])); line('', list.map(w => [1, 2, 3, 4].map(c => near(m)(w, c)).join('/')));
  }
  const fire = [3, 5, 7, 10, 13]; console.log('\nThe flamethrower alone, seconds to down a man at ' + fire.join(' / ') + ' m: ' + fire.map(m => mean(many(guns.Flamethrower, m, aim)).toFixed(2)).join(' / '));
  console.log('\nElite against elite at 10 m: how often the one on the left wins, %');
  line('', who.map(w => w[0]));
  for (const [a, , g, how] of who) line(a, who.map(([b, kb, gb, hb]) => { if (a.slice(0, 7) === b.slice(0, 7)) return '.'; const ka = who.find(w => w[0] === a)[1]; const x = many(g, 10, how, kits[kb].Health, kits[kb].HeadDamage), y = many(gb, 10, hb, kits[ka].Health, kits[ka].HeadDamage); let s = 0; for (let q = 0; q < n; q++) s += x[q] < y[q] ? 1 : x[q] === y[q] ? 0.5 : 0; return '' + Math.round(100 * s / n); }));
}
