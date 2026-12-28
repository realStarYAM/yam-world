"""Archive tar de l'export Xcode sur la sortie standard.

Rend les droits d'exécution perdus sous Windows et efface les informations personnelles de la copie :
nom d'utilisateur du PC, organisation et projet Unity Cloud, équipe Apple.
Les remplacements gardent la même longueur : les fichiers binaires restent lisibles.
"""
import getpass, io, os, re, sys, tarfile

racine = sys.argv[1]
MACHO = {b'\xcf\xfa\xed\xfe', b'\xce\xfa\xed\xfe', b'\xca\xfe\xba\xbe', b'\xca\xfe\xba\xbf'}


def reglage(cle):
    texte = open('ProjectSettings/ProjectSettings.asset', encoding='utf-8').read()
    m = re.search(r'^\s*' + cle + r': (\S+)$', texte, re.M)
    return m.group(1).encode() if m else b''


utilisateur = getpass.getuser().encode()
secrets = [v for v in (reglage('organizationId'), reglage('cloudProjectId'), reglage('appleDeveloperTeamID')) if v]
chemin = re.compile(rb'(Users[\\/]{1,4})' + re.escape(utilisateur), re.I)


def neutre(v):
    return re.sub(rb'[0-9A-Za-z]', b'0', v)


def nettoyer(b):
    b = chemin.sub(lambda m: m.group(1) + b'x' * len(utilisateur), b)
    for v in secrets:
        b = b.replace(v, neutre(v))
    return b


with tarfile.open(fileobj=sys.stdout.buffer, mode='w|') as t:
    for dossier, noms, fichiers in os.walk(racine):
        noms.sort()
        for f in sorted(fichiers):
            p = os.path.join(dossier, f)
            nom = os.path.relpath(p, racine).replace(os.sep, '/')
            if nom == 'usymtool' or '/deploy_x86_64/' in nom:
                continue  # outils pour Mac Intel, inutiles sur GitHub
            i = t.gettarinfo(p, nom)
            i.uid = i.gid = 0
            i.uname = i.gname = ''
            with open(p, 'rb') as o:
                b = o.read()
            i.mode = 0o755 if b[:4] in MACHO or b[:2] == b'#!' else 0o644
            propre = nettoyer(b)
            if len(propre) != len(b) or chemin.search(propre) and b'x' * len(utilisateur) != utilisateur or any(v in propre for v in secrets):
                sys.exit('Information personnelle restante dans ' + nom)
            t.addfile(i, io.BytesIO(propre))
