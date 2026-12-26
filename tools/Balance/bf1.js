// The game's guns with Battlefield 1's numbers (Bf1Guns.cs, read from there) beside our own, shot out by the
// same man at the same target (balance.js). node tools/Balance/bf1.js (6 s); ELITES=1 = only the elites.
const fs = require('fs'), path = require('path');
const { guns, kits, fight, gauss, rnd, rad, aim, setup, hip, steadyKick } = require('./balance.js');
const text = fs.readFileSync(path.resolve(__dirname, '../../Assets/Scripts/Weapons/Bf1Guns.cs'), 'utf8');
const bf1 = {};
for (const m of text.matchAll(/\[WeaponId\.(\w+)\] = new Bf1Gun\s*\{([\s\S]*?)\n        \}/g)) {
  const g = { Pellets: 1, First: 1, FirstSpread: 1, Partial: 0, Empty: 0, Before: 0, Clip: 0, ClipRounds: 0, Bridge: 0, FirstRound: 0, Round: 0, After: 0, PerShot: 0 };
  for (const f of m[2].matchAll(/(\w+) = (-?[\d.]+)f?(?=[,\s])/g)) g[f[1]] = parseFloat(f[2]);
  g.Falls = m[2].match(/Falls = new\[\] \{([^}]*)\}/)[1].split(',').map(parseFloat); g.auto = /Automatic/.test(m[2]); bf1[m[1]] = g;
}
if (/PairsAlike = true/.test(text)) { bf1.Mars = bf1.SteyrAuto; bf1.Huot = bf1.Mg15; bf1.Automatico = bf1.Hellriegel; } // both sides alike
bf1.Sturmgewehr = bf1.Howell; Object.assign(bf1.TankGewehr, { Rpm: 60 / guns.TankGewehr.fireInterval, Up: 2, Left: 1, Right: 1, HipStill: 8, AimStill: 0.045, HipMax: 8, AimMax: 0.045, ours: guns.TankGewehr.reloadTime });
const damageAt = (g, m) => { const f = g.Falls; if (m <= f[0]) return f[1]; for (let i = 2; i < f.length; i += 2) if (m <= f[i]) return f[i - 1] + (f[i + 1] - f[i - 1]) * (m - f[i - 2]) / (f[i] - f[i - 2]); return f[f.length - 1]; };
const reload = (g, ours) => g.Empty || (g.Round ? g.Before + (g.ClipRounds ? g.Rounds / g.ClipRounds * g.Clip : g.Rounds * g.Round) + g.After : g.ours || ours);

// The same man as balance.js draws: 0 head, 1 chest, 2 belly, 3 limbs.
const zone = (x, y) => { if (x * x + (y - 0.38) ** 2 < 0.0169) return 0; const w = Math.abs(x); if (y > -0.4 && y < 0.24 && w < 0.19) return y > -0.03 ? 1 : 2; if (y > -0.45 && y < 0.2 && w < 0.31) return 3; if (y > -1.3 && y <= -0.4 && w > 0.03 && w < 0.2) return 3; return -1; };

