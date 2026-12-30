using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace Yam
{
    /// Petits fichiers JSON et dossiers de l'appareil, écrits sans jamais laisser de fichier à moitié fait.
    public static class Dossier
    {
        public static Obj Read(string path)
        {
            try { return File.Exists(path) ? Json.Parse(File.ReadAllText(path)) as Obj : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        public static bool Write(string path, Obj d)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path + ".tmp", Json.Write(d));
                Swap(path);
                Navigateur.Keep();
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        /// Met en place le fichier écrit à côté, d'un seul geste. `spare` garde l'ancien en copie de secours.
        public static void Swap(string path, string spare = null)
        {
            if (!File.Exists(path)) { File.Move(path + ".tmp", path); return; }
            if (!Fond.Web) { File.Replace(path + ".tmp", path, spare); return; }
            // Dans un navigateur, le dossier entier est enregistré ensuite en une fois.
            if (spare != null) File.Copy(path, spare, true);
            File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        public static string NewId() => $"{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}_{UnityEngine.Random.Range(0, 65536):x4}";
        public static string Left(string s, int n) => s.Length > n ? s.Substring(0, n) : s;
        public static bool Plain(string name) => name != "" && name == Path.GetFileName(name) && !name.Contains("..") && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

        public static void Wipe(string dir)
        {
            try { if (Directory.Exists(dir)) { Directory.Delete(dir, true); Navigateur.Keep(); } }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning(e.Message); }
        }
    }

    /// Penderie de l'appareil : retouches des avatars importés, vêtements et accessoires importés, images personnelles.
    /// Rien n'est envoyé sur le réseau : les autres joueurs voient la tenue YAM. Mêmes fiches que la v0.5.
    public static class Penderie
    {
        const long MaxGear = 30L * 1024 * 1024;
        public static readonly Dictionary<string, string> Bones = new Dictionary<string, string> { ["Tête"] = "Head", ["Dos"] = "Chest", ["Taille"] = "Hips", ["Main droite"] = "RightHand", ["Main gauche"] = "LeftHand" };
        public static readonly Dictionary<string, string> SlotNames = new Dictionary<string, string> { ["top"] = "Haut", ["bottom"] = "Bas", ["shoes"] = "Chaussures", ["jacket"] = "Veste", ["hair"] = "Cheveux", ["neck"] = "Cou" };
        /// Rôle d'une surface importée -> emplacement de la garde-robe.
        static readonly Dictionary<string, string> SlotOf = new Dictionary<string, string> { ["top"] = "top", ["dress"] = "top", ["bottom"] = "bottom", ["shoes"] = "shoes", ["jacket"] = "jacket", ["hair"] = "hair" };
        public static readonly Dictionary<string, string> RoleNames = new Dictionary<string, string> { ["top"] = "Haut", ["bottom"] = "Bas", ["dress"] = "Robe ou combinaison", ["shoes"] = "Chaussures", ["jacket"] = "Veste", ["hair"] = "Cheveux", ["accessory"] = "Accessoire", ["skin"] = "Peau", ["face"] = "Visage", ["eye"] = "Yeux", ["other"] = "Autre" };

        public class Objet { public List<(Mesh mesh, Material[] mats)> Parts = new List<(Mesh, Material[])>(); public Pos Center; }

        static readonly Dictionary<string, Obj> Cards = new Dictionary<string, Obj>();
        static readonly Dictionary<string, Objet> Things = new Dictionary<string, Objet>();
        static readonly Dictionary<(string, int), float> Clear = new Dictionary<(string, int), float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Cards.Clear(); Things.Clear(); Clear.Clear(); }

        static string Root => Path.Combine(Reglages.Folder, "fashion");

        // --- Retouches ----------------------------------------------------------------------------

        /// Nom de la fiche d'un avatar : dossier de la bibliothèque, ou nom du fichier. "" : l'avatar du jeu.
        static string StyleFile(string path)
        {
            var id = path == "" ? "yam" : path.StartsWith(Bibliotheque.Root) ? Path.GetFileName(Path.GetDirectoryName(path)) : "x_" + Path.GetFileNameWithoutExtension(path);
            return Path.Combine(Root, "retouches", string.Concat(id.Split(Path.GetInvalidFileNameChars())) + ".json");
        }

        public static Obj Empty() => new Obj { ["look"] = new Obj(), ["paint"] = new Obj(), ["gear"] = new List<object>(), ["author"] = false, ["editor"] = EditeurAvatar.EmptyEditor() };
        static bool Bare(Obj style) => style == null || style.O("look").Count == 0 && style.O("paint").Count == 0 && style.L("gear").Count == 0;

        public static Obj LoadStyle(string path)
        {
            if (VroidHub.Is(path)) return Empty(); // porté tel que son auteur l'a créé
            var raw = Dossier.Read(StyleFile(path)) ?? new Obj();
            var o = Empty();
            o["author"] = raw.B("author");
            o["editor"] = EditeurAvatar.CleanEditor(raw.O("editor"));
            var by = Catalogue.DefaultLook();
            foreach (var e in raw.O("look") ?? new Obj())
            {
                if (!by.TryGetValue(e.Key, out var d)) continue;
                if (d is string && e.Value is string s && (Catalogue.Wear.O(s)?.S("slot") == e.Key || Piece(s) != null)) o.O("look")[e.Key] = s;
                else if (Obj.IsNum(d) && Obj.IsNum(e.Value) && Obj.Int(e.Value) >= 0 && Obj.Int(e.Value) < Catalogue.ColorKeys.I(e.Key)) o.O("look")[e.Key] = Obj.Int(e.Value);
            }
            foreach (var e in raw.O("paint") ?? new Obj()) if (e.Value is Obj p) o.O("paint")[e.Key] = CleanPaint(p);
            foreach (var g in (raw.L("gear") ?? new List<object>()).OfType<Obj>()) if (Piece(g.S("id")) != null && o.L("gear").Count < 8) o.L("gear").Add(CleanGear(g));
            return o;
        }

        static Obj CleanPaint(Obj p)
        {
            var o = new Obj();
            foreach (var (k, table) in new[] { ("finish", "FINISHES"), ("color", "CLOTH_COLORS"), ("color2", "CLOTH_COLORS"), ("motif", "MOTIFS") })
                if (p.ContainsKey(k) && Obj.IsNum(p[k])) o[k] = Mathf.Clamp(p.I(k), 0, Catalogue.Data.L(table).Count - 1);
            if (!Dossier.Plain(p.S("picture"))) return o;
            o["picture"] = p.S("picture");
            o["size"] = (double)Mathf.Clamp((float)p.F("size", 4), 1, 12);
            return o;
        }

        public static Obj CleanGear(Obj g)
        {
            var o = new Obj { ["id"] = g.S("id"), ["bone"] = Bones.ContainsValue(g.S("bone")) ? g.S("bone") : "Head" };
            foreach (var k in new[] { "x", "y", "z" }) o[k] = (double)Mathf.Clamp((float)g.F(k), -0.6f, 0.6f);
            o["s"] = (double)Mathf.Clamp((float)g.F("s", 1), 0.1f, 5);
            foreach (var k in new[] { "ry", "rx" }) o[k] = (double)(Mathf.Repeat((float)g.F(k) + 180, 360) - 180);
            return o;
        }

        public static bool SaveStyle(string path, Obj style) => VroidHub.Is(path) || Dossier.Write(StyleFile(path), style);

        /// Tenue réellement affichée. Un avatar importé part sans rien : seules les pièces choisies s'ajoutent.
        public static Obj Mix(Obj look, Obj style, bool imported)
        {
            var o = imported ? Catalogue.DefaultLook() : look.Copy();
            if (imported) foreach (var slot in Catalogue.Slots) if (slot != "base") o[slot] = "";
            foreach (var e in style?.O("look") ?? new Obj()) o[e.Key] = e.Value;
            if (imported)
                foreach (var k in look.Keys)
                    if (k == "chair" || k == "aid" || k == "ear" || k.StartsWith("chair_")) o[k] = look[k];
            return o;
        }

        public static bool IsBare(Obj style, Obj shown, List<Voulu> wanted) => Bare(style) || wanted.Count == 0 && style.L("gear").Count == 0 && shown.S("head") + shown.S("face") + shown.S("back") == "";

        // --- Ce qu'un avatar accepte ----------------------------------------------------------------

        public class Examen { public bool Locked, Merged; public List<string> Slots = new List<string>(); }

        public static Examen Survey(Modele m, Obj style)
        {
            var roles = new HashSet<string>(m.Surfs.Select(s => s.Role));
            var o = new Examen { Locked = m.Data.Locked && !(style?.B("author") ?? false), Merged = !new[] { "top", "dress", "bottom", "jacket" }.Any(roles.Contains) };
            if (o.Locked) return o;
            foreach (var r in new[] { "hair", "shoes" }) if (roles.Contains(r)) o.Slots.Add(r);
            if (roles.Contains("top") || roles.Contains("dress")) o.Slots.AddRange(new[] { "top", "jacket", "neck" });
            if (roles.Contains("bottom") || roles.Contains("dress")) o.Slots.Add("bottom");
            o.Slots.AddRange(new[] { "head", "face", "back" });
            return o;
        }

        /// Rôles d'origine à masquer quand des pièces les remplacent.
        public static List<string> Replaced(Obj look)
        {
            var o = new List<string>();
            if (look.S("top") != "") o.AddRange(new[] { "top", "dress", "jacket" });
            if (look.S("bottom") != "" || Tenues.Piece(look.S("top")).B("full")) o.Add("bottom");
            if (look.S("shoes") != "") o.Add("shoes");
            if (look.S("hair") != "") o.Add("hair");
            return o;
        }

        /// Une robe retirée laisse un haut et un bas à trouver : on complète pour que l'avatar reste habillé.
        public static void Complete(Obj look, Modele m)
        {
            if (!m.Surfs.Any(s => s.Role == "dress")) return;
            if (look.S("bottom") != "" && look.S("top") == "") Catalogue.PutOn(look, "top", "top_tee");
            if (look.S("top") != "" && look.S("bottom") == "" && !m.Surfs.Any(s => s.Role == "bottom") && !Tenues.Piece(look.S("top")).B("full")) Catalogue.PutOn(look, "bottom", "bottom_jean");
        }

        // --- Vêtements et accessoires importés --------------------------------------------------------

        static string PiecesDir => Path.Combine(Root, "pieces");
        static string FolderOf(string id) => id.Substring(2).Split('#')[0];

        /// Fiche d'une pièce importée, "p:<dossier>#<rang>". Null si elle n'existe pas ou plus.
        public static Obj Piece(string id)
        {
            if (!id.StartsWith("p:")) return null;
            if (Cards.TryGetValue(id, out var got)) return got;
            var name = FolderOf(id);
            if (!Dossier.Plain(name)) return null;
            var dir = Path.Combine(PiecesDir, name);
            var raw = Dossier.Read(Path.Combine(dir, "fiche.json"));
            var file = Path.Combine(dir, Path.GetFileName(raw?.S("file") ?? ""));
            var p = File.Exists(file) ? raw.L("pieces")?.OfType<Obj>().FirstOrDefault(x => x.S("id") == id) : null;
            return Cards[id] = p == null ? null : new Obj { ["id"] = id, ["name"] = Dossier.Left(p.S("name", "Pièce"), 40), ["slot"] = p.S("slot", "gear"), ["file"] = file, ["parts"] = (p.L("parts") ?? new List<object>()).Select(x => (object)(x + "")).ToList(), ["uv"] = 5, ["exact"] = true, ["full"] = p.B("full") };
        }

        public static List<Obj> Pieces()
        {
            if (!Directory.Exists(PiecesDir)) return new List<Obj>();
            return Directory.GetDirectories(PiecesDir).SelectMany(d => Dossier.Read(Path.Combine(d, "fiche.json"))?.L("pieces") ?? new List<object>()).OfType<Obj>().Select(p => Piece(p.S("id"))).Where(p => p != null).ToList();
        }

        public static void Remove(string id)
        {
            if (Piece(id) == null) return;
            Dossier.Wipe(Path.Combine(PiecesDir, FolderOf(id)));
            Cards.Clear();
            Things.Remove(FolderOf(id));
        }

        public class Ajout { public string Error = ""; public bool Locked; public List<Obj> Pieces = new List<Obj>(); }
        static Ajout Bad(string text, bool locked = false) => new Ajout { Error = text, Locked = locked };

        /// Copie un modèle dans la penderie et décrit ses pièces.
        static Ajout Add(string path, List<Obj> list)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".gltf") return Bad("Choisissez un fichier VRM ou GLB : un glTF séparé en plusieurs fichiers ne convient pas ici.");
            string name = Dossier.NewId(), dir = Path.Combine(PiecesDir, name);
            for (int i = 0; i < list.Count; i++) list[i]["id"] = $"p:{name}#{i}";
            try
            {
                Directory.CreateDirectory(dir);
                File.Copy(path, Path.Combine(dir, "modele" + ext));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Dossier.Wipe(dir); return Bad("La copie a échoué. Vérifiez l'espace disque."); }
            if (!Dossier.Write(Path.Combine(dir, "fiche.json"), new Obj { ["file"] = "modele" + ext, ["source"] = Path.GetFileName(path), ["pieces"] = list.Cast<object>().ToList() })) { Dossier.Wipe(dir); return Bad("La copie a échoué. Vérifiez l'espace disque."); }
            Cards.Clear();
            return new Ajout { Pieces = list };
        }

        /// Vêtements d'un modèle humanoïde : une pièce par emplacement reconnu. Essayés sur un mannequin avant d'être gardés.
        public static async Task<Ajout> ImportClothes(string path, bool byAuthor = false)
        {
            var m = await Modele.Load(path);
            if (m.Error != "") return m.Error.Contains("squelette") ? ImportGear(path) : Bad(m.Error);
            if (m.Data.Locked && !byAuthor) return Bad("L'auteur de ce modèle interdit les modifications : ses vêtements ne peuvent pas être séparés.", true);
            if (Tailleur.Frame(m).Error != "") return Bad("Squelette non humanoïde : ces vêtements ne peuvent pas suivre un avatar.");
            var by = new Dictionary<string, Obj>();
            var title = Dossier.Left(Path.GetFileNameWithoutExtension(path), 24);
            foreach (var s in m.Surfs)
            {
                if (s.Material == "" || !SlotOf.TryGetValue(s.Role, out var slot)) continue;
                bool dress = s.Role == "dress";
                var id = dress ? "robe" : slot;
                if (!by.TryGetValue(id, out var p)) by[id] = p = new Obj { ["slot"] = slot, ["parts"] = new List<object>(), ["full"] = dress, ["name"] = $"{(dress ? "Robe" : SlotNames[slot])}, {title}" };
                if (!p.L("parts").Contains(s.Material)) p.L("parts").Add(s.Material);
            }
            if (by.Count == 0) return Bad("Aucun vêtement séparé trouvé : ils sont fusionnés avec le corps. Vous pouvez porter cet avatar en entier.");
            var kept = new List<Obj>();
            foreach (var p in by.Values) if (await Covers(path, p)) kept.Add(p);
            return kept.Count == 0 ? Bad("Ces vêtements ne couvrent pas assez le corps pour être portés seuls.") : Add(path, kept);
        }

        /// Le mannequin reste-t-il habillé avec cette pièce ?
        static async Task<bool> Covers(string path, Obj p)
        {
            var look = Catalogue.DefaultLook().With("top", "top_tee"); // un haut court ne cache pas un bas trop petit
            var list = Tenues.Pieces(look).Where(w => w.Slot != p.S("slot") && !(p.B("full") && w.Slot == "bottom")).ToList();
            list.Add(new Voulu { Id = "essai", Slot = p.S("slot"), File = path, Parts = p.L("parts").Cast<string>().ToList(), Exact = true });
            var got = await Tailleur.Make(Tenues.BaseFile(look), list);
            Tailleur.Forget(Tenues.BaseFile(look), list);
            return got.Error == "" && Decent(got);
        }

        public static bool Decent(Tenue t) => t.BareChest < 0.25f && t.BareHips < 0.1f;

        /// Les pièces choisies remplacent-elles vraiment celles qui sont retirées ? Sinon le modèle garderait des trous.
        public static bool StaysDressed(Tenue t, ICollection<string> gone) => t.Hole < 0.12f && (!gone.Contains("top") || t.BareChest < 0.25f) && (!gone.Contains("bottom") || t.BareHips < 0.1f);

        /// Accessoire rigide (chapeau, sac, bijou, objet) : accroché à un os et réglable.
        public static Ajout ImportGear(string path)
        {
            if (!File.Exists(path)) return Bad("Fichier introuvable.");
            if (new FileInfo(path).Length > MaxGear) return Bad("Accessoire trop lourd (30 Mo maximum).");
            if (Path.GetExtension(path).ToLowerInvariant() != ".gltf" && ReadThing(path) == null) return Bad("Ce modèle ne peut pas être lu.");
            return Add(path, new List<Obj> { new Obj { ["slot"] = "gear", ["parts"] = new List<object>(), ["name"] = Dossier.Left(Path.GetFileNameWithoutExtension(path), 32) } });
        }

        /// Accessoire prêt à accrocher, centré et ramené à une taille de 1.
        public static Objet Rigid(string id)
        {
            var p = Piece(id);
            if (p == null) return null;
            var name = FolderOf(id);
            return Things.TryGetValue(name, out var o) ? o : Things[name] = ReadThing(p.S("file"));
        }

        static Objet ReadThing(string path)
        {
            try
            {
                var m = Modele.ReadProp(path);
                if (m == null) return null;
                var o = new Objet();
                foreach (var s in m.Surfs)
                {
                    var a = m.Points(s);
                    o.Parts.Add((Modele.Construire(s.MeshName, a.V, a.N, a.UV, null, a.I, new int[a.V.Length * 4], a.W), new[] { m.Material(s.Mat) }));
                    // Un objet n'a pas d'os : le maillage reste simple.
                    o.Parts[o.Parts.Count - 1].mesh.boneWeights = null;
                    o.Parts[o.Parts.Count - 1].mesh.RecalculateBounds();
                }
                var size = m.Box.Size;
                float k = 1 / Mathf.Max(size.x, size.y, size.z, 0.0001f);
                o.Center = new Pos(-m.Box.Center * k, Quaternion.identity, k);
                return o;
            }
            catch (Exception e) when (e is FormatException || e is IOException || e is IndexOutOfRangeException || e is ArgumentException || e is NullReferenceException) { return null; }
        }

        // --- Images personnelles -------------------------------------------------------------------------

        public static string ImagePath(string name) => Path.Combine(Root, "images", Path.GetFileName(name));

        /// Vérifie, réduit et range une image. Rend son nom, ou "".
        public static string AddImage(string path)
        {
            try
            {
                if (new FileInfo(path).Length > 40L * 1024 * 1024) return "";
                var t = new Texture2D(2, 2);
                if (!t.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(t); return ""; }
                float k = Mathf.Min(1, 1024f / Mathf.Max(t.width, t.height));
                int w = Mathf.Max(1, (int)(t.width * k)), h = Mathf.Max(1, (int)(t.height * k));
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                t.filterMode = FilterMode.Trilinear;
                Graphics.Blit(t, rt);
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var small = new Texture2D(w, h, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                var name = Dossier.NewId() + ".png";
                Directory.CreateDirectory(Path.GetDirectoryName(ImagePath(name)));
                File.WriteAllBytes(ImagePath(name), small.EncodeToPNG());
                Navigateur.Keep();
                UnityEngine.Object.Destroy(t);
                UnityEngine.Object.Destroy(small);
                return name;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return ""; }
        }

        /// Clarté moyenne d'une matière importée, lue à l'endroit des sommets : la teinture garde ainsi les plis.
        public static float Clarity(Modele m, Nappe s)
        {
            var key = (m.Path_, s.Id);
            if (Clear.TryGetValue(key, out float got)) return got;
            var img = m.Data.Materials.TryGetValue(s.Mat, out var t) && t.Textures.TryGetValue("_BaseTex", out int k) ? m.Picture(k) : null;
            if (img == null || !img.Known) return Clear[key] = 1;
            var sum = new Vector3();
            int n = 0;
            for (int i = 0; i < s.UV.Length; i += Mathf.Max(1, s.UV.Length / 500))
            {
                Color c = img.Get(s.UV[i].x, s.UV[i].y);
                if (c.a <= 0.5f) continue;
                sum += new Vector3(c.r, c.g, c.b);
                n++;
            }
            return Clear[key] = n > 0 ? Calc.Clear(new Color(sum.x / n, sum.y / n, sum.z / n)) : Tenues.ClothRef;
        }
    }

    /// Bibliothèque d'avatars de l'appareil. Chaque avatar a son dossier : le fichier, sa vignette et une fiche.
    /// Rien n'est envoyé sur le réseau.
    public static class Bibliotheque
    {
        public static string Root => Path.Combine(Reglages.Folder, "avatars");

        /// Nom affiché : celui choisi par la personne reste tel quel, celui du personnage du jeu est traduit.
        public static string Called(Fiche e) => e.Name == "Mon personnage YAM" ? e.Name : Langue.Brut(e.Name);

        public class Fiche { public string Id, Name, Kind = "", File_ = "", Source = "", Error = ""; public double Added; public Obj Look; public bool Demo, Known; }

        /// Les plus récentes d'abord.
        public static List<Fiche> Entries() => !Directory.Exists(Root) ? new List<Fiche>() : Directory.GetDirectories(Root).Select(d => Read(Path.GetFileName(d))).Where(e => e != null).OrderByDescending(e => e.Added).ToList();

        public static List<Fiche> Demos() => new[] { ("naya", "Naya", "VRM 1.0"), ("sol", "Sol", "VRM 0.x") }.Select(d => new Fiche { Id = "demo_" + d.Item1, Name = d.Item2, Kind = d.Item3, File_ = Path.Combine(Catalogue.Root, "avatars", d.Item1 + ".vrm"), Source = "Exemple YAMWORLD", Demo = true }).ToList();

        static Fiche Read(string id)
        {
            var e = Dossier.Read(Path.Combine(Root, id, "fiche.json"));
            if (e == null || e.S("name") == "") return null;
            var o = new Fiche { Id = id, Name = Dossier.Left(e.S("name"), 40), Kind = e.S("kind"), Source = e.S("source"), Added = e.F("added") };
            if (e.O("look") is Obj look)
            {
                o.Look = Catalogue.DefaultLook();
                foreach (var k in o.Look.Keys.ToList())
                    if (look.TryGetValue(k, out var v) && (v is string) == (o.Look[k] is string)) o.Look[k] = v is string ? v : Obj.Int(v);
                return o;
            }
            var file = Path.GetFileName(e.S("file"));
            o.File_ = Path.Combine(Root, id, file);
            return file != "" && File.Exists(o.File_) ? o : null;
        }

        static string Hash(string path)
        {
            using var s = File.OpenRead(path);
            using var h = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(h.ComputeHash(s));
        }

        /// Copie un modèle déjà vérifié dans la bibliothèque.
        public static Fiche Add(string path, string title, string kind)
        {
            string id = Dossier.NewId(), dir = Path.Combine(Root, id), ext = Path.GetExtension(path).ToLowerInvariant();
            try
            {
                long size = new FileInfo(path).Length;
                string hash = null;
                foreach (var e in Entries())
                    if (e.File_ != "" && new FileInfo(e.File_).Length == size && Hash(e.File_) == (hash ??= Hash(path))) { e.Known = true; return e; }
                Directory.CreateDirectory(dir);
                File.Copy(path, Path.Combine(dir, "modele" + ext));
                if (ext == ".gltf") Neighbours(path, dir);
                if (Dossier.Write(Path.Combine(dir, "fiche.json"), new Obj { ["name"] = Clean(title, Path.GetFileNameWithoutExtension(path)), ["kind"] = kind, ["file"] = "modele" + ext, ["source"] = Path.GetFileName(path), ["added"] = (double)DateTimeOffset.UtcNow.ToUnixTimeSeconds() })) return Read(id);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is ArgumentException) { Debug.LogWarning(e.Message); }
            Dossier.Wipe(dir);
            return new Fiche { Error = "La copie a échoué. Vérifiez l'espace disque." };
        }

        /// Un .gltf cite des fichiers voisins (géométrie, images). On ne copie que ceux de son propre dossier.
        public static void Neighbours(string path, string dir)
        {
            var json = Json.Parse(File.ReadAllText(path)) as Obj ?? throw new FormatException();
            foreach (var uri in new[] { "buffers", "images" }.SelectMany(g => json.L(g) ?? new List<object>()).OfType<Obj>().Select(o => Uri.UnescapeDataString(o.S("uri"))))
            {
                if (uri == "" || uri.StartsWith("data:")) continue;
                if (uri.Contains("..") || uri.Contains(":") || Path.IsPathRooted(uri)) throw new FormatException("Fichier lié hors du dossier.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, uri)));
                File.Copy(Path.Combine(Path.GetDirectoryName(path), uri), Path.Combine(dir, uri), true);
            }
        }

        /// Enregistre l'apparence actuelle du personnage YAM.
        public static Fiche AddLook(Obj look, string title)
        {
            var id = Dossier.NewId();
            return Dossier.Write(Path.Combine(Root, id, "fiche.json"), new Obj { ["name"] = Clean(title, "Ma tenue"), ["kind"] = "YAM", ["look"] = look, ["source"] = "Garde-robe", ["added"] = (double)DateTimeOffset.UtcNow.ToUnixTimeSeconds() }) ? Read(id) : null;
        }

        static string Clean(string title, string by)
        {
            var t = Dossier.Left(new string(title.Where(c => !char.IsControl(c)).ToArray()).Trim(), 40);
            return t != "" ? t : Dossier.Left(by, 40);
        }

        public static void Rename(Fiche e, string title)
        {
            var file = Path.Combine(Root, e.Id, "fiche.json");
            if (Dossier.Read(file) is Obj raw) Dossier.Write(file, raw.With("name", Clean(title, e.Name)));
        }

        public static void Remove(Fiche e) { if (!e.Demo && Dossier.Plain(e.Id) && Read(e.Id) != null) Dossier.Wipe(Path.Combine(Root, e.Id)); }
        public static string ThumbPath(Fiche e) => e.Demo ? Path.ChangeExtension(e.File_, ".png") : Path.Combine(Root, e.Id, "portrait.png");
        /// Avatar VRoid Hub : une simple référence. Rien n'est copié dans la bibliothèque.
        public static Fiche Hub(string path)
        {
            var m = VroidHub.Get(path);
            return new Fiche { Id = path, Name = m != null && m.Name != "" ? Dossier.Left(m.Name, 40) : "Avatar VRoid Hub", Kind = "VRoid Hub", File_ = path, Source = "VRoid Hub", Demo = true };
        }

        /// Fiche correspondant à un modèle porté.
        public static Fiche Find(string path) => Demos().Concat(Entries()).FirstOrDefault(e => e.File_ == path);
    }
}
