"""Extrait de Noto Sans CJK la police japonaise du jeu : kana, kanji courants (JIS X 0208) et signes utilisés par les textes.
  python Outils/langues/police_ja.py <NotoSansCJK-Regular.ttc> [sortie.otf]
La police d'origine est variable (CFF2) : ses contours sont figés à la graisse normale (400), sans indications de rendu. Noto Sans CJK : licence SIL Open Font License 1.1."""
import glob, os, struct, sys

ici = os.path.dirname(os.path.abspath(__file__))
source = open(sys.argv[1], "rb").read()
sortie = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ici, "../../Assets/StreamingAssets/yam/polices/NotoSansJP.otf")

def tables(at):
    n = struct.unpack(">H", source[at + 4:at + 6])[0]
    return {source[at + 12 + 16 * i:at + 16 + 16 * i].decode(): struct.unpack(">II", source[at + 20 + 16 * i:at + 28 + 16 * i]) for i in range(n)}

def nom(t):
    o, _ = t["name"]
    _, n, s = struct.unpack(">HHH", source[o:o + 6])
    for i in range(n):
        p, _, l, k, ln, of = struct.unpack(">6H", source[o + 6 + 12 * i:o + 18 + 12 * i])
        if k == 4 and p == 3 and l == 0x409: return source[o + s + of:o + s + of + ln].decode("utf-16-be")

if source[:4] == b"ttcf":
    faces = [tables(a) for a in struct.unpack(f">{struct.unpack('>I', source[8:12])[0]}I", source[12:12 + 4 * struct.unpack('>I', source[8:12])[0]])]
else: faces = [tables(0)]
face = next(t for t in faces if nom(t) == "Noto Sans CJK JP Regular" or len(faces) == 1)
T = {k: source[o:o + n] for k, (o, n) in face.items()}

# --- Caractères gardés ---
garde = set(range(0x20, 0x7f)) | set(range(0xa0, 0x180)) | set(range(0x2010, 0x2040)) | set(range(0x3000, 0x3100)) | set(range(0xff00, 0xfff0))
for a in range(0xa1, 0xff):
    for b in range(0xa1, 0xff):
        try: garde.add(ord(bytes((a, b)).decode("euc_jp")))
        except (UnicodeDecodeError, TypeError): pass
for f in glob.glob(os.path.join(ici, "textes/*.txt")): garde |= {ord(c) for c in open(f, encoding="utf8").read()}

# --- Caractère -> dessin d'origine, puis numéros resserrés ---
def u16(b, o): return struct.unpack(">H", b[o:o + 2])[0]
def u32(b, o): return struct.unpack(">I", b[o:o + 4])[0]
def i16(b, o): return struct.unpack(">h", b[o:o + 2])[0]
c = T["cmap"]
at = next(u32(c, 8 + 8 * i) for i in range(u16(c, 2)) if struct.unpack(">HH", c[4 + 8 * i:8 + 8 * i]) == (3, 10))
ancien = {}
for i in range(u32(c, at + 12)):
    a, b, g = struct.unpack(">3I", c[at + 16 + 12 * i:at + 28 + 12 * i])
    for u in range(a, b + 1):
        if u in garde: ancien[u] = g + u - a
glyphes = [0] + sorted(set(ancien.values()) - {0})
numero = {g: i for i, g in enumerate(glyphes)}
carte = {u: numero[g] for u, g in ancien.items()}

# --- Graisse 400 : poids de chaque zone de variation ---
f = T["fvar"]; o = u16(f, 4)
bas, defaut, max_ = (struct.unpack(">i", f[o + 4 + 4 * i:o + 8 + 4 * i])[0] / 65536 for i in range(3))
pos = (400 - defaut) / (max_ - defaut) if 400 >= defaut else (400 - defaut) / (defaut - bas)
v = T["avar"]; paires = [(i16(v, 10 + 4 * i) / 16384, i16(v, 12 + 4 * i) / 16384) for i in range(u16(v, 8))]
for (x0, y0), (x1, y1) in zip(paires, paires[1:]):
    if x0 <= pos <= x1 and x1 > x0: pos = y0 + (y1 - y0) * (pos - x0) / (x1 - x0); break
