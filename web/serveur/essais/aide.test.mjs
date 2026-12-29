// « Aider » : accord des deux, trajets liés, arrêt à tout moment et tentatives de contournement ; équipements de l'avatar.
import test from "node:test";
import assert from "node:assert/strict";
import { Monde } from "../src/monde.js";
import { create } from "../src/profil.js";
import { cleanLook, defaultLook } from "../src/catalogue.js";

function monde() {
  let t = 1000;
  const recus = [], m = new Monde({ emit: (pid, e, d) => recus.push({ pid, e, d: structuredClone(d) }), save() {}, proof() {}, report() {}, receipt() {}, blocking() {}, placeKept() {}, admin: () => "", clock: () => t, random: () => 0.5 });
  const arrive = (pid, look = {}, naissance = "1990-01-01") => {
    m.connect(pid, create(pid), false, naissance);
    const r = m.execute(pid, "create_profile", { name: "Nom " + pid, look: { ...defaultLook(), ...look } });
    assert.ok(r.ok, r.error);
    return m.sessions.get(pid);
  };
  const act = (s, a, p = {}) => { s.limiter.b?.clear?.(); return m.execute(s.pid, a, p); };
  const oui = (s, a, p) => { const r = act(s, a, p); assert.ok(r.ok, `${a} : ${r.error}`); return r.data; };
  const non = (s, a, p, e) => assert.equal(act(s, a, p).error, e);
  const pose = (s, x, y, dir = 0) => Object.assign(s, { tile: [x, y], path: [], state: "", dir });
  return { m, recus, arrive, oui, non, pose, act, avance: (d) => { t += d; }, vus: (pid, e) => recus.filter((r) => r.pid === pid && r.e === e) };
}
const voisines = (p, q) => Math.max(Math.abs(p[0] - q[0]), Math.abs(p[1] - q[1])) === 1;
/** Un couloir libre de la place. */
function couloir(m, s, n = 6) { const g = m.room(s.room).grid; for (let y = 2; y < g.h - 2; y++) for (let x = 2; x + n < g.w; x++) if (Array.from({ length: n }, (_, i) => g.free([x + i, y]) && g.free([x + i, y + 1])).every(Boolean)) return [x, y]; assert.fail("pas de couloir"); }

test("équipements : fauteuil et béquilles ne vont pas ensemble, valeurs inconnues refusées", () => {
  const l = (o) => cleanLook({ ...defaultLook(), ...o }, []);
  assert.equal(l({ aid: "aid_bequilles" }).aid, "aid_bequilles");
  assert.equal(l({ aid: "aid_bequilles", chair: "chair_ville" }).aid, "");
  assert.equal(l({ ear: "ear_appareils", chair: "chair_ville" }).ear, "ear_appareils");
  assert.equal(l({ aid: "chair_ville" }), null);
  assert.equal(l({ aid: "aid_inconnu" }), null);
  const ancien = defaultLook(); delete ancien.aid; delete ancien.ear;
  assert.equal(cleanLook(ancien, []).aid, "");
});

test("préférence de handicap : gardée pour soi, jamais montrée aux autres", () => {
  const { m, arrive, oui, non } = monde(), a = arrive("a");
  oui(a, "set_access", { mode: 3 });
  assert.equal(m.privateView(a).access, 3);
  assert.ok(!("access" in m.publicView(a)));
  non(a, "set_access", { mode: 4 }, "bad_request");
});

