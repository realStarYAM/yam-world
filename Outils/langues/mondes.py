"""Mondes par langue : ajoute les lieux de chaque communauté à catalogue.json. Le monde français garde les lieux d'origine.
   python Outils/langues/mondes.py
Contrôle : rien ne se chevauche, rien ne dépasse, et tout ce qui s'utilise s'atteint depuis l'arrivée."""
import copy, json, os
F = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/StreamingAssets/yam/catalogue.json")

# id de langue : nom du monde, ciel, teinte des feuilles et de l'herbe (couleur, force), décor
V = lambda ids, pts: [[ids, x, y, 0] for x, y in pts]
MONDES = {
 "en": dict(noms=["Place aux Lanternes", "Willow City", "Café de la Théière", "Jardin de la Prairie"],
  place="Une place boisée éclairée par ses lanternes.", ciel=["9cc3d9", "e9dcc0"], feuille=["4f8f57", 0.35], herbe=["6fb06a", 0.25], mur="3f5a6b",
  plaza=[["fontaine", 4, 4, 0], ["banc", 4, 2, 0], ["banc", 2, 4, 3], ["banc", 7, 4, 1], ["banc", 4, 7, 2], ["etal", 9, 1, 0], ["panneau", 1, 9, 3], ["arche", 11, 11, 0], ["borne", 0, 6, 3]]
   + V("fete_lanterne", [(2, 2), (7, 2), (2, 7), (7, 7), (9, 9), (12, 9)]) + V("reverbere", [(9, 4), (6, 9)])
   + V("arbre", [(0, 0), (2, 0), (4, 0), (6, 0), (12, 0), (0, 2), (0, 4), (0, 11), (2, 12), (5, 12), (8, 12), (12, 3)]) + V("buisson", [(1, 1), (7, 1), (12, 2), (0, 8), (3, 11), (7, 11)]),
  garden=[["mare", 7, 2, 0], ["culture", 1, 3, 0], ["culture", 4, 3, 0], ["culture", 1, 5, 0], ["culture", 1, 8, 0], ["culture", 4, 8, 0], ["banc", 8, 8, 0], ["arche", 11, 11, 0], ["panneau", 9, 10, 0]]
   + V("arbre", [(0, 0), (2, 0), (4, 0), (6, 0), (9, 0), (12, 0), (0, 2), (0, 11), (3, 12), (6, 12)]) + V("buisson", [(10, 2), (12, 3), (0, 7), (8, 12), (12, 9)]),
  cafe=[["comptoir", 6, 1, 0], ["comptoir", 8, 1, 0], ["jukebox", 0, 6, 3], ["canape", 1, 0, 0], ["table", 1, 2, 0], ["fauteuil", 3, 2, 1], ["borne", 0, 4, 3], ["lampe", 0, 0, 0], ["plante", 4, 0, 0], ["plante", 10, 0, 0], ["arche", 10, 9, 0], ["chaise", 9, 8, 1], ["table", 8, 8, 0], ["chaise", 7, 8, 3], ["plante", 0, 10, 0], ["etagere", 5, 10, 2]]),
 "es": dict(noms=["Place du Belvédère", "Villa Yamira", "Café de la Guitare", "Jardin des Orangers"],
  place="Une grande place ensoleillée, pleine de fleurs.", ciel=["7ec8e6", "ffd9a0"], feuille=["8fb63e", 0.4], herbe=["c2c560", 0.3], mur="a8522f",
  plaza=[["fontaine", 5, 5, 0], ["banc", 3, 3, 0], ["banc", 7, 3, 0], ["banc", 3, 8, 2], ["banc", 7, 8, 2], ["etal", 1, 1, 0], ["panneau", 0, 10, 3], ["arche", 11, 11, 0], ["borne", 12, 3, 1]]
   + V("fete_parasol", [(5, 2), (2, 6), (9, 4)]) + V("bassin", [(4, 5), (7, 5), (4, 6), (7, 6)]) + V("reverbere", [(3, 10), (9, 9)])
   + V("palmier", [(0, 0), (12, 0), (0, 12), (6, 0)]) + V("arbre", [(4, 0), (8, 0), (0, 4), (4, 12), (8, 12)]) + V("buisson", [(3, 0), (5, 0), (7, 0), (9, 0), (0, 3), (0, 5), (0, 6), (0, 8), (2, 12), (3, 12), (5, 12), (7, 12)]),
  garden=[["mare", 4, 1, 0], ["culture", 1, 4, 0], ["culture", 4, 4, 0], ["culture", 1, 7, 0], ["culture", 4, 7, 0], ["culture", 1, 9, 0], ["banc", 8, 4, 0], ["arche", 11, 11, 0], ["panneau", 9, 9, 0], ["fete_parasol", 9, 2, 0]]
   + V("arbre", [(0, 0), (2, 0), (7, 0), (9, 0), (11, 0), (0, 2), (0, 6), (0, 11), (3, 12), (6, 12), (12, 3), (12, 9)]) + V("buisson", [(1, 0), (8, 0), (10, 0), (4, 12), (5, 12)]),
  cafe=[["comptoir", 1, 1, 0], ["comptoir", 3, 1, 0], ["jukebox", 0, 8, 3], ["banquette", 7, 0, 0], ["table", 8, 2, 0], ["chaise", 7, 2, 3], ["borne", 0, 3, 3], ["plante", 0, 0, 0], ["plante", 6, 0, 0], ["plante", 10, 0, 0], ["arche", 10, 9, 0], ["chaise", 9, 8, 1], ["table", 8, 8, 0], ["chaise", 7, 8, 3], ["lampe", 10, 3, 0], ["fete_etoiles", 0, 10, 0], ["palmier", 5, 10, 0]]),
 "it": dict(noms=["Place du Soleil", "Yamora", "Café du Tournesol", "Jardin des Citronniers"],
  place="Une place ronde où l'on se retrouve au bord de l'eau.", ciel=["86bfe8", "ffe0b8"], feuille=["6f9a4a", 0.35], herbe=["9fc06a", 0.3], mur="b8742f",
  plaza=[["fontaine", 5, 5, 0], ["mare", 1, 1, 0], ["mare", 1, 3, 0], ["mare", 3, 1, 0], ["banc", 5, 3, 0], ["banc", 3, 5, 3], ["banc", 5, 8, 2], ["banc", 8, 5, 1], ["etal", 9, 1, 0], ["panneau", 1, 9, 3], ["arche", 11, 11, 0], ["borne", 0, 7, 3]]
   + V("reverbere", [(3, 3), (8, 3), (3, 8), (8, 8)]) + V("table", [(10, 9)]) + [["chaise", 11, 9, 1], ["chaise", 9, 9, 3]]
   + V("arbre", [(0, 0), (6, 0), (12, 0), (0, 5), (0, 11), (4, 12), (8, 12)]) + V("plante", [(5, 1), (7, 1), (12, 3), (12, 4), (2, 12), (6, 12)]) + V("buisson", [(3, 0), (4, 0), (8, 0), (3, 12), (5, 12), (7, 12)]),
  garden=[["mare", 1, 1, 0], ["culture", 4, 2, 0], ["culture", 4, 4, 0], ["culture", 1, 4, 0], ["culture", 1, 8, 0], ["culture", 4, 8, 0], ["banc", 8, 2, 0], ["arche", 11, 11, 0], ["panneau", 9, 9, 0], ["table", 9, 4, 0], ["chaise", 8, 4, 3]]
   + V("arbre", [(0, 0), (4, 0), (6, 0), (8, 0), (10, 0), (12, 0), (0, 6), (0, 10), (2, 12), (5, 12), (8, 12), (12, 4)]) + V("plante", [(3, 0), (12, 2), (12, 9), (0, 12)]),
  cafe=[["comptoir", 5, 1, 0], ["comptoir", 7, 1, 0], ["jukebox", 0, 7, 3], ["piano", 1, 0, 0], ["chaise", 1, 1, 2], ["borne", 0, 4, 3], ["plante", 0, 0, 0], ["plante", 10, 0, 0], ["lampe", 4, 0, 0], ["arche", 10, 9, 0], ["chaise", 9, 8, 1], ["table", 8, 8, 0], ["chaise", 7, 8, 3], ["table", 9, 3, 0], ["chaise", 8, 3, 3], ["chaise", 10, 3, 1], ["plante", 0, 10, 0], ["plante", 5, 10, 0]]),
 "ar": dict(noms=["Place des Palmiers", "Yaqout", "Café de la Menthe", "Jardin du Jasmin"],
  place="Des palmiers, de l'ombre et une fontaine fraîche.", ciel=["79b8d8", "ffd2a6"], feuille=["5f9e6e", 0.3], herbe=["d9c08a", 0.6], mur="2f6f6b",
  plaza=[["fontaine", 5, 5, 0], ["banc", 5, 2, 0], ["banc", 5, 9, 2], ["banc", 2, 5, 3], ["etal", 2, 1, 0], ["panneau", 1, 10, 3], ["arche", 11, 11, 0], ["borne", 0, 8, 3]]
   + V("bassin", [(4, 4), (7, 4), (4, 7), (7, 7), (5, 4), (6, 7)]) + V("fete_lanterne", [(3, 3), (8, 3), (3, 8), (8, 8)])
   + V("palmier", [(0, 0), (5, 0), (8, 0), (12, 0), (0, 3), (0, 6), (0, 12), (4, 12), (8, 12), (12, 3), (10, 9)]) + V("fete_parasol", [(10, 2)]) + V("buisson", [(6, 0), (7, 0), (0, 4), (0, 5), (5, 12), (6, 12), (7, 12)]),
  garden=[["mare", 4, 2, 0], ["culture", 1, 2, 0], ["culture", 1, 4, 0], ["culture", 4, 5, 0], ["culture", 1, 8, 0], ["culture", 4, 8, 0], ["banc", 8, 3, 0], ["arche", 11, 11, 0], ["panneau", 9, 9, 0], ["fete_lanterne", 9, 5, 0]]
   + V("palmier", [(0, 0), (3, 0), (8, 0), (11, 0), (0, 6), (0, 12), (4, 12), (12, 4)]) + V("buisson", [(1, 0), (2, 0), (5, 0), (6, 0), (0, 10), (2, 12), (6, 12), (12, 2), (12, 9)]) + V("bassin", [(6, 2), (6, 3)]),
  cafe=[["comptoir", 1, 1, 0], ["comptoir", 3, 1, 0], ["jukebox", 0, 6, 3], ["banquette", 6, 0, 0], ["table", 7, 2, 0], ["tapis_rond", 8, 2, 0], ["borne", 0, 3, 3], ["fete_lanterne", 0, 0, 0], ["fete_lanterne", 9, 0, 0], ["palmier", 10, 0, 0], ["arche", 10, 9, 0], ["coque", 9, 8, 1], ["table", 8, 8, 0], ["coque", 7, 8, 3], ["plante", 0, 10, 0], ["bassin", 5, 10, 0]]),
 "ja": dict(noms=["Place des Cerisiers", "Yunagi", "Café des Lucioles", "Jardin des Érables"],
  place="Une place paisible entre les arbres roses et l'étang.", ciel=["b9cfe8", "ffd7dc"], feuille=["f29cb7", 0.8], herbe=["8fc08a", 0.25], mur="4a3b5c",
  jardin=["d9572f", 0.75],
  plaza=[["fontaine", 6, 5, 0], ["mare", 1, 4, 0], ["mare", 1, 6, 0], ["banc", 3, 3, 0], ["banc", 6, 2, 0], ["banc", 6, 8, 2], ["etal", 9, 1, 0], ["panneau", 1, 10, 3], ["arche", 11, 11, 0], ["borne", 0, 9, 3]]
   + V("fete_lanterne", [(3, 5), (3, 6), (9, 4), (9, 8)])
   + V("arbre", [(0, 0), (2, 0), (5, 0), (7, 0), (12, 0), (2, 2), (0, 5), (0, 8), (3, 9), (0, 12), (3, 12), (6, 12), (9, 12), (12, 3)]) + V("buisson", [(3, 1), (1, 3), (0, 7), (5, 10), (4, 12), (12, 4)]),
  garden=[["mare", 4, 4, 0], ["mare", 1, 7, 0], ["culture", 1, 2, 0], ["culture", 4, 2, 0], ["culture", 1, 4, 0], ["culture", 4, 8, 0], ["culture", 1, 10, 0], ["banc", 8, 4, 0], ["arche", 11, 11, 0], ["panneau", 9, 9, 0], ["paravent", 8, 1, 0], ["fete_lanterne", 8, 7, 0]]
   + V("arbre", [(0, 0), (2, 0), (4, 0), (7, 0), (10, 0), (12, 0), (0, 5), (0, 9), (0, 12), (4, 12), (7, 12), (12, 4)]) + V("buisson", [(3, 0), (12, 2), (5, 12), (12, 9)]),
  cafe=[["comptoir", 6, 1, 0], ["comptoir", 8, 1, 0], ["jukebox", 0, 7, 3], ["paravent", 1, 0, 0], ["table", 2, 2, 0], ["coque", 1, 2, 3], ["coque", 3, 2, 1], ["borne", 0, 4, 3], ["fete_lanterne", 0, 0, 0], ["fete_lanterne", 4, 0, 0], ["plante", 10, 0, 0], ["arche", 10, 9, 0], ["coque", 9, 8, 1], ["table", 8, 8, 0], ["coque", 7, 8, 3], ["plante", 0, 10, 0], ["fete_lanterne", 5, 10, 0]]),
}
# Façades et pavés de la ville, murs et fond du café, et ce qui borde le trottoir de l'arrivée.
ALLURE = {
 "en": dict(facade=["8a9aa8", 0.55], pave=["a9b3b8", 0.45], cafe=["4f6f7d", 0.8], fond=["24343d", "4d6872"], bord=["fete_lanterne", "arbre", "fete_lanterne"]),
 "es": dict(facade=["f0a35e", 0.6], pave=["e2a778", 0.45], cafe=["d98a4a", 0.8], fond=["6b2f1c", "b8613a"], bord=["fete_parasol", "plante", "palmier"]),
 "it": dict(facade=["eec86a", 0.6], pave=["e8d3a0", 0.45], cafe=["e0b352", 0.8], fond=["5c4a1c", "a88a3e"], bord=["plante", "arbre", "plante"]),
 "ar": dict(facade=["ecd2a4", 0.75], pave=["e6c793", 0.55], cafe=["3f9088", 0.8], fond=["143c3a", "2f6f6b"], bord=["palmier", "fete_lanterne", "palmier"]),
 "ja": dict(facade=["d9c3cf", 0.6], pave=["bcb4c4", 0.45], cafe=["5d5a86", 0.8], fond=["1d1b38", "4a4672"], bord=["arbre", "fete_lanterne", "arbre"]),
}
# Yam City garde ses routes et ses bâtiments utiles : le parc et la verdure changent.
PARC = {
 "en": dict(arbre="arbre", parc=[["fontaine", 40, 40, 0], ["mare", 46, 46, 0], ["etal", 48, 38, 0], ["borne", 50, 41, 1], ["banc", 40, 38, 0], ["banc", 40, 43, 2], ["banc", 44, 47, 3], ["banc", 48, 49, 2]]
   + V("arbre", [(37, 37), (44, 37), (37, 44), (39, 47), (42, 50), (50, 45), (50, 50), (45, 43)]) + V("fete_lanterne", [(38, 42), (43, 39), (43, 45), (49, 43)])),
 "es": dict(arbre="palmier", parc=[["fontaine", 43, 43, 0], ["etal", 38, 38, 0], ["borne", 50, 41, 1], ["banc", 43, 40, 0], ["banc", 43, 47, 2], ["banc", 40, 43, 3], ["banc", 47, 43, 1], ["mare", 47, 48, 0]]
   + V("fete_parasol", [(41, 41), (46, 41), (41, 46), (46, 46)]) + V("arbre", [(37, 41), (37, 46), (50, 37), (50, 46), (39, 50), (43, 50)]) + V("buisson", [(42, 37), (43, 37), (44, 37), (45, 37), (41, 50), (45, 50)])),
 "it": dict(arbre="arbre", parc=[["fontaine", 43, 43, 0], ["mare", 38, 46, 0], ["mare", 38, 48, 0], ["mare", 40, 48, 0], ["etal", 48, 38, 0], ["borne", 50, 41, 1], ["banc", 43, 41, 0], ["banc", 43, 46, 2], ["banc", 41, 43, 3], ["banc", 46, 43, 1], ["table", 39, 40, 0], ["chaise", 38, 40, 3], ["chaise", 40, 40, 1]]
   + V("plante", [(41, 41), (46, 41), (41, 46), (46, 46), (48, 40)]) + V("arbre", [(37, 37), (41, 37), (45, 37), (50, 46), (47, 49), (50, 50), (37, 43)])),
 "ar": dict(arbre="palmier", parc=[["fontaine", 43, 43, 0], ["etal", 40, 38, 0], ["borne", 50, 41, 1], ["banc", 43, 40, 0], ["banc", 43, 47, 2], ["banc", 40, 43, 3], ["banc", 47, 43, 1]]
   + V("bassin", [(42, 42), (45, 42), (42, 45), (45, 45)]) + V("fete_lanterne", [(41, 41), (46, 41), (41, 46), (46, 46)]) + V("palmier", [(37, 37), (45, 38), (50, 38), (37, 42), (37, 46), (39, 49), (44, 50), (50, 45), (48, 49)])),
 "ja": dict(arbre="arbre", parc=[["fontaine", 45, 40, 0], ["mare", 39, 43, 0], ["mare", 39, 45, 0], ["mare", 41, 45, 0], ["etal", 48, 38, 0], ["borne", 50, 41, 1], ["banc", 41, 42, 0], ["banc", 45, 43, 2], ["banc", 38, 47, 2], ["paravent", 46, 48, 0]]
   + V("fete_lanterne", [(41, 44), (43, 47), (48, 43)]) + V("arbre", [(37, 37), (40, 38), (43, 37), (37, 41), (37, 49), (41, 49), (44, 50), (50, 44), (50, 48), (47, 45)])),
}

