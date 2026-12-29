"""Fabrique les langues du jeu à partir de Outils/langues/textes/*.txt.
Une ligne : français|anglais|espagnol|italien|arabe|japonais. {0} : partie variable, traduite à son tour. {0!} : nom ou texte d'une personne, jamais traduit.
Contrôle : six colonnes, parties variables identiques, aucun texte français traduit de deux façons."""
import glob, json, os, re, sys
ici = os.path.dirname(os.path.abspath(__file__)); vers = os.path.join(ici, "../../Assets/StreamingAssets/yam/langues")
langues = ("en", "es", "it", "ar", "ja")
d, d_ou, fautes = {l: {} for l in langues}, {}, []
for f in sorted(glob.glob(ici + "/textes/*.txt")):
    for n, ligne in enumerate(open(f, encoding="utf8"), 1):
        p = ligne.rstrip("\n").split("|"); ou = f"{os.path.basename(f)}:{n}"
        if len(p) != 6: fautes.append(f"{ou} : {len(p)} colonnes"); continue
        fr = p[0].replace("{0!}", "{0}"); trous = sorted(re.findall(r"\{\d+!?\}", p[0]))
        for l, t in zip(langues, p[1:]):
            if sorted(re.findall(r"\{\d+!?\}", t)) != trous: fautes.append(f"{ou} {l} : parties variables différentes")
            if not t: fautes.append(f"{ou} {l} : vide")
            if p[0] in d[l] and d[l][p[0]] != t: fautes.append(f"{ou} {l} : déjà traduit autrement ({d_ou[p[0]]}) : {p[0][:60]}")
            d[l].setdefault(p[0], t)
        d_ou.setdefault(p[0], ou)
for n in open(ici + "/textes/noms.liste", encoding="utf8").read().split("\n"):  # noms propres, identiques partout
    if n:
        for l in langues: d[l].setdefault(n, n)
for l in langues:
    for k, v in d[l].items():
        if "{" not in v and v in d[l] and d[l][v] != v and v != k: fautes.append(f"{l} : « {k} » donne « {v} », qui est aussi un texte français traduit « {d[l][v]} »")
if fautes: sys.stdout.buffer.write(("\n".join(fautes) + "\n").encode()); sys.exit(1)
os.makedirs(vers, exist_ok=True)
for l in langues:
    with open(f"{vers}/{l}.json", "w", encoding="utf8", newline="\n") as f: json.dump(d[l], f, ensure_ascii=False, separators=(",\n", ":"))
print(len(d["en"]), "textes,", ", ".join(f"{l} {os.path.getsize(f'{vers}/{l}.json') // 1024} Ko" for l in langues))
