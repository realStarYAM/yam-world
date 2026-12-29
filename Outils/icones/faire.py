# Fabrique toutes les icônes à partir de yam-world.webp : python Outils/icones/faire.py (demande Pillow)
# L'icône précédente reste dans Outils/icones/ancienne.
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
ici = Path(__file__).parent; racine = ici.parent.parent
web, unity = racine / "web/page/icones", racine / "Assets/YAM/Icones"
src = Image.open(ici / "yam-world.webp").convert("RGB"); N = src.width
L = Image.LANCZOS

def marge(cote, part):
    """L'image entière, réduite à `part` du côté, sur son propre fond prolongé : rien d'utile n'est coupé par un masque rond."""
    n = round(cote * part); im = src.resize((n, n), L); o = (cote - n) // 2
    fond = Image.new("RGB", (cote, cote)); p = im.load(); f = fond.load()
    for y in range(cote):
        for x in range(cote): f[x, y] = p[min(max(x - o, 0), n - 1), min(max(y - o, 0), n - 1)]
    fond = fond.filter(ImageFilter.GaussianBlur(cote * .04))
    m = Image.new("L", (cote, cote)); b = round(n * .03)
    ImageDraw.Draw(m).rectangle([o + b, o + b, o + n - b, o + n - b], fill=255)
    fond.paste(im, (o, o), None); doux = m.filter(ImageFilter.GaussianBlur(b / 2))
    flou = fond.filter(ImageFilter.GaussianBlur(cote * .02))
    return Image.composite(fond, flou, doux)

Y = [(331, 716), (338, 709), (538, 709), (628, 848), (718, 709), (914, 709), (921, 716), (822, 897), (733, 972), (733, 1144), (725, 1153), (529, 1153), (521, 1144), (524, 974), (432, 897)]

def y_seul(cote, rond=.22):
    """Le Y violet, détouré, pour les très petites tailles."""
    k = 4; c = 640; ox, oy = 627 - c // 2, 931 - c // 2
    pts = Y
    m = Image.new("L", (c * k, c * k)); ImageDraw.Draw(m).polygon([((x - ox) * k, (y - oy) * k) for x, y in pts], fill=255)
    fond = Image.new("RGB", (c, c), (24, 8, 66))
    fond.paste(src.crop((ox, oy, ox + c, oy + c)), (0, 0), m.resize((c, c), L))
    r = Image.new("L", (c * 2, c * 2)); ImageDraw.Draw(r).rounded_rectangle([0, 0, c * 2 - 1, c * 2 - 1], c * 2 * rond, fill=255)
    if rond: fond.putalpha(r.resize((c, c), L))
    return fond.resize((cote, cote), L)

for n in (180, 192, 512): src.resize((n, n), L).save(web / f"icone-{n}.png", optimize=True)
marge(512, .78).save(web / "icone-masque-512.png", optimize=True)
src.resize((360, 360), L).save(web / "icone-page.webp", quality=88, method=6)
for n in (32, 48): y_seul(n).save(web / f"icone-{n}.png", optimize=True)

src.resize((1024, 1024), L).save(unity / "Icone.png", optimize=True)
y_seul(256, 0).save(unity / "IconePetite.png", optimize=True)
marge(432, .64).save(unity / "IconeAdaptative.png", optimize=True)
Image.new("RGB", (432, 432), src.getpixel((4, 4))).save(unity / "IconeFond.png", optimize=True)
# Icônes à thème d'Android 13 : une silhouette, colorée par le téléphone.
k = 4; e = .38; m = Image.new("L", (432 * k, 432 * k)); ImageDraw.Draw(m).polygon([((216 + (x - 627) * e) * k, (216 + (y - 931) * e) * k) for x, y in Y], fill=255)
mono = Image.new("RGBA", (432, 432), (255, 255, 255, 0)); mono.putalpha(m.resize((432, 432), L)); mono.save(unity / "IconeMono.png", optimize=True)
rond = marge(432, .86).convert("RGBA"); m = Image.new("L", (1728, 1728)); ImageDraw.Draw(m).ellipse([0, 0, 1727, 1727], fill=255)
rond.putalpha(m.resize((432, 432), L)); rond.save(unity / "IconeRonde.png", optimize=True)