def tailles(c, o):
    w, h = c["FURNITURE"][o[0]]["size"]
    return (h, w) if o[3] % 2 else (w, h)

def cases(c, o):
    w, h = tailles(c, o)
    return [(o[1] + i, o[2] + j) for i in range(w) for j in range(h)]

def controle(c, id, r):
    pris, (w, h) = {}, r["size"]
    danse = set()
    if r.get("dance"):
        x, y, a, b = r["dance"]; danse = {(x + i, y + j) for i in range(a) for j in range(b)}
    for o in r["objects"]:
        plat = c["FURNITURE"][o[0]].get("flat")
        for k in cases(c, o):
            assert 0 <= k[0] < w and 0 <= k[1] < h, (id, o, "dehors")
            assert k not in danse, (id, o, "sur la piste")
            if plat: continue
            assert k not in pris, (id, o, "sur", pris.get(k))
            pris[k] = o
    s = tuple(r["spawn"]); assert s not in pris, (id, "arrivée occupée", pris.get(s))
    vu, file = {s}, [s]
    while file:
        x, y = file.pop()
        for k in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
            if 0 <= k[0] < w and 0 <= k[1] < h and k not in vu and k not in pris: vu.add(k); file.append(k)
    for o in r["objects"]:
        d = c["FURNITURE"][o[0]]
        if d.get("use") or d.get("seat") or o[0] in ("etal", "borne", "panneau", "arche", "culture", "fontaine", "jukebox"):
            assert any((x + i, y + j) in vu for x, y in cases(c, o) for i, j in ((1, 0), (-1, 0), (0, 1), (0, -1))), (id, o, "hors d'atteinte")
    return sorted((x, y) for x in range(w) for y in range(h) if (x, y) not in pris and (x, y) not in vu)