const sixths = [0, 3, 2, 5, 4, 1, 1, 4, 3, 0, 5, 2]; // Bf1Guns.PelletAt
const bipod = {}; for (const m of text.matchAll(/Bipod(\w+) = ([\d.]+)f/g)) bipod[m[1]] = parseFloat(m[2]);
// how.low: held at the hip by its handle, aimed or not. told: every hit, when and how much.
function shoot(g, ours, metres, how, health = 100, head = 1, told = null) {
  const own = how.aim ? Math.max(0.05, 0.4 * (how.low ? 66 : ours.aimFieldOfView) / 60) : 1.1, lead = 3 * metres / g.Speed * 0.2, each = 60 / g.Rpm, damage = damageAt(g, metres);
  const base = how.aim ? how.low ? g.HipStill : g.AimStill : g.HipMoving, most = how.aim ? how.low ? g.HipMax : g.AimMax : g.HipMovingMax || g.HipMax, room = Math.max(0, most - base), held = how.setup && !how.low, best = held && !how.aim ? base * bipod.Hip : base, kick = how.setup ? steadyKick : 1;
  const share = [ours.headTimes, 1, ours.belly, ours.limbs];
  let t = 0, left = g.Rounds, up = 0, aside = 0, more = 0, hurt = 0;
  for (let n = 0; n < 400 && t < 20; n++) {
    const s = held ? best : best + Math.max(0, Math.min(more, most - best)), a = rnd() * 6.28318, r = rnd() * Math.tan(s * rad) * metres, before = hurt;
    const x0 = Math.cos(a) * r + gauss() * Math.tan(own * rad) * metres + gauss() * lead + Math.tan(aside * rad) * metres, y0 = Math.sin(a) * r + gauss() * Math.tan(own * rad) * metres + Math.tan(up * rad) * metres;
    for (let p = 0; p < g.Pellets; p++) { let x = x0, y = y0; if (g.Pellets > 1) { const b = (sixths[p % 12] + rnd()) * Math.PI / 3, q = Math.sqrt((p % 2 ? 0.5 : 0) + 0.5 * rnd()) * Math.tan(g.Fan * rad) * metres; x += Math.cos(b) * q; y += Math.sin(b) * q; } const z = zone(x, y); if (z >= 0) hurt += damage * (z ? share[z] : 1 + (share[0] - 1) * head); }
    if (told && hurt > before) told.push([t, hurt - before]);
    if (hurt >= health - 0.01) return t;
    const kicked = g.Up * kick * (n ? 1 : g.First); up += kicked * (g.auto ? 0.3 : 1) + gauss() * 0.2 * kicked; aside += (rnd() * (g.Left + g.Right) - g.Left) * kick;
    more = Math.max(0, Math.min(room, more + g.PerShot * (left === g.Rounds ? g.FirstSpread : 1)));
    let wait = each;
    if (--left <= 0) { wait = reload(g, ours.reloadTime); left = g.Rounds; more = 0; if (g.Pellets > 1 && g.Round) { wait = g.Before + 2 * g.Round + g.After; left = 2; } }
    t += wait; up *= Math.exp(-wait / 0.18); aside *= Math.exp(-wait / 0.18);
  }
  return 20;
}

const like = { LeeEnfield: 'BoltAction', ScopedGewehr: 'ScopedBoltAction', Mondragon: 'SemiAutoRifle', Bar: 'Lmg', Mg08: 'Lmg', HuntingShotgun: 'Shotgun', M1911: 'Pistol', C96: 'Pistol', Howell: 'Mp18', Automatico: 'Mp18', Hellriegel: 'Mp18', Huot: 'Lmg', Mg15: 'Lmg', Mars: 'Pistol', SteyrAuto: 'Pistol' };
const our = id => guns[id] || guns[like[id]];
const list = [['MP 18', 'Mp18', aim], ['Trench shotgun', 'Shotgun', aim], ['Boss Over-Under', 'HuntingShotgun', aim], ['Sawn-off', 'SawnOff', aim], ['Mondragon', 'Mondragon', aim], ['Lee-Enfield', 'LeeEnfield', aim], ['Gewehr 98', 'BoltAction', aim], ['Scoped Springfield', 'ScopedBoltAction', aim], ['Scoped Gewehr 98', 'ScopedGewehr', aim],
  ['Lewis, set up', 'Lmg', setup], ['MG 08/15, set up', 'Mg08', setup], ['BAR, set up', 'Bar', setup], ['P08', 'Pistol', aim], ['M1911', 'M1911', aim], ['C96', 'C96', aim]];
const N = 2000, mean = a => a.reduce((x, y) => x + y, 0) / a.length, cell = s => (s > 9.9 ? '-' : s.toFixed(2)).padStart(7);
const head = (w, r) => console.log('\n' + w.padEnd(30) + r.map(m => (m + ' m').padStart(7)).join(''));
const run = (new1, id, how, m) => Array.from({ length: N }, () => new1 ? shoot(bf1[id], our(id), m, how) : fight(our(id), m, how));
const beats = (a, b) => { let s = 0; for (let i = 0; i < a.length; i++) { const q = b[(i * 7 + 13) % b.length]; s += a[i] < q ? 1 : a[i] === q ? 0.5 : 0; } return s / a.length; };

