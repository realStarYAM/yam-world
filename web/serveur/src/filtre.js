// Premier niveau de modération : masque les gros mots, refuse insultes graves et informations personnelles. Mêmes règles que FiltreChat.cs.
// Les mots de chaque langue sont dans catalogue.json (« CHAT »), écrits par Outils/langues/filtre.py.
import { D, has } from "./catalogue.js";
export const MAX = 120;
const L = D.CHAT, set = (s) => new Set(s.split(" ")), liste = (s) => s.split(" ");
const MASK = set(L.mask), WORDS = set(L.words), PARTS = liste(L.parts), RESERVED = liste(L.reserved), AFTER = Object.fromEntries(Object.entries(L.after).map(([k, v]) => [k, set(v)]));
const RAW_MASK = set(L.raw_mask), AR_WORDS = set(L.ar_words), AR_PARTS = liste(L.ar_parts), JA_PARTS = liste(L.ja_parts), JA_MASK = liste(L.ja_mask), RAW_RESERVED = liste(L.raw_reserved);
const PII = [
  /[\p{L}\p{N}_.+-]+\s*(@|\(at\)|(?<![\p{L}\p{N}_])arobase(?![\p{L}\p{N}_]))\s*[\p{L}\p{N}_-]+/u,
  /(https?:\/\/|www\.)\S+/u,
  /\b[\w-]{2,}\s?(\.|\bpoint\b)\s?(com|fr|net|org|gg|io|me|tv|be|ch|ca|ru|xyz)\b/u,
  /(\p{Nd}[\s.\-_/]*){8,}/u,
  /\b(snap|snapchat|insta|instagram|discord|whatsapp|telegram|tiktok)\b/u,
  /\b\d{1,4}\s*(bis|ter)?,?\s+(rue|avenue|boulevard|impasse|chemin|allee|place)\b/u,
  /\b(mon|ton|quel est ton)\s+(numero|adresse|mot de passe|mdp|ecole|college|lycee)\b/u,
  ...L.pii.map((p) => new RegExp(p, "u")),
];
const haute = (c) => c >= 0xd800 && c < 0xdc00, basse = (c) => c >= 0xdc00 && c < 0xe000;

/** Retire les caractères de contrôle, invisibles et bidirectionnels, puis réduit les espaces. */
export function clean(raw, max = MAX) {
  let b = "";
  raw = raw.slice(0, max * 2);
  for (let i = 0; i < raw.length; i++) {
    const c = raw.charCodeAt(i);
    if (haute(c)) {
      if (i + 1 < raw.length && basse(raw.charCodeAt(i + 1))) b += raw[i] + raw[++i];
      continue;
    }
    if (basse(c)) continue;
    const last = b.charCodeAt(b.length - 1), next = raw.charCodeAt(i + 1);
    if (c === 0x200d && b.length > 0 && (basse(last) || last === 0xfe0f) && (haute(next) || (next >= 0x2600 && next < 0x27c0))) { b += raw[i]; continue; }
    if (c < 32 || (c >= 127 && c < 160)) b += " ";
    else if ((c >= 0x200b && c <= 0x200f) || (c >= 0x202a && c <= 0x202e) || (c >= 0x2060 && c <= 0x206f) || c === 0xfeff || c === 0xad || (c >= 0x300 && c <= 0x36f)) continue;
    else b += raw[i];
  }
  const s = b.replace(/ {2,}/g, " ").trim();
  return s.length > max ? s.slice(0, haute(s.charCodeAt(max - 1)) ? max - 1 : max).trim() : s;
}