for (const [nom, chair, push] of [["manuel", "chair_ville", true], ["électrique", "chair_electrique", false]])
  test(`fauteuil ${nom} : demande, accord, trajet lié, arrêt`, () => {
    const { m, arrive, oui, non, pose, avance, vus } = monde();
    const a = arrive("a"), b = arrive("b", { chair }), c = arrive("c");
    const [x, y] = couloir(m, a);
    pose(a, x, y); pose(b, x + 1, y); pose(c, x + 5, y + 1);
    oui(a, "aide", { id: "b" });
    assert.equal(a.aide, null, "rien sans accord");
    assert.deepEqual(vus("b", "aide_ask").at(-1).d, { id: "a", name: "Nom a", push, helper: true });
    oui(b, "aide", { id: "a" });
    assert.equal(a.aide.push, push);
    assert.deepEqual(vus("c", "aide").at(-1).d, { a: "a", b: "b", push, on: true });
    assert.deepEqual(m.publicView(b).aide, { id: "a", push, a: false, drive: false });
    // Chacun peut diriger ; l'accompagnateur reste une case derrière, sur le même trajet.
    if (!push) { non(a, "move", { x: x + 4, y }, "aide_drive"); oui(b, "aide_mode", { on: 1 }); } else non(b, "aide_mode", { on: 1 }, "bad_request");
    for (const [qui, but] of [[a, [x + 4, y]], [b, [x + 2, y + 1]]]) {
      oui(qui, qui === a ? "run" : "move", { x: but[0], y: but[1] });
      assert.deepEqual(b.tile, but);
      assert.ok(voisines(a.tile, b.tile));
      assert.equal(a.speed, b.speed);
      assert.equal(a.t0, b.t0);
      assert.equal(a.path.length, b.path.length);
      avance(20);
    }
    // Arrêt en pleine route : chacun sur sa case, plus rien ne les lie.
    if (!push) { assert.equal(b.aide.drive, false, "se déplacer soi-même reprend le contrôle"); oui(b, "aide_mode", { on: 1 }); }
    oui(a, "move", { x: x + 5, y });
    avance(0.7);
    oui(b, "aide_stop");
    assert.equal(a.aide ?? b.aide, null);
    assert.equal(vus("c", "aide").at(-1).d.on, false);
    assert.notDeepEqual(a.tile, b.tile);
    const avant = [...b.tile];
    oui(a, "move", { x, y });
    assert.deepEqual(b.tile, avant, "le fauteuil ne bouge plus avec l'autre personne");
    non(a, "aide", { id: "c" }, "aide_who");
  });

test("la personne en fauteuil peut demander de l'aide ; refus, réglage et blocage respectés", () => {
  const { m, arrive, oui, non, pose, avance, vus } = monde();
  const a = arrive("a"), b = arrive("b", { chair: "chair_sport" }), [x, y] = couloir(m, a);
  pose(a, x, y); pose(b, x + 3, y);
  oui(b, "aide", { id: "a" });
  assert.equal(vus("a", "aide_ask").at(-1).d.helper, false);
  oui(a, "duo_no", { id: "b" });
  non(b, "aide", { id: "a" }, "duo_closed");
  avance(301);
  oui(b, "aide", { id: "a" });
  oui(a, "aide", { id: "b" });
  assert.ok(voisines(a.tile, b.tile), "l'aide vient se placer à côté");
  oui(b, "block", { id: "a" });
  assert.equal(a.aide ?? b.aide, null);
  non(a, "aide", { id: "b" }, "bad_request");
  oui(b, "unblock", { id: "a" });
  oui(b, "set_duos", { mode: 0 });
  non(a, "aide", { id: "b" }, "duo_closed");
  non(b, "aide", { id: "a" }, "duo_off");
});

test("contournements : accord ancien, tiers, équipement changé, départ, danse", () => {
  const { m, arrive, oui, non, pose, avance } = monde();
  const a = arrive("a"), b = arrive("b", { chair: "chair_ville" }), c = arrive("c"), [x, y] = couloir(m, a);
  const lier = () => { pose(a, x, y); pose(b, x + 1, y); oui(a, "aide", { id: "b" }); oui(b, "aide", { id: "a" }); assert.ok(a.aide && b.aide); };
  oui(a, "aide", { id: "b" });
  avance(31);
  oui(b, "aide", { id: "a" });
  assert.equal(a.aide, null, "une invitation expire");
  non(a, "aide", { id: "a" }, "bad_request");
  non(a, "aide", { id: "personne" }, "bad_request");
  non(a, "aide", { id: "b", push: true }, "bad_request");
  lier();
  non(c, "aide", { id: "b" }, "aide_busy");
  oui(b, "set_look", { look: { ...b.look, chair_color: 3 } });
  assert.ok(a.aide, "une couleur ne change rien");
  oui(b, "set_look", { look: { ...b.look, chair: "chair_electrique" } });
  assert.equal(a.aide, null, "fauteuil électrique : on ne le pousse plus");
  oui(b, "set_look", { look: { ...b.look, chair: "chair_ville" } });
  lier(); oui(a, "set_look", { look: { ...a.look, chair: "chair_ville" } });
  assert.equal(b.aide, null);
  oui(a, "set_look", { look: { ...a.look, chair: "" } });
  lier(); oui(b, "emote", { id: "dance" });
  assert.equal(a.aide, null);
  lier(); oui(a, "emote", { id: "wave" });
  assert.ok(a.aide, "un salut n'arrête rien");
  oui(a, "travel", { room: "cafe" });
  assert.equal(b.aide, null);
  oui(a, "travel", { room: "plaza" });
  lier(); m.disconnect("a");
  assert.equal(b.aide, null);
});

