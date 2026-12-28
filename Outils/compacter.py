"""Allège les GLB de véhicules : normales et couleurs sur un octet, UV sur deux, sorte d'optique sur un.
python compacter.py <dossier exporté> <dossier de sortie>"""
import json, os, struct, sys
from concurrent.futures import ProcessPoolExecutor

F = {5120: 'b', 5121: 'B', 5122: 'h', 5123: 'H', 5125: 'I', 5126: 'f'}
W = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
FULL = {5121: 255.0, 5123: 65535.0}


def rows(j, b, i):
    a = j['accessors'][i]
    v = j['bufferViews'][a['bufferView']]
    s = struct.Struct('<%d%s' % (W[a['type']], F[a['componentType']]))
    at, step = v.get('byteOffset', 0) + a.get('byteOffset', 0), v.get('byteStride', s.size)
    n = a['count']
    d = list(s.iter_unpack(b[at:at + n * s.size])) if step == s.size else [s.unpack_from(b, at + k * step) for k in range(n)]
    if a.get('normalized'):
        k = 1 / FULL[a['componentType']]
        d = [tuple(x * k for x in r) for r in d]
    return d


def clip(x, lo, hi):
    return lo if x < lo else hi if x > hi else x


def shrink(src, dst):
    b = open(src, 'rb').read()
    n, = struct.unpack_from('<I', b, 12)
    j, b = json.loads(b[20:20 + n]), b[20 + n + 8:]
    views, accs, data = [], [], bytearray()

    def put(d, kind, comp, fmt, norm=False, target=34962, box=False):
        while len(data) % 4:
            data.append(0)
        s = struct.Struct(fmt)
        raw = b''.join(s.pack(*r) for r in d)
        v = {'buffer': 0, 'byteOffset': len(data), 'byteLength': len(raw), 'target': target}
        if target == 34962:
            v['byteStride'] = s.size
        views.append(v)
        data.extend(raw)
        a = {'bufferView': len(views) - 1, 'componentType': comp, 'count': len(d), 'type': kind}
        if norm:
            a['normalized'] = True
        if box:
            a['min'], a['max'] = [min(c) for c in zip(*d)], [max(c) for c in zip(*d)]
        accs.append(a)
        return len(accs) - 1

    for m in j['meshes']:
        for p in m['primitives']:
            at, o = p['attributes'], {}
            pos = rows(j, b, at['POSITION'])
            o['POSITION'] = put(pos, 'VEC3', 5126, '<3f', box=True)
            o['NORMAL'] = put([[clip(round(x * 127), -127, 127) for x in r] for r in rows(j, b, at['NORMAL'])], 'VEC3', 5120, '<3bx', True)
            o['COLOR_0'] = put([[clip(round(x * 255), 0, 255) for x in (*r, 1)[:4]] for r in rows(j, b, at['COLOR_0'])], 'VEC4', 5121, '<4B', True)
            if 'TEXCOORD_0' in at:
                o['TEXCOORD_0'] = put([[clip(round(x * 65535), 0, 65535) for x in r] for r in rows(j, b, at['TEXCOORD_0'])], 'VEC2', 5123, '<2H', True)
            if 'TEXCOORD_1' in at:
                o['TEXCOORD_1'] = put([[clip(round(x), 0, 255) for x in r] for r in rows(j, b, at['TEXCOORD_1'])], 'VEC2', 5121, '<2B2x')
            small = len(pos) < 65535
            p['indices'] = put(rows(j, b, p['indices']), 'SCALAR', 5123 if small else 5125, '<H' if small else '<I', target=34963)
            p['attributes'] = o
    while len(data) % 4:
        data.append(0)
    j.update(accessors=accs, bufferViews=views, buffers=[{'byteLength': len(data)}])
    j['extensionsUsed'] = j['extensionsRequired'] = ['KHR_mesh_quantization']
    t = json.dumps(j, separators=(',', ':')).encode()
    t += b' ' * (-len(t) % 4)
    with open(dst, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, 28 + len(t) + len(data)) + struct.pack('<II', len(t), 0x4E4F534A) + t + struct.pack('<II', len(data), 0x004E4942) + data)
    return '%s : %d -> %d Ko' % (os.path.basename(src), os.path.getsize(src) // 1024, os.path.getsize(dst) // 1024)


if __name__ == '__main__':
    src, dst = sys.argv[1:3]
    os.makedirs(dst, exist_ok=True)
    glb = [f for f in sorted(os.listdir(src)) if f.endswith('.glb')]
    for f in os.listdir(src):
        if f.endswith('.json'):
            open(os.path.join(dst, f), 'wb').write(open(os.path.join(src, f), 'rb').read())
    with ProcessPoolExecutor(6) as pool:
        for line in pool.map(shrink, [os.path.join(src, f) for f in glb], [os.path.join(dst, f) for f in glb]):
            print(line)
