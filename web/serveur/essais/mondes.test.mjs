// Mondes par langue : tchats séparés, compte unique, visites libres. Et filtre du tchat dans chaque langue, avec les mêmes cas que le jeu.
import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import { Monde } from "../src/monde.js";
import { create, sanitize } from "../src/profil.js";
import { D, Rooms, Worlds, baseOf, worldOf, local } from "../src/catalogue.js";
import * as F from "../src/filtre.js";

function monde() {
  const o = { t: Date.UTC(2026, 11, 29, 10) / 1000, evs: [] };
  o.m = new Monde({ emit: (pid, e, d) => o.evs.push({ pid, e, d }), save: () => {}, proof: () => {}, report: () => {}, receipt: () => {}, clock: () => o.t, random: () => 0.5 });
  o.entrer = (pid, nom, lang) => { const s = o.m.connect(pid, create(pid), false, "1990-05-17"); if (lang) o.oui(pid, "hello", { lang }); o.oui(pid, "create_profile", { name: nom, look: s.profile.look }); o.oui(pid, "set_guided", { on: false }); return s; };
  o.faire = (pid, a, p = {}) => { o.t += 2; return o.m.execute(pid, a, p); };
  o.oui = (pid, a, p) => { const r = o.faire(pid, a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; };
  return o;
}

test("lieux : quatre par monde, tous différents, tous équipés", () => {
  assert.deepEqual(Worlds, ["fr", "en", "es", "it", "ar", "ja"]);
  assert.equal(new Set(Object.values(Rooms).map((r) => r.name)).size, 24);
  for (const w of Worlds) for (const b of ["plaza", "city", "cafe", "garden"]) {
    const id = local(w, b), r = Rooms[id], a = (x) => r.objects.some((q) => q[0] === x);
    assert.deepEqual([baseOf(id), worldOf(id), r.size], [b, w, Rooms[b].size], id);
    assert.ok(a("arche"), id);
    if (b === "plaza") for (const x of ["fontaine", "etal", "panneau", "borne"]) assert.ok(a(x), id + x);
    if (b === "garden") assert.ok(a("culture"));
    if (b === "city") for (const x of ["concession", "garage_fond", "fontaine", "etal"]) assert.ok(a(x), id + x);
    if (w !== "fr") assert.notDeepEqual(r.objects, Rooms[b].objects, id);
  }
});

test("chaque personne arrive dans le monde de sa langue, une seule fois, et le change quand elle veut", () => {
  const o = monde();
  for (const w of Worlds) assert.equal(o.entrer("p" + w, "Joueur " + w, w).room, local(w, "plaza"));
  const s = o.m.sessions.get("pja");
  o.oui("pja", "hello", { lang: "en" });
  assert.deepEqual([s.profile.world, s.room], ["ja", "ja:plaza"]);
  o.oui("pja", "set_world", { lang: "it" });
  assert.deepEqual([s.profile.world, s.room], ["it", "ja:plaza"]);
  assert.equal(o.faire("pja", "set_world", { lang: "xx" }).error, "bad_request");
  assert.equal(o.faire("pja", "hello", { lang: 3 }).error, "bad_request");
  assert.equal(o.faire("pja", "hello", { lang: "fr", plus: 1 }).error, "bad_request");
  assert.ok(o.faire("pja", "hello", {}).ok, "une ancienne version du jeu se connecte encore");
  assert.equal(o.entrer("vieux", "Ancien").room, "plaza");
  assert.equal(sanitize({ ...create("x"), world: "klingon" }, "x").world, "");
  assert.equal(sanitize({ ...create("x"), world: "ar" }, "x").world, "ar");
});

test("tchat : jamais mélangé d'une ville à l'autre, et l'on visite librement", () => {
  const o = monde();
  for (const w of Worlds) { o.entrer("a" + w, "Un " + w, w); o.entrer("b" + w, "Deux " + w, w); }
  for (const b of ["plaza", "city", "cafe", "garden"]) for (const w of Worlds) {
    for (const x of Worlds) for (const q of ["a", "b"]) if (o.m.sessions.get(q + x).room !== local(x, b)) o.oui(q + x, "travel", { room: local(x, b) });
    o.evs.length = 0;
    o.oui("a" + w, "chat", { text: "message " + w });
    assert.deepEqual(o.evs.filter((e) => e.e === "chat").map((e) => e.pid).sort(), ["a" + w, "b" + w], local(w, b));
  }
  for (const w of Worlds) { if (o.m.sessions.get("afr").room !== local(w, "plaza")) o.oui("afr", "travel", { room: local(w, "plaza") }); }
  assert.equal(o.faire("afr", "travel", { room: "xx:plaza" }).error, "bad_request");
});

test("compte unique : tenue, monnaies, maison, amis et YVIP suivent partout", () => {
  const o = monde(), s = o.entrer("a", "Aline", "fr");
  const avant = JSON.stringify([s.profile.coins, s.profile.iams, s.profile.look, s.profile.home, s.profile.vip, s.profile.wear]);
  for (const w of Worlds) for (const b of ["city", "cafe", "garden", "plaza"]) o.oui("a", "travel", { room: local(w, b) });
  assert.equal(JSON.stringify([s.profile.coins, s.profile.iams, s.profile.look, s.profile.home, s.profile.vip, s.profile.wear]), avant);
  o.oui("a", "travel", { room: "home" });
  assert.equal(s.room, "home:a");
});

test("ville, danse, missions et ignames marchent dans chaque monde", () => {
  for (const w of Worlds) {
    const o = monde(), s = o.entrer("a", "Aline", w);
    o.oui("a", "mission_start", { id: "aide" });
    for (const b of ["plaza", "cafe", "garden", "city"]) { if (s.room !== local(w, b)) o.oui("a", "travel", { room: local(w, b) }); o.oui("a", "emote", { id: "hello" }); }
    assert.equal(s.profile.missions.active[0].n, 4, w);
    assert.ok(s.car, w + " : la voiture attend au garage");
    o.oui("a", "car_home");
    o.oui("a", "travel", { room: local(w, "cafe") });
    s.tile = [4, 6]; s.state = "dance";
    const avant = s.profile.coins; o.m.rewardDancers();
    assert.equal(s.profile.coins, avant + 3, w);
    o.oui("a", "travel", { room: local(w, "garden") });
    o.m.spawnPickups();
    assert.equal(o.m.room(s.room).pickups.size, 1);
    const l = o.oui("a", "explorer", { tab: "officiels", text: "", kind: "" }).places;
    assert.equal(l.length, 24); assert.ok(l.slice(0, 4).every((e) => e.world === w));
  }
});

test("un salut dans deux places différentes ne compte qu'un lieu", () => {
  const o = monde(), s = o.entrer("a", "Aline", "fr");
  o.oui("a", "mission_start", { id: "aide" });
  o.oui("a", "emote", { id: "hello" }); o.oui("a", "travel", { room: "ja:plaza" }); o.oui("a", "emote", { id: "hello" });
  assert.equal(s.profile.missions.active[0].n, 1);
});

test("filtre du tchat dans les six langues", () => {
  const c = JSON.parse(fs.readFileSync(new URL("filtre-cas.json", import.meta.url)));
  for (const t of c.ok) assert.deepEqual(F.check(t), ["ok", t]);
  for (const t of c.refuse) assert.equal(F.check(t)[0], "refuse", t);
  for (const t of c.pii) assert.equal(F.check(t)[0], "pii", t);
  for (const [t, r] of c.masque) assert.deepEqual(F.check(t), ["ok", r], t);
  for (const t of c.noms) assert.equal(F.checkName(t), "", t);
  for (const t of c.noms_refuses) assert.notEqual(F.checkName(t), "", t);
  for (const q of D.QUICK) assert.deepEqual(F.check(q), ["ok", q]);
  // Les phrases rapides passent aussi dans chaque langue.
  for (const l of Worlds.slice(1)) { const t = JSON.parse(fs.readFileSync(new URL(`../../../Assets/StreamingAssets/yam/langues/${l}.json`, import.meta.url))); for (const q of D.QUICK) { const x = (t.textes ?? t)[q] ?? q; assert.deepEqual(F.check(x), ["ok", x], l); } }
});
