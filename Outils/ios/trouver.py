"""Choisit quoi compiler pour iOS. Utilisé par .github/workflows/ios-ipa.yml.

trouver.py source auto|depot|unity   projet Xcode du dépôt, ou export de Unity
trouver.py projet <dossier>          projet et scheme de l'application iOS
"""
import json, os, pathlib, subprocess, sys

ICI = pathlib.Path(__file__).parent
IGNORES = {'Builds', 'Pods', 'Carthage', '.build', '.git', 'DerivedData', 'node_modules', 'Library', 'SourcePackages'}


def stop(texte):
    print('::error::' + texte.replace('\n', ' '), file=sys.stderr)
    sys.exit(1)


def projets(racine):
    """Espaces de travail d'abord, puis projets, du plus proche au plus profond."""
    trouves = []
    for dossier, noms, _ in os.walk(racine):
        for n in list(noms):
            p = pathlib.Path(dossier, n)
            if n in IGNORES:
                noms.remove(n)
            elif p.suffix in ('.xcodeproj', '.xcworkspace'):
                noms.remove(n)
                trouves.append(p)
    return sorted(trouves, key=lambda p: (p.suffix != '.xcworkspace', len(p.parts), str(p)))


def drapeau(p):
    return '-workspace' if p.suffix == '.xcworkspace' else '-project'


def xcode(*args):
    r = subprocess.run(['xcodebuild', *args], capture_output=True, text=True, timeout=300)
    debut = min((i for i in (r.stdout.find('{'), r.stdout.find('[')) if i >= 0), default=-1)
    if r.returncode or debut < 0:
        print(r.stderr[-2000:], file=sys.stderr)
        return None
    return json.loads(r.stdout[debut:])


def application(p, scheme):
    """Vrai si ce scheme produit une application pour iPhone ou iPad."""
    r = xcode(drapeau(p), str(p), '-scheme', scheme, '-configuration', 'Release', '-destination', 'generic/platform=iOS', '-showBuildSettings', '-json')
    for cible in r or []:
        s = cible.get('buildSettings', {})
        if s.get('PRODUCT_TYPE') == 'com.apple.product-type.application' and 'iphoneos' in s.get('SUPPORTED_PLATFORMS', s.get('PLATFORM_NAME', '')):
            return True
    return False


def source(choix):
    if choix == 'auto':
        choix = 'depot' if projets('.') else 'unity'
    print('source=' + choix)
    if choix == 'depot':
        commit = subprocess.run(['git', 'rev-parse', 'HEAD'], capture_output=True, text=True, check=True).stdout.strip()
        print('racine=.\ncle=' + commit)
        return
    fiche = ICI / 'export.json'
    if not fiche.exists():
        stop('Aucun projet Xcode dans le dépôt et aucun export Unity. Lancez Outils/ios/envoyer.sh sur le PC.')
    f = json.loads(fiche.read_text(encoding='utf-8'))
    print(f"racine=projet-xcode\ncommit={f['commit']}\nempreinte={f['sha256']}\ncle={f['sha256'][:16]}")


def projet(racine):
    voulu, scheme = os.environ.get('PROJET', '').strip(), os.environ.get('SCHEME', '').strip()
    liste = [pathlib.Path(voulu)] if voulu else projets(racine)
    if not liste or voulu and not liste[0].exists():
        stop('Projet Xcode introuvable.')
    for p in liste:
        infos = xcode('-list', '-json', drapeau(p), str(p)) or {}
        noms = (infos.get('workspace') or infos.get('project') or {}).get('schemes', [])
        print(f'{p} : {noms}', file=sys.stderr)
        if scheme and scheme not in noms:
            continue
        # Le scheme qui porte le nom du projet passe en premier.
        for s in [scheme] if scheme else sorted(noms, key=lambda n: (n != p.stem, n)):
            if application(p, s):
                print(f'Retenu : {p}, scheme {s}', file=sys.stderr)
                print(f'drapeau={drapeau(p)}\nchemin={p}\nscheme={s}')
                return
    stop('Aucun scheme ne produit une application iOS.')


if __name__ == '__main__':
    {'source': source, 'projet': projet}[sys.argv[1]](sys.argv[2])