def main():
    c = json.load(open(F, encoding="utf8"))
    base = {k: v for k, v in c["ROOMS"].items() if ":" not in k}
    rooms, faux = dict(base), []
    for l, m in MONDES.items():
        for i, k in enumerate(("plaza", "city", "cafe", "garden")):
            r = copy.deepcopy(base[k])
            r.update(name=m["noms"][i], base=k, lang=l)
            if k == "plaza": r["about"] = m["place"]
            t = ALLURE[l]
            if k == "cafe": r["wall"], r["sky"], r["tints"] = m["mur"], t["fond"], {"wall": t["cafe"]}
            else:
                r["sky"] = m["ciel"]
                r["tints"] = {"leaf": m.get("jardin", m["feuille"]) if k == "garden" else m["feuille"], "grass": m["herbe"], "stone": t["pave"], **({"wall": t["facade"]} if k == "city" else {})}
            if k == "city":
                p = PARC[l]
                garde = [o for o in r["objects"] if not (37 <= o[1] <= 50 and 37 <= o[2] <= 50)]
                r["objects"] = [[p["arbre"], *o[1:]] if o[0] == "arbre" else o for o in garde] + p["parc"] + [[o, 36, y, 0] for o, y in zip(t["bord"], (18, 24, 27))]
            else: r["objects"] = m[k]
            try: perdu = controle(c, f"{l}:{k}", r)
            except AssertionError as e: faux.append(e); continue
            r["objects"] += [["buisson", x, y, 0] for x, y in perdu]  # un coin fermé se remplit : aucun objet à ramasser n'y tombe
            rooms[f"{l}:{k}"] = r
    if faux: raise SystemExit("\n".join(str(e) for e in faux))
    c["ROOMS"] = rooms
    c["WORLDS"] = ["fr", *MONDES]
    open(F, "w", encoding="utf8", newline="\n").write(json.dumps(c, ensure_ascii=False, indent=1))
    print(len(rooms), "lieux")

if __name__ == "__main__": main()