def magasin(b, o):
    """Magasin de variations : pour chaque jeu, les zones et leurs poids, et les écarts."""
    r = o + u32(b, o + 2); poids = []
    for i in range(u16(b, r + 2)):
        d, p, e = (i16(b, r + 4 + 6 * i + 2 * k) / 16384 for k in range(3))
        poids.append(1 if p == 0 or pos == p else 0 if pos <= d or pos >= e else (pos - d) / (p - d) if pos < p else (e - pos) / (e - p))
    jeux = []
    for i in range(u16(b, o + 6)):
        q = o + u32(b, o + 8 + 4 * i); n, w, k = u16(b, q), u16(b, q + 2), u16(b, q + 4)
        long, w = w >> 15, w & 0x7fff
        zones = [poids[u16(b, q + 6 + 2 * j)] for j in range(k)]
        L = (4 if long else 2, 2 if long else 1); ligne = w * L[0] + (k - w) * L[1]; d0 = q + 6 + 2 * k
        def ecart(m, q=d0, w=w, k=k, L=L, ligne=ligne, zones=zones):
            p, t = q + m * ligne, 0
            for j in range(k):
                z = L[0] if j < w else L[1]
                t += int.from_bytes(b[p:p + z], "big", signed=True) * zones[j]; p += z
            return t
        jeux.append((zones, ecart))
    return jeux

# --- Contours ---
cff = T["CFF2"]
def index(p):
    n = u32(cff, p)
    if n == 0: return [], p + 4
    z = cff[p + 4]; o = [int.from_bytes(cff[p + 5 + i * z:p + 5 + (i + 1) * z], "big") for i in range(n + 1)]
    b = p + 4 + (n + 1) * z
    return [(b + o[i], b + o[i + 1]) for i in range(n)], b + o[-1]
def dico(b):
    r, pile, i = {}, [], 0
    while i < len(b):
        v = b[i]
        if v < 28:
            if v == 12: r[(12, b[i + 1])] = pile; i += 2; pile = []
            elif v == 23: i += 1
            else: r[v] = pile; i += 1; pile = []
        elif v == 28: pile.append(i16(b, i + 1)); i += 3
        elif v == 29: pile.append(struct.unpack(">i", b[i + 1:i + 5])[0]); i += 5
        elif v == 30:
            i += 1
            while b[i] & 15 != 15 and b[i] >> 4 != 15: i += 1
            pile.append(0); i += 1
        elif v < 247: pile.append(v - 139); i += 1
        elif v < 251: pile.append((v - 247) * 256 + b[i + 1] + 108); i += 2
        else: pile.append(-(v - 251) * 256 - b[i + 1] - 108); i += 2
    return r
haut = dico(cff[cff[2]:cff[2] + u16(cff, 3)])
globales, _ = index(cff[2] + u16(cff, 3)); dessins, _ = index(haut[17][0]); fd, _ = index(haut[(12, 36)][0])
jeux = magasin(cff, haut[24][0] + 2)
q = haut[(12, 37)][0]; quel = [0] * len(dessins)
if cff[q] == 0: quel = list(cff[q + 1:q + 1 + len(dessins)])
else:
    n = u16(cff, q + 1)
    for i in range(n): a = u16(cff, q + 3 + 3 * i); b = u16(cff, q + 6 + 3 * i); quel[a:b] = [cff[q + 5 + 3 * i]] * (b - a)
prives = []
for x in fd:
    n, o = dico(cff[slice(*x)])[18]; pv = dico(cff[o:o + n])
    prives.append((index(o + pv[19][0])[0] if 19 in pv else [], pv.get(22, [0])[0]))
def biais(l): return 107 if len(l) < 1240 else 1131 if len(l) < 33900 else 32768