test("cent trajets : jamais sur la même case, jamais dans un obstacle", () => {
  const { m, arrive, act, oui, pose, avance } = monde();
  const a = arrive("a"), b = arrive("b", { chair: "chair_ville" }), c = arrive("c"), [x, y] = couloir(m, a), g = m.room(a.room).grid;
  pose(a, x, y); pose(b, x + 1, y); pose(c, x + 3, y + 1);
  oui(a, "aide", { id: "b" }); oui(b, "aide", { id: "a" });
  let faits = 0;
  for (let i = 0; i < 100; i++) {
    const r = act(i % 2 ? a : b, "move", { x: (i * 7) % g.w, y: (i * 11) % g.h });
    if (r.ok) faits++;
    for (const s of [a, b]) for (const t of s.path) assert.ok(g.free(t));
    assert.notDeepEqual(a.tile, b.tile); assert.notDeepEqual(a.tile, c.tile); assert.notDeepEqual(b.tile, c.tile);
    avance(i % 3 ? 0.9 : 30);
  }
  assert.ok(faits > 40, faits + " trajets");
});

test("fauteuil électrique : conduite autonome, accord, conduite assistée, reprise à tout moment", () => {
  const { m, arrive, oui, non, pose, avance, vus } = monde();
  const a = arrive("a"), b = arrive("b", { chair: "chair_q4" }), c = arrive("c"), [x, y] = couloir(m, a);
  non(a, "aide_mode", { on: 1 }, "bad_request");
  pose(a, x, y); pose(b, x + 1, y); pose(c, x + 5, y + 1);
  oui(a, "aide", { id: "b" }); oui(b, "aide", { id: "a" });
  non(c, "aide_mode", { on: 1 }, "bad_request");
  non(a, "aide_mode", { on: 2 }, "bad_request");
  non(a, "aide_mode", { on: 1, id: "b" }, "bad_request");
  // Proposer ne suffit pas : la personne assise décide, et une seule demande lui parvient.
  oui(a, "aide_mode", { on: 1 }); oui(a, "aide_mode", { on: 1 });
  assert.equal(vus("b", "aide_mode_ask").length, 1);
  assert.equal(b.aide.drive, false);
  non(a, "move", { x: x + 4, y }, "aide_drive");
  oui(b, "aide_mode", { on: 0 });
  assert.equal(vus("a", "duo_no").length, 1);
  non(a, "aide_mode", { on: 1 }, "duo_closed");
  avance(61);
  oui(a, "aide_mode", { on: 1 });
  oui(b, "aide_mode", { on: 1 });
  assert.deepEqual(vus("c", "aide_mode").at(-1).d, { a: "a", b: "b", drive: true });
  assert.deepEqual(m.publicView(a).aide, { id: "b", push: false, a: true, drive: true });
  // Reprise en pleine route : le fauteuil s'arrête à la case suivante.
  oui(a, "move", { x: x + 5, y });
  avance(0.7);
  oui(b, "aide_mode", { on: 0 });
  assert.equal(a.aide.drive, false);
  assert.ok(b.tile[0] < x + 5, "arrêté avant le but");
  assert.ok(voisines(a.tile, b.tile));
  non(a, "move", { x: x + 5, y }, "aide_drive");
  avance(5);
  // Un autre fauteuil électrique garde l'aide ; la fin de l'aide efface la conduite.
  oui(b, "aide_mode", { on: 1 });
  oui(b, "set_look", { look: { ...b.look, chair: "chair_rouge" } });
  assert.ok(a.aide.drive);
  oui(a, "aide_mode", { on: 0 });
  assert.equal(b.aide.drive, false, "l'accompagnateur peut rendre le contrôle");
  oui(b, "aide_mode", { on: 1 });
  oui(b, "aide_stop");
  non(a, "aide_mode", { on: 1 }, "bad_request");
  pose(a, x, y); pose(b, x + 1, y);
  oui(a, "aide", { id: "b" }); oui(b, "aide", { id: "a" });
  assert.equal(a.aide.drive, false, "chaque nouvelle aide repart en conduite autonome");
});
