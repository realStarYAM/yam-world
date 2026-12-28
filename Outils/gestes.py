"""Convertit des animations Mixamo (FBX binaires, sans maillage) en poses pour les avatars de YAM World.

    python -I Outils/gestes.py <dossier des FBX> Assets/StreamingAssets/yam/gestes.bytes

Les FBX d'origine ne sont ni modifiés, ni copiés dans le jeu : seules les rotations de 17 os, la place du bassin
et la hauteur du point le plus bas sont gardées, à 30 images par seconde.
"""
import sys, os, struct, zlib, math
from bisect import bisect_right

# id, fichier, boucle
LISTE = [
    ("hello", "Waving Gesture", False), ("bigwave", "Waving", False), ("point", "Sitting And Pointing", False),
    ("shake_a", "Shaking Hands 1", False), ("shake_b", "Shaking Hands 2", False),
    ("swing", "Swing Dancing", True), ("hiphop", "Hip Hop Dancing", True), ("gangnam", "Gangnam Style", True),
    ("uprock", "Breakdance Uprock Var 2", True), ("footwork", "Breakdance Footwork 3", True),
    ("freeze", "Breakdance Freeze Var 2", True), ("breakend", "Breakdance Footwork To Idle", True),
]
OS = ["Hips", "Spine1", "Spine2", "Neck", "Head", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand",
      "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"]
UP = [-1, 0, 1, 2, 3, 2, 5, 6, 2, 8, 9, 0, 11, 12, 0, 14, 15]
BAS = ["LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase", "LeftHand", "RightHand", "LeftLeg", "RightLeg", "LeftForeArm", "RightForeArm", "HeadTop_End", "Hips"]
FPS, SEC = 30, 46186158000


def lire(b):
    if b[:18] != b"Kaydara FBX Binary": raise SystemExit("FBX binaire attendu")
    v = struct.unpack_from("<I", b, 23)[0]
    tete = struct.Struct("<QQQB" if v >= 7500 else "<IIIB")
    tab = "fdlib"
    code = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "b"}
    seul = {"Y": "<h", "C": "<?", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}

    def noeud(p):
        fin, n, _, nl = tete.unpack_from(b, p)
        p += tete.size
        if fin == 0: return None, p
        nom = b[p:p + nl].decode("latin1"); p += nl
        props = []
        for _ in range(n):
            t = chr(b[p]); p += 1
            if t in seul:
                props.append(struct.unpack_from(seul[t], b, p)[0]); p += struct.calcsize(seul[t])
            elif t in tab:
                c, e, l = struct.unpack_from("<III", b, p); p += 12
                taille = l if e else c * struct.calcsize(code[t])
                brut = b[p:p + taille]; p += taille
                props.append(struct.unpack("<%d%s" % (c, code[t]), zlib.decompress(brut) if e else brut))
            else:
                l = struct.unpack_from("<I", b, p)[0]; p += 4
                props.append(b[p:p + l].decode("latin1") if t == "S" else b[p:p + l]); p += l
        enfants = []
        while p < fin:
            k, p = noeud(p)
            if k is None: break
            enfants.append(k)
        return (nom, props, enfants), fin

    p, out = 27, {}
    while p < len(b):
        k, p = noeud(p)
        if k is None: break
        out[k[0]] = k
    return out


def fils(n, nom): return next((k for k in n[2] if k[0] == nom), None)


def mul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx, aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def inv(q): return (-q[0], -q[1], -q[2], q[3])
def tourne(q, v): return mul(mul(q, (*v, 0)), inv(q))[:3]
def plus(a, b): return tuple(x + y for x, y in zip(a, b))
def vers(a, b): return tuple(-x for x in b) if sum(x * y for x, y in zip(a, b)) < 0 else b


def mele(a, b, k):
    q = [x * (1 - k) + y * k for x, y in zip(a, vers(a, b))]
    n = math.sqrt(sum(x * x for x in q))
    return tuple(x / n for x in q)


def rot(e):  # angles d'Euler XYZ en degrés
    x, y, z = (math.radians(v) / 2 for v in e)
    return mul((0, 0, math.sin(z), math.cos(z)), mul((0, math.sin(y), 0, math.cos(y)), (math.sin(x), 0, 0, math.cos(x))))