def tracer(g):
    """Contour en coordonnées absolues : ("m", x, y), ("l", x, y) ou ("c", six nombres)."""
    locales, jeu = prives[quel[g]]
    s, r = [], []; e = dict(x=0.0, y=0.0, n=0, jeu=jeu)
    def va(dx, dy): e["x"] += dx; e["y"] += dy; return e["x"], e["y"]
    def ligne(dx, dy): r.append(("l", *va(dx, dy)))
    def courbe(a, b, c, d, i, j): r.append(("c", *va(a, b), *va(c, d), *va(i, j)))
    def jouer(b):
        i = 0
        while i < len(b):
            v = b[i]; i += 1
            if v == 28: s.append(i16(b, i)); i += 2; continue
            if v == 255: s.append(struct.unpack(">i", b[i:i + 4])[0] / 65536); i += 4; continue
            if v >= 251: s.append(-(v - 251) * 256 - b[i] - 108); i += 1; continue
            if v >= 247: s.append((v - 247) * 256 + b[i] + 108); i += 1; continue
            if v >= 32: s.append(v - 139); continue
            if v in (10, 29):
                l = locales if v == 10 else globales
                jouer(cff[slice(*l[int(s.pop()) + biais(l)])]); continue
            if v == 15: e["jeu"] = int(s.pop()); continue
            if v == 16:
                n = int(s.pop()); z = jeux[e["jeu"]][0]; k = len(z); d = s[len(s) - n * (k + 1):]; del s[len(s) - n * (k + 1):]
                s.extend(d[j] + sum(d[n + j * k + m] * z[m] for m in range(k)) for j in range(n)); continue
            a = s[:]; s.clear(); n = len(a)
            if v in (1, 3, 18, 23): e["n"] += n // 2
            elif v in (19, 20): e["n"] += n // 2; i += (e["n"] + 7) // 8
            elif v == 21: r.append(("m", *va(a[-2], a[-1])))
            elif v == 22: r.append(("m", *va(a[-1], 0)))
            elif v == 4: r.append(("m", *va(0, a[-1])))
            elif v == 5:
                for j in range(0, n, 2): ligne(a[j], a[j + 1])
            elif v in (6, 7):
                for j in range(n): ligne(a[j], 0) if (j % 2 == 0) == (v == 6) else ligne(0, a[j])
            elif v == 8:
                for j in range(0, n, 6): courbe(*a[j:j + 6])
            elif v == 24:
                for j in range(0, n - 2, 6): courbe(*a[j:j + 6])
                ligne(a[-2], a[-1])
            elif v == 25:
                for j in range(0, n - 6, 2): ligne(a[j], a[j + 1])
                courbe(*a[-6:])
            elif v in (26, 27):
                plus = a.pop(0) if n % 4 else 0
                for j in range(0, len(a), 4):
                    p, x, y, w = a[j:j + 4]
                    courbe(plus, p, x, y, 0, w) if v == 26 else courbe(p, plus, x, y, w, 0)
                    plus = 0
            elif v in (30, 31):
                h, j = v == 31, 0
                while j + 4 <= n:
                    p, x, y, w = a[j:j + 4]; j += 4
                    f = a[j] if n - j == 1 else 0
                    courbe(p, 0, x, y, f, w) if h else courbe(0, p, x, y, w, f)
                    h = not h
            elif v == 12:
                v = b[i]; i += 1
                if v == 35: courbe(*a[:6]); courbe(*a[6:12])
                elif v == 34: courbe(a[0], 0, a[1], a[2], a[3], 0); courbe(a[4], 0, a[5], -a[2], a[6], 0)
                elif v == 36: courbe(a[0], a[1], a[2], a[3], a[4], 0); courbe(a[5], 0, a[6], a[7], a[8], -(a[1] + a[3] + a[7]))
                elif v == 37:
                    dx, dy = sum(a[0:10:2]), sum(a[1:10:2]); courbe(*a[:6])
                    courbe(*a[6:10], a[10], -dy) if abs(dx) > abs(dy) else courbe(*a[6:10], -dx, a[10])
                else: raise ValueError(f"opération 12 {v}")
            elif v != 11: raise ValueError(f"opération {v}")
    jouer(cff[slice(*dessins[g])])
    return r

def nb(n):
    if -107 <= n <= 107: return bytes((n + 139,))
    if 108 <= n <= 1131: n -= 108; return bytes((247 + (n >> 8), n & 255))
    if -1131 <= n <= -108: n = -n - 108; return bytes((251 + (n >> 8), n & 255))
    return b"\x1c" + struct.pack(">h", n)
boite = [9999, 9999, -9999, -9999]
def coder(trait, large):
    r, x, y, suite, quoi = nb(large), 0, 0, [], ""
    def fin():
        nonlocal r, suite
        if suite: r += b"".join(map(nb, suite)) + (b"\x05" if quoi == "l" else b"\x08")
        suite = []
    for t in trait:
        p = [round(z) for z in t[1:]]; d = []
        for i in range(0, len(p), 2):
            d += [p[i] - x, p[i + 1] - y]; x, y = p[i], p[i + 1]
            boite[:] = [min(boite[0], x), min(boite[1], y), max(boite[2], x), max(boite[3], y)]
        if t[0] == "m": fin(); r += nb(d[0]) + nb(d[1]) + b"\x15"; continue
        if t[0] != quoi or len(suite) + len(d) > 48: fin(); quoi = t[0]
        suite += d
    fin()
    return r + b"\x0e"

# --- Largeurs ---
hv = T["HVAR"]; ecarts = magasin(hv, u32(hv, 4)); m = u32(hv, 8); nl = u16(T["hhea"], 34); hm = T["hmtx"]
def largeur(g):
    w = u16(hm, 4 * min(g, nl - 1))
    if m:
        z, n = hv[m + 1], u16(hv, m + 2) if hv[m] == 0 else u32(hv, m + 2)
        t, b, q = ((z >> 4) & 3) + 1, (z & 15) + 1, m + (4 if hv[m] == 0 else 6)
        x = int.from_bytes(hv[q + t * min(g, n - 1):q + t * min(g, n - 1) + t], "big"); a, b = x >> b, x & ((1 << b) - 1)
    else: a, b = g >> 16, g & 0xffff
    return round(w + ecarts[a][1](b))
traits, mesures = [], b""
for g in glyphes:
    t, w = tracer(g), largeur(g)
    traits.append(coder(t, w)); xs = [z for p in t for z in p[1::2]]
    mesures += struct.pack(">Hh", w, round(min(xs)) if xs else 0)
