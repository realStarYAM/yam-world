using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Yam
{
    /// Couches de collision.
    public static class Couche
    {
        public const int Solid = 8, Item = 9, Person = 10, Pickup = 11, Ground = 12, Flat = 13, Car = 14, Edge = 15;
        public static int Mask(params int[] l) { int m = 0; foreach (int i in l) m |= 1 << i; return m; }
    }

    /// Détruit avec l'objet ce qui n'a été fabriqué que pour lui.
    public class Propre : MonoBehaviour
    {
        Object[] _mine;
        public static void To(Component c, params Object[] mine) => c.gameObject.AddComponent<Propre>()._mine = mine;
        void OnDestroy() { if (_mine != null) foreach (var o in _mine) if (o != null) Destroy(o); }
    }

    /// Modèles exportés de la v0.5 et petites formes dessinées sur place.
    public static class Formes
    {
        public class Modele
        {
            public string Name;
            public Mesh Mesh;
            public string[] Ids;
            public Material[] Solid, See;
        }

        static readonly Dictionary<string, List<Modele>> Cache = new Dictionary<string, List<Modele>>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Cache.Clear();

        public static List<Modele> Load(string file, bool keep = true)
        {
            if (Cache.TryGetValue(file, out var l)) return l;
            if (Drawn(file)) return Cache[file] = MeublesYam.Make(file.Substring(8));
            var path = Path.Combine(Catalogue.Root, file + ".glb");
            for (int n = 1; ; n++)
            {
                var b = File.ReadAllBytes(path);
                try { l = Read(b); if (n > 1) Debug.Log($"YAM relecture réussie de {file} : {Hash128.Compute(b)}"); break; }
                catch (System.Exception e) when (n < 4)
                {
                    // Un décor illisible laisserait le monde vide : on relit le fichier.
                    Debug.LogWarning($"YAM relecture {n} de {file} : {b.Length} octets, {Hash128.Compute(b)}, {e.GetType().Name} {e.Message}");
                }
            }
            if (keep) Cache[file] = l;
            return l;
        }

        /// Vrai pour un meuble dessiné sur place : aucun fichier à lire.
        static bool Drawn(string file) => file.StartsWith("meubles/") && MeublesYam.Has(file.Substring(8));

        static List<Modele> Read(byte[] bytes)
        {
            var l = new List<Modele>();
            var g = Glb.Read(bytes);
            foreach (var n in g.List("nodes"))
            {
                if (!n.ContainsKey("mesh")) continue;
                l.Add(Make(n.S("name"), g.Cut(n.I("mesh"))));
            }
            return l;
        }

        static Modele Make(string name, Glb.Brut b)
        {
            var parts = b.Parts;
            var mesh = b.Make();
            mesh.name = name;
            mesh.UploadMeshData(true); // plus besoin de la copie en mémoire
            var m = new Modele { Name = name, Mesh = mesh, Ids = new string[parts.Count], Solid = new Material[parts.Count], See = new Material[parts.Count] };
            for (int i = 0; i < parts.Count; i++)
            {
                m.Ids[i] = parts[i].Material;
                m.Solid[i] = Materiaux.Get(m.Ids[i]);
                m.See[i] = Materiaux.Get(m.Ids[i], true);
            }
            return m;
        }

        /// Lit des décors en arrière-plan, puis les construit par petites tranches : y entrer ne fait plus saccader le jeu.
        public static async Task Ahead(IEnumerable<string> files)
        {
            var jobs = files.Distinct().Where(f => !Cache.ContainsKey(f) && !Drawn(f)).Select(f => (f, job: Fetch(f, () =>
            {
                try
                {
                    var g = Glb.Open(Path.Combine(Catalogue.Root, f + ".glb"));
                    return g.List("nodes").Where(n => n.ContainsKey("mesh")).Select(n => (n.S("name"), g.Cut(n.I("mesh")))).ToList();
                }
                catch (System.Exception e) when (e is IOException || e is System.FormatException) { return null; } // Load relira et signalera l'erreur
            }))).ToList();
            var clock = new Tranche();
            foreach (var (f, job) in jobs)
            {
                var all = await job;
                if (all == null) continue;
                var l = new List<Modele>();
                foreach (var (name, b) in all) { l.Add(Make(name, b)); await clock.Next(); }
                if (Cache.ContainsKey(f)) foreach (var m in l) Object.Destroy(m.Mesh); else Cache[f] = l;
            }
        }

        static async Task<T> Fetch<T>(string file, System.Func<T> read)
        {
            var path = Path.Combine(Catalogue.Root, file + ".glb");
            // Sur le Web, un décor est indispensable : la demande est répétée jusqu'à ce qu'il arrive.
            for (int n = 0; !await Fichiers.Need(path); n++)
            {
                if (n == 0) Partie.Say("Connexion lente ou coupée. Le lieu arrive dès que possible.");
                await Awaitable.WaitForSecondsAsync(3);
            }
            var got = await Fond.Run(read);
            Fichiers.Done(path);
            return got;
        }

        /// Oublie les salles que l'on a quittées (téléphones et tablettes).
        public static void Leave(ICollection<string> keep)
        {
            foreach (var k in Cache.Keys.Where(k => k.StartsWith("salles/") && !keep.Contains(k)).ToList())
            {
                foreach (var m in Cache[k]) Object.Destroy(m.Mesh);
                Cache.Remove(k);
            }
        }

        public static MeshRenderer Show(Transform parent, Modele m, bool shadow = true) => Show(parent, m.Name, m.Mesh, shadow, m.Solid);

        public static MeshRenderer Show(Transform parent, string name, Mesh mesh, bool shadow, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        /// Boule aplatie ou non, colorée.
        public static MeshRenderer Ball(Transform parent, Vector3 radii, string mat, Color col)
        {
            const int rings = 10, sides = 16;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            for (int i = 0; i <= rings; i++)
                for (int k = 0; k <= sides; k++)
                {
                    float a = i * Mathf.PI / rings, b = k * 2 * Mathf.PI / sides;
                    var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                    v.Add(Vector3.Scale(d, radii));
                    n.Add(new Vector3(d.x / radii.x, d.y / radii.y, d.z / radii.z).normalized);
                    c.Add(col);
                    if (i == rings || k == sides) continue;
                    int q = i * (sides + 1) + k;
                    t.AddRange(new[] { q, q + 1, q + sides + 1, q + 1, q + sides + 2, q + sides + 1 });
                }
            var m = new Mesh { name = "Boule" };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            var r = Show(parent, "Boule", m, true, Materiaux.Get(mat));
            Propre.To(r, m);
            return r;
        }

        /// Anneau plat au sol.
        public static Mesh Ring(float radius, float thick)
        {
            const int sides = 48;
            var v = new Vector3[sides * 2];
            var t = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2 * Mathf.PI / sides;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = d * (radius - thick);
                v[i * 2 + 1] = d * (radius + thick);
                int q = i * 2, w = (i + 1) % sides * 2;
                new[] { q, q + 1, w, q + 1, w + 1, w }.CopyTo(t, i * 6);
            }
            var m = new Mesh { name = "Anneau", vertices = v, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        public static BoxCollider Box(Transform parent, int layer, Vector3 center, Vector3 size)
        {
            var go = new GameObject("Collision") { layer = layer };
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
            return b;
        }
    }
}
