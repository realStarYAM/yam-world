"""Rassemble les textes français visibles : interface, règles, données et messages du serveur.
Les textes composés deviennent des modèles : « {0} cases sur {1} ».
python Outils/langues/extraire.py [sortie]"""
import glob, json, os, re, sys

RACINE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
IGNORE = ("Essai", "HubEssai", "Joueur", "VroidSdkPont", "Verifs", "Appareil2")
MOT = re.compile(r"[A-Za-zÀ-ÿ]{2,}")
CHAINE = re.compile(r'(\$?@?)"((?:[^"\\\n]|\\.)*)"')

def visible(s):
    if not MOT.search(s) or re.search(r"^[\w./:#-]+$", s) and not re.match(r"^[A-ZÀ-Ý][a-zà-ÿ]", s): return False
    if re.search(r"https?://|\.json|\.cfg|^--|\\\\|</|=>", s): return False
    return " " in s.strip() and bool(re.search(r"[a-zà-ÿ]", s)) or bool(re.match(r"^[A-ZÀ-Ý][a-zà-ÿ’'-]+[.…!?]?$", s))

def interpolees(t):
    """Chaînes $"…" avec leurs trous, même imbriquées."""
    i = 0
    while (i := t.find('$"', i)) >= 0:
        j, n, out, inside = i + 2, 0, "", []
        while t[j] != '"':
            if t[j] == "\\": out += t[j:j + 2]; j += 2; continue
            if t[j] == "{" and t[j + 1] == "{": out += "{"; j += 2; continue
            if t[j] == "}" and t[j + 1] == "}": out += "}"; j += 2; continue
            if t[j] == "{":
                p, k, q = 1, j + 1, False
                while p:
                    c = t[k]
                    if c == '"': q = not q
                    elif not q: p += (c == "{") - (c == "}")
                    k += 1
                inside.append(t[j + 1:k - 1]); out += "{%d}" % n; n += 1; j = k; continue
            out += t[j]; j += 1
        yield i, j + 1, out, inside
        i = j + 1

def code():
    for f in sorted(glob.glob(os.path.join(RACINE, "Assets/YAM/*/*.cs"))):
        rel = os.path.relpath(f, RACINE).replace("\\", "/")
        if "/Editor/" in rel or any(x in rel for x in IGNORE): continue
        t = open(f, encoding="utf8").read()
        t = re.sub(r"(?m)^\s*//.*$", "", t)
        t = re.sub(r"Debug\.Log\w*\([^;]*;|new GameObject\([^)]*\)|\bname = \$?\"[^\"]*\"|Shader\.Find\([^)]*\)|CreateFolder\([^;]*;", "", t)
        seen, cut = [], []
        for a, b, modele, dedans in interpolees(t):
            seen.append(modele); cut.append((a, b))
            for d in dedans: seen += [m[2] for m in CHAINE.finditer(d) if not m[1]]
        for a, b in reversed(cut): t = t[:a] + " " + t[b:]
        seen += [m[2] for m in CHAINE.finditer(t)]
        for s in seen:
            s = s.replace('\\"', '"').replace("\\n", "\n").replace("\\u00a0", "\u00a0")
            if visible(s): yield s, rel

def donnees():
    def marche(o, cle=""):
        if isinstance(o, dict):
            for k, v in o.items(): yield from marche(v, k)
        elif isinstance(o, list):
            for v in o: yield from marche(v, cle)
        elif isinstance(o, str) and visible(o): yield o
    for n in ("catalogue", "modules", "vehicules", "textes"):
        for s in marche(json.load(open(os.path.join(RACINE, "Assets/StreamingAssets/yam", n + ".json"), encoding="utf8"))): yield s, n + ".json"

def serveur():
    for f in sorted(glob.glob(os.path.join(RACINE, "web/serveur/src/*.js"))):
        t = re.sub(r"(?m)^\s*(//|/?\*).*$", "", open(f, encoding="utf8").read())
        for m in re.finditer(r'(?:non|Refus|refus)\(\s*(?:\d+,\s*)?"((?:[^"\\]|\\.)*)"', t):
            if visible(m[1]): yield m[1], os.path.basename(f)

def tout():
    vu = {}
    for source in (donnees, code, serveur):
        for s, ou in source(): vu.setdefault(s, ou)
    return vu

if __name__ == "__main__":
    vu = tout()
    ligne = lambda s: s.replace("\n", "\\n")
    if len(sys.argv) > 1:
        with open(sys.argv[1], "w", encoding="utf8", newline="\n") as f:
            avant = ""
            for i, (s, ou) in enumerate(vu.items()):
                if ou != avant: f.write("# " + ou + "\n"); avant = ou
                f.write(f"{i}|{ligne(s)}\n")
    print(len(vu), "textes,", sum(map(len, vu)), "caractères")