T["hmtx"] = mesures
T["hhea"] = T["hhea"][:34] + struct.pack(">H", len(glyphes))
T["maxp"] = struct.pack(">IH", 0x5000, len(glyphes))

# --- CFF simple, numéroté par dessin ---
def ecrire(l):
    if not l: return b"\0\0"
    t = 1; o = [1]
    for x in l: t += len(x); o.append(t)
    z = (t.bit_length() + 7) // 8
    return struct.pack(">HB", len(l), z) + b"".join(v.to_bytes(z, "big") for v in o) + b"".join(l)
def gros(*n): return b"".join(b"\x1d" + struct.pack(">i", x) for x in n)
nom_ = ecrire([b"NotoSansCJKjp-YAM"]); textes = ecrire([b"Adobe", b"Identity", b"SIL Open Font License 1.1"])
def tete(a, b, cs, f):
    return ecrire([gros(391, 392, 0) + b"\x0c\x1e" + gros(393) + b"\x00" + gros(*boite) + b"\x05" + gros(len(glyphes)) + b"\x0c\x22" + gros(a) + b"\x0f" + gros(b) + b"\x0c\x25" + gros(cs) + b"\x11" + gros(f) + b"\x0c\x24"])
charset = b"\x02" + struct.pack(">HH", 1, len(glyphes) - 2)
select = b"\x03" + struct.pack(">HHBH", 1, 0, 0, len(glyphes))
corps = ecrire(traits); prive = gros(0) + b"\x14" + gros(0) + b"\x15"
o1 = 4 + len(nom_) + len(tete(0, 0, 0, 0)) + len(textes) + 2; o2 = o1 + len(charset); o3 = o2 + len(select); o4 = o3 + len(corps)
def sous(o): return ecrire([gros(len(prive), o) + b"\x12"])
T["CFF "] = b"\1\0\4\4" + nom_ + tete(o1, o2, o3, o4) + textes + b"\0\0" + charset + select + corps + sous(o4 + len(sous(0))) + prive

# --- Table des caractères ---
def groupes(m):
    l = []
    for u, g in sorted(m.items()):
        if l and u == l[-1][1] + 1 and g == l[-1][2] + u - l[-1][0]: l[-1][1] = u
        else: l.append([u, u, g])
    return l
def f12(m):
    l = groupes(m)
    return struct.pack(">HHIII", 12, 0, 16 + 12 * len(l), 0, len(l)) + b"".join(struct.pack(">3I", *x) for x in l)
def f4(m):
    l = groupes({u: g for u, g in m.items() if u < 0xffff}) + [[0xffff, 0xffff, 0]]
    n = len(l); e = n.bit_length() - 1
    d = [1 if x[0] == 0xffff else (x[2] - x[0]) & 0xffff for x in l]
    b = struct.pack(f">{n}H", *[x[1] for x in l]) + b"\0\0" + struct.pack(f">{n}H", *[x[0] for x in l]) + struct.pack(f">{n}H", *d) + bytes(2 * n)
    if 14 + len(b) > 0xffff: raise ValueError("table des caractères trop longue")
    return struct.pack(">7H", 4, 14 + len(b), 0, 2 * n, 2 << e, e, 2 * n - (2 << e)) + b
a4, a12 = f4(carte), f12(carte)
T["cmap"] = struct.pack(">HH", 0, 2) + struct.pack(">HHI", 3, 1, 20) + struct.pack(">HHI", 3, 10, 20 + len(a4)) + a4 + a12

# --- Écriture ---
garder = [k for k in ("CFF ", "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post") if k in T]
def somme(b): b += bytes(-len(b) % 4); return sum(struct.unpack(f">{len(b) // 4}I", b)) & 0xffffffff
T["head"] = T["head"][:8] + bytes(4) + T["head"][12:]
n = len(garder); e = n.bit_length() - 1
tab, donnees, at = b"", b"", 12 + 16 * n
for k in garder:
    tab += k.encode() + struct.pack(">III", somme(T[k]), at + len(donnees), len(T[k]))
    if k == "head": ou_tete = at + len(donnees) + 8
    donnees += T[k] + bytes(-len(T[k]) % 4)
r = bytearray(b"OTTO" + struct.pack(">4H", n, 16 << e, e, 16 * n - (16 << e)) + tab + donnees)
r[ou_tete:ou_tete + 4] = struct.pack(">I", (0xb1b0afba - somme(bytes(r))) & 0xffffffff)
os.makedirs(os.path.dirname(os.path.abspath(sortie)), exist_ok=True)
open(sortie, "wb").write(r)
print(f"{len(carte)} caractères, {len(glyphes)} dessins, {len(r) / 1e6:.2f} Mo")