if (!process.env.ELITES) {
  const ranges = [5, 10, 20, 35, 50, 75, 100, 150], took = [{}, {}];
  for (const k of [0, 1]) for (const [name, id, how] of list) took[k][name] = ranges.map(m => run(k, id, how, m));
  head('AIMED, seconds till he is down', ranges);
  for (const [name] of list) for (const k of [0, 1]) console.log((name + (k ? '' : ' (ours)')).padEnd(30) + took[k][name].map(a => cell(mean(a))).join(''));
  const near = [5, 10, 15, 20]; head('WALKING, FROM THE HIP', near);
  for (const [name, id] of list) for (const k of [0, 1]) console.log((name + (k ? '' : ' (ours)')).padEnd(30) + near.map(m => cell(mean(run(k, id, hip, m)))).join(''));
  head('WINS AGAINST THE OTHERS, %', ranges);
  for (const [name] of list) for (const k of [0, 1]) console.log((name + (k ? '' : ' (ours)')).padEnd(30) + ranges.map((m, i) => String(Math.round(100 * mean(list.filter(o => o[0] !== name).map(o => beats(took[k][name][i], took[k][o[0]][i]))))).padStart(7)).join(''));
  console.log('\nDEAD OUTRIGHT (150 in all), % of those brought down, at 5 / 20 / 50 m');
  for (const [name, id, how] of list) console.log(name.padEnd(30) + [5, 20, 50].map(m => { let dead = 0, all = 0; for (let i = 0; i < N; i++) { const told = []; shoot(bf1[id], our(id), m, how, 150, 1, told); let s = 0; for (const [, d] of told) { s += d; if (s >= 99.99) { all++; if (s >= 149.99) dead++; break; } } } return String(all ? Math.round(100 * dead / all) : 0).padStart(7); }).join(''));
} else {
  const who = [['Raider, Howell', 'TrenchRaider', 'Howell', aim], ['Surgeon, Automatico', 'FieldSurgeon', 'Automatico', aim], ['Surgeon, Hellriegel', 'FieldSurgeon', 'Hellriegel', aim], ['Sentry, Huot', 'Sentry', 'Huot', { aim: true, low: true, setup: true }], ['Sentry, MG 15', 'Sentry', 'Mg15', { aim: true, low: true, setup: true }], ['Infiltrator, Mars', 'Infiltrator', 'Mars', aim], ['Infiltrator, Steyr', 'Infiltrator', 'SteyrAuto', aim], ['Tank Hunter', 'TankHunter', 'TankGewehr', aim]];
  const at = [6, 10, 25, 50]; head('HE DOWNS AN ORDINARY MAN IN', at);
  for (const [n, , id, how] of who) console.log(n.padEnd(30) + at.map(m => cell(mean(run(1, id, how, m)))).join(''));
  const crowd = [['Mp18', aim], ['Mondragon', aim], ['LeeEnfield', aim], ['BoltAction', aim], ['Shotgun', aim], ['Lmg', aim]];
  for (const men of [1, 2, 3]) {
    head('HE BEATS ' + men + ' AT ONCE, %', at);
    for (const [n, k, id, how] of who) console.log(n.padEnd(30) + at.map(m => { let won = 0; for (let q = 0; q < 1500; q++) { let t = 0; const hurts = []; for (let i = 0; i < men; i++) { t += shoot(bf1[id], our(id), m, how) + (i ? Math.max(0.3, 60 / bf1[id].Rpm) : 0); const [w, h] = crowd[Math.floor(rnd() * crowd.length)], told = []; shoot(bf1[w], our(w), m, h, kits[k].Health, kits[k].HeadDamage, told); for (const x of told) if (x[0] < t) hurts.push(x[1]); } if (hurts.reduce((a, b) => a + b, 0) < kits[k].Health) won++; } return String(Math.round(won / 15)).padStart(7); }).join(''));
  }
}
