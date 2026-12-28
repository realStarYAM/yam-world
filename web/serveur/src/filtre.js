// Premier niveau de modération : masque les gros mots, refuse insultes graves et informations personnelles. Mêmes règles que FiltreChat.cs.
export const MAX = 120;
const set = (s) => new Set(s.split(" "));
const MASK = set("merde putain con conne chiant bordel cul fuck fucking shit damn crap ass");
const WORDS = set("pute putes pd tg ntm fdp nazi sexe sexy nude nudes porn porno kys bitch whore slut bite batard suicidetoi");
const PARTS = [...set("connard connasse salope encule niquetamere niquer filsdepute tagueule motherfuck asshole")];
const RESERVED = [...set("admin moderateur moderator modo support yamworld officiel staff systeme")];
const PII = [
  /[\p{L}\p{N}_.+-]+\s*(@|\(at\)|(?<![\p{L}\p{N}_])arobase(?![\p{L}\p{N}_]))\s*[\p{L}\p{N}_-]+/u,
  /(https?:\/\/|www\.)\S+/u,
  /\b[\w-]{2,}\s?(\.|\bpoint\b)\s?(com|fr|net|org|gg|io|me|tv|be|ch|ca|ru|xyz)\b/u,
  /(\p{Nd}[\s.\-_/]*){8,}/u,
  /\b(snap|snapchat|insta|instagram|discord|whatsapp|telegram|tiktok)\b/u,
  /\b\d{1,4}\s*(bis|ter)?,?\s+(rue|avenue|boulevard|impasse|chemin|allee|place)\b/u,
  /\b(mon|ton|quel est ton)\s+(numero|adresse|mot de passe|mdp|ecole|college|lycee)\b/u,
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
function fold(text) {
  let b = "";
  for (const c of text.toLowerCase()) {
    const i = DE.indexOf(c);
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
function severe(plain) {
  let joined = "", spelled = "";
  for (const w of plain.split(" ").filter(Boolean)) {
    const x = bare(w);
    if (WORDS.has(x)) return true;
    joined += x;
    if (x.length === 1) { spelled += x; continue; }
    if (spelled.length >= 2 && WORDS.has(spelled)) return true;
    spelled = "";
  }
  return (spelled.length >= 2 && WORDS.has(spelled)) || PARTS.some((p) => joined.includes(p));
}

/** ["ok" | "refuse" | "pii" | "empty", texte éventuellement masqué] */
export function check(raw, max = MAX) {
  const text = clean(raw, max);
  if (text === "") return ["empty", ""];
  const plain = fold(text);
  if (PII.some((r) => r.test(plain))) return ["pii", ""];
  if (severe(plain)) return ["refuse", ""];
  return ["ok", text.split(" ").map((w) => (MASK.has(bare(w)) ? "♥".repeat(Math.min(w.length, 5)) : w)).join(" ")];
}

/** Chaîne vide si le pseudo est accepté, sinon un code d'erreur. */
export function checkName(raw) {
  const name = clean(raw);
  if (name.length < 3 || name.length > 16) return "name_length";
  if (!/^[\p{L}\p{N}][\p{L}\p{N} _-]*$/u.test(name)) return "name_chars";
  const x = bare(name);
  if (RESERVED.some((r) => x.includes(r))) return "name_reserved";
  const [v, t] = check(name);
  if (v !== "ok" || t !== name) return "name_refused";
  return [...WORDS].some((w) => w.length >= 4 && x.includes(w) && x.length <= w.length + 3) ? "name_refused" : "";
}