def clip(chemin):
    t = lire(open(chemin, "rb").read())
    objets = {k[1][0]: k for k in t["Objects"][2]}
    axe = {p[1][0]: p[1][4] for p in fils(t["GlobalSettings"], "Properties70")[2] if len(p[1]) > 4}
    if axe["UpAxis"] != 1: raise SystemExit("axe vertical inattendu : " + chemin)
    parent, anim, courbes = {}, {}, {}
    for c in t["Connections"][2]:
        a, d = objets.get(c[1][1]), objets.get(c[1][2])
        if a is None or d is None: continue
        if a[0] == d[0] == "Model": parent[c[1][1]] = c[1][2]
        elif a[0] == "AnimationCurveNode" and d[0] == "Model" and c[1][0] == "OP": anim[c[1][2], c[1][3]] = c[1][1]
        elif a[0] == "AnimationCurve" and d[0] == "AnimationCurveNode":
            courbes[c[1][2], c[1][3][-1]] = (fils(a, "KeyTime")[1][0], fils(a, "KeyValueFloat")[1][0])
    os_ = {}
    for i, o in objets.items():
        if o[0] == "Model":
            os_[o[1][1].split("\0")[0].split(":")[-1]] = (i, {q[1][0]: q[1][4:7] for q in fils(o, "Properties70")[2] if len(q[1]) >= 7})
    ids = {i: nom for nom, (i, _) in os_.items()}
    fin = max(k[-1] for k, _ in courbes.values()) / SEC
    n = int(round(fin * FPS)) + 1

    def valeur(i, p, nom, f):
        v = list(p.get(nom, (0, 0, 0)))
        c = anim.get((i, nom))
        for k, ax in enumerate("XYZ"):
            if (c, ax) not in courbes: continue
            temps, val = courbes[c, ax]
            x = f / FPS * SEC
            j = bisect_right(temps, x)
            if j == 0: v[k] = val[0]
            elif j == len(temps): v[k] = val[-1]
            else: v[k] = val[j - 1] + (val[j] - val[j - 1]) * (x - temps[j - 1]) / (temps[j] - temps[j - 1])
        return v

    def squelette(f):  # f None : repos, bras en T
        R, P = {}, {}
        def place(nom):
            if nom in R: return
            i, p = os_[nom]
            q = rot(p.get("PreRotation", (0, 0, 0)))
            lt = p.get("Lcl Translation", (0, 0, 0)) if f is None else valeur(i, p, "Lcl Translation", f)
            if f is not None: q = mul(q, rot(valeur(i, p, "Lcl Rotation", f)))
            up = ids.get(parent.get(i))
            if up is None: R[nom], P[nom] = q, tuple(lt)
            else:
                place(up)
                R[nom], P[nom] = mul(R[up], q), plus(P[up], tourne(R[up], lt))
        for nom in os_: place(nom)
        return R, P

    R0, P0 = squelette(None)
    # Seul le bassin est animé en place : au repos, ses pieds touchent le sol.
    sol = min(P0["LeftToeBase"][1], P0["RightToeBase"][1])
    haut = P0["Hips"][1] - sol
    bras = [x - y for x, y in zip(P0["LeftHand"], P0["LeftArm"])]
    if bras[0] < 0.97 * math.sqrt(sum(x * x for x in bras)): raise SystemExit("repos inattendu, bras en T vers +X : %s" % bras)
    epais = {"LeftHand": 3, "RightHand": 3, "LeftLeg": 6, "RightLeg": 6, "LeftForeArm": 4, "RightForeArm": 4, "HeadTop_End": 0, "Hips": 12}
    for k in BAS[:4]: epais[k] = P0[k][1] - sol
    Q, hip, bas = [], [], []
    for f in range(n):
        R, P = squelette(f)
        D = [mul(R[o], inv(R0[o])) for o in OS]
        q = [D[k] if UP[k] < 0 else mul(inv(D[UP[k]]), D[k]) for k in range(len(OS))]
        if Q: q = [vers(a, b) for a, b in zip(Q[-1], q)]
        Q.append(q)
        hip.append([v / haut for v in P["Hips"]])
        bas.append(min(P[k][1] - epais[k] for k in BAS) / haut)
    return Q, hip, bas, fin


def main(source, sortie):
    out = [struct.pack("<4sI", b"YAMG", len(LISTE))]
    for nom, fichier, boucle in LISTE:
        Q, hip, bas, fin = clip(os.path.join(source, "X Bot@" + fichier + ".fbx"))
        n = len(Q)
        h = [v[1] for v in hip]
        # Sur place : on retire la dérive, on garde le balancement.
        for k in (0, 2):
            a, b = hip[0][k], hip[-1][k]
            v = [hip[f][k] - (a + (b - a) * f / (n - 1) if boucle else a) for f in range(n)]
            m = sum(v) / n if boucle else 0
            for f in range(n): hip[f][k] = v[f] - m
        if boucle:
            # Raccord : la fin se fond dans le début.
            c, m = 12, n - 12
            for f in range(c):
                w = (f + 0.5) / c
                w = w * w * (3 - 2 * w)
                Q[f] = [mele(a, b, w) for a, b in zip(Q[m + f], Q[f])]
                hip[f] = [a * (1 - w) + b * w for a, b in zip(hip[m + f], hip[f])]
                bas[f] = bas[m + f] * (1 - w) + bas[f] * w
            Q, hip, bas = Q[:m], hip[:m], bas[:m]
            for f in range(1, m): Q[f] = [vers(a, b) for a, b in zip(Q[f - 1], Q[f])]
        z = tourne(Q[0][0], (0, 0, 1))
        print(f"{nom:9} {len(Q):4} images {fin:5.2f} s  bassin {min(h):.2f}..{max(h):.2f}  plus bas {min(bas):+.3f}..{max(bas):+.3f}  x {max(v[0] for v in hip)-min(v[0] for v in hip):.2f}  z {max(v[2] for v in hip)-min(v[2] for v in hip):.2f}  orienté {math.degrees(math.atan2(z[0], z[2])):.0f}°")
        e = nom.encode()
        out.append(struct.pack("<B", len(e)) + e + struct.pack("<HB", len(Q), boucle))
        for f in range(len(Q)):
            out.append(struct.pack("<68h", *(round(max(-1, min(1, v)) * 32767) for q in Q[f] for v in q)))
            out.append(struct.pack("<3f", hip[f][0], bas[f], hip[f][2]))
    open(sortie, "wb").write(b"".join(out))
    print(os.path.getsize(sortie) // 1024, "Ko")


main(*sys.argv[1:3])