const DE = "àâäáãçéèêëîïíìôöóòõûüúùÿñ", VERS = "aaaaaceeeeiiiiooooouuuuyn";
// Formes arabes équivalentes : hamza, ta marbouta, alif maqsoura.
const AR = "أإآٱةىؤئ", AR_VERS = "ااااهيوي";
function fold(text) {
  let b = "";
  for (let c of text.toLowerCase()) {
    const n = c.charCodeAt(0), i = DE.indexOf(c);
    if ((n >= 0x64b && n <= 0x652) || n === 0x670 || n === 0x640) continue; // voyelles brèves et allongement arabes
    if (n >= 0xff01 && n <= 0xff5e) { b += String.fromCharCode(n - 0xfee0).toLowerCase(); continue; } // lettres pleine largeur
    if (AR.includes(c)) { b += AR_VERS[AR.indexOf(c)]; continue; }
    b += i >= 0 ? VERS[i] : c === "œ" ? "oe" : c === "æ" ? "ae" : c;
  }
  return b;
}
/** Forme de comparaison : sans accents, chiffres-lettres convertis, lettres triplées réduites. */
function bare(word) {
  const de = "013457@$!€", vers = "oieastasie";
  let b = "";
  for (const raw of fold(word).replace(/[!?.,;:]+$/, "")) {
    const i = de.indexOf(raw), c = i >= 0 ? vers[i] : raw;
    if (!/^[a-z0-9]$/.test(c)) continue;
    if (b.length >= 2 && b.at(-1) === c && b.at(-2) === c) continue;
    b += c;
  }
  return b;
}
/** « con » et « bite » ne sont des gros mots qu'en français, après certains mots ou seuls. */
const inFrench = (x, before, alone) => has(AFTER, x) && (alone || AFTER[x].has(before));
/** Mot arabe sans « et », « ô » ni article. */
const arabic = (w) => { const a = [...w].filter((c) => c >= "\u0620" && c <= "\u064a").join(""); return [a, a.replace(/^(و|يا)?(ال)?/, "")]; };
function severe(plain) {
  let joined = "", spelled = "", before = "", ar = "";
  const all = plain.split(" ").filter(Boolean);
  if (JA_PARTS.some((p) => plain.includes(p))) return true;
  for (const w of all) {
    const x = bare(w);
    if (WORDS.has(x) || (x === "bite" && inFrench(x, before, all.length === 1))) return true;
    before = x;
    const forms = arabic(w);
    if (forms[0]) { if (forms.some((v) => AR_WORDS.has(v))) return true; ar += forms[0]; }
    joined += x;
    if (x.length === 1) { spelled += x; continue; }
    if (spelled.length >= 2 && WORDS.has(spelled)) return true;
    spelled = "";
  }
  return (spelled.length >= 2 && WORDS.has(spelled)) || PARTS.some((p) => joined.includes(p)) || AR_PARTS.some((p) => ar.includes(p));
}

/** ["ok" | "refuse" | "pii" | "empty", texte éventuellement masqué] */
export function check(raw, max = MAX) {
  const text = clean(raw, max);
  if (text === "") return ["empty", ""];
  const plain = fold(text);
  if (PII.some((r) => r.test(plain))) return ["pii", ""];
  if (severe(plain)) return ["refuse", ""];
  const all = text.split(" ");
  let out = all.map((w, i) => (MASK.has(bare(w)) || inFrench(bare(w), bare(all[i - 1] ?? ""), all.length === 1) || RAW_MASK.has(w.toLowerCase().replace(/^[¡¿]+|[!?.,;:؟،]+$/g, "")) ? "♥".repeat(Math.min(w.length, 5)) : w)).join(" ");
  for (const p of JA_MASK) out = out.replaceAll(p, "♥".repeat(p.length));
  return ["ok", out];
}

/** Chaîne vide si le pseudo est accepté, sinon un code d'erreur. */
export function checkName(raw) {
  const name = clean(raw);
  if (name.length < (/[\u3040-\u30ff\u4e00-\u9fff]/.test(name) ? 2 : 3) || name.length > 16) return "name_length";
  if (!/^[\p{L}\p{N}][\p{L}\p{N} _-]*$/u.test(name)) return "name_chars";
  const x = bare(name);
  if (RESERVED.some((r) => x.includes(r)) || RAW_RESERVED.some((r) => fold(name).includes(r))) return "name_reserved";
  const [v, t] = check(name);
  if (v !== "ok" || t !== name) return "name_refused";
  return [...WORDS].some((w) => w.length >= 4 && x.includes(w) && x.length <= w.length + 3) ? "name_refused" : "";
}
