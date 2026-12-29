using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace Yam.EditorTools
{
    /// Installe ou retire le SDK officiel de VRoid Hub, à partir du fichier ZIP fourni par pixiv.
    /// Ses conditions interdisent de le redistribuer : il n'est jamais dans le dépôt, ni dans les versions publiques du jeu.
    /// Avec le SDK, les versions construites vont dans Builds/Prive et contiennent les identifiants lus dans le dossier Prive.
    public static class SdkVroid
    {
        public const string Folder = "Assets/VRoidSDK", Embedded = Folder + "/Resources/vroid_credential.bytes";
        const string Define = "Assets/csc.rsp", Symbol = "-define:YAM_VROID";
        static readonly string[] Credentials = { "Prive/credential.json.bytes", "Prive/credential.json" };

        public static bool Installed => Directory.Exists(Folder);

#if YAM_VROID
        public const bool Active = true;
#else
        public const bool Active = false;
#endif

        /// Seulement les parties utiles. UniVRM (YAM World a son lecteur), les exemples, les gabarits Android et leur activité Java restent dehors.
        public static bool Wanted(string path) =>
            path.StartsWith(Folder + "/") && !path.Contains("..") && !path.Contains("\\") &&
            (path.StartsWith(Folder + "/Bin/") || path.StartsWith(Folder + "/Plugins/iOS/") || path.StartsWith(Folder + "/Plugins/Pixiv/") && !path.EndsWith("/ModelLoader.cs"));

        [MenuItem("YAM World/VRoid Hub/Installer le SDK (ZIP officiel)…")]
        static void Choose()
        {
            var zip = EditorUtility.OpenFilePanel("SDK VRoid Hub pour Unity", "", "zip");
            if (zip != "") Install(zip);
        }

        /// En ligne de commande : -sdk chemin.zip
        public static void Installer()
        {
            var args = Environment.GetCommandLineArgs();
            Install(args[Array.IndexOf(args, "-sdk") + 1]);
        }

        static void Install(string file)
        {
            int n = 0;
            using (var zip = ZipFile.OpenRead(file))
            {
                var pack = zip.Entries.FirstOrDefault(e => e.FullName.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase)) ?? throw new FormatException("Ce fichier ne contient pas le SDK pour Unity.");
                var parts = new Dictionary<string, byte[]>();
                using (var gz = new GZipStream(pack.Open(), CompressionMode.Decompress))
                    foreach (var (name, data) in Tar(gz)) parts[name.StartsWith("./") ? name.Substring(2) : name] = data;
                foreach (var p in parts.Where(p => p.Key.EndsWith("/pathname")).ToList())
                {
                    var path = Encoding.UTF8.GetString(p.Value).Split('\n')[0].Trim();
                    var id = p.Key.Substring(0, p.Key.Length - "pathname".Length);
                    if (!Wanted(path) || !parts.TryGetValue(id + "asset", out var asset)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, asset);
                    if (parts.TryGetValue(id + "asset.meta", out var meta)) File.WriteAllBytes(path + ".meta", meta);
                    n++;
                }
            }
            if (n == 0) throw new FormatException("SDK VRoid Hub introuvable dans ce fichier.");
            File.WriteAllText(Define, Symbol + "\n");
            Debug.Log($"YAM VRoid Hub : SDK installé, {n} fichiers. Il reste hors du dépôt Git.");
            AssetDatabase.Refresh();
        }

        [MenuItem("YAM World/VRoid Hub/Retirer le SDK")]
        public static void Retirer()
        {
            AssetDatabase.DeleteAsset(Folder);
            if (File.Exists(Define) && File.ReadAllText(Define).Trim() == Symbol) AssetDatabase.DeleteAsset(Define);
            Debug.Log("YAM VRoid Hub : SDK retiré.");
            AssetDatabase.Refresh();
        }

        static IEnumerable<(string, byte[])> Tar(Stream s)
        {
            var head = new byte[512];
            string longName = null;
            while (Fill(s, head) && head[0] != 0)
            {
                string Text(int at, int n) => Encoding.UTF8.GetString(head, at, n).Split('\0')[0].Trim();
                var name = longName ?? (Text(345, 155) is string pre && pre != "" && Text(257, 5) == "ustar" ? pre + "/" : "") + Text(0, 100);
                longName = null;
                var octal = Text(124, 12);
                int size = octal == "" ? 0 : Convert.ToInt32(octal, 8);
                var data = new byte[size];
                if (!Fill(s, data)) throw new FormatException("Archive incomplète.");
                if (size % 512 != 0) Fill(s, new byte[512 - size % 512]);
                if (head[156] == 'L') longName = Encoding.UTF8.GetString(data).TrimEnd('\0');
                else if (head[156] == '0' || head[156] == 0) yield return (name, data);
            }
        }

        static bool Fill(Stream s, byte[] b)
        {
            for (int at = 0; at < b.Length;)
            {
                int n = s.Read(b, at, b.Length - at);
                if (n == 0) return false;
                at += n;
            }
            return true;
        }

        // --- Construction -----------------------------------------------------------------------------------------

        /// Glisse les identifiants dans la version privée, le temps de la compilation.
        public static void Embed()
        {
            var file = Credentials.FirstOrDefault(File.Exists);
            if (file == null) { Debug.LogWarning("YAM VRoid Hub : pas d'identifiants dans le dossier Prive. La connexion sera inactive dans cette version."); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(Embedded));
            File.Copy(file, Embedded, true);
            AssetDatabase.ImportAsset(Embedded);
        }

        public static void Withdraw() { if (File.Exists(Embedded)) AssetDatabase.DeleteAsset(Embedded); }

#if YAM_VROID
        /// Dit ce qui manque dans le fichier d'identifiants, sans jamais afficher l'identifiant ni le secret.
        [MenuItem("YAM World/VRoid Hub/Vérifier les identifiants")]
        public static void Verifier()
        {
            var file = Credentials.FirstOrDefault(File.Exists);
            if (file == null) { Debug.LogWarning("YAM VRoid Hub : aucun fichier. Placez credential.json.bytes dans le dossier Prive, à la racine du projet."); return; }
            var c = Pixiv.VroidSdk.Oauth.DataModel.Credential.FromJson(File.ReadAllText(file));
            string Has(string v) => string.IsNullOrEmpty(v) ? "ABSENT" : "présent";
            string Url(string v) => string.IsNullOrEmpty(v) ? "ABSENTE" : v;
            Debug.Log($"YAM VRoid Hub : identifiant {Has(c.ApplicationId)}, secret {Has(c.Secret)}, accès {string.Join(" ", c.Scope ?? new List<string>())}, retour ordinateur {Url(c.RedirectUri)}, Android {Url(c.AndroidUrlScheme)}, iOS {Url(c.IosUrlScheme)}");
        }

        /// Adresse de retour enregistrée chez VRoid Hub, sans jamais afficher le reste du fichier.
        static Uri Back(bool ios)
        {
            var file = Credentials.FirstOrDefault(File.Exists);
            if (file == null) return null;
            var c = Pixiv.VroidSdk.Oauth.DataModel.Credential.FromJson(File.ReadAllText(file));
            if (Uri.TryCreate(ios ? c.IosUrlScheme : c.AndroidUrlScheme, UriKind.Absolute, out var u) && u.Scheme != "http" && u.Scheme != "https") return u;
            Debug.LogError("YAM VRoid Hub : adresse de retour absente ou invalide dans les identifiants, par exemple yamworld://vroidhub.");
            return null;
        }
#else
        /// Versions publiques : la page de retour de notre site rouvre l'application avec ce lien.
        static Uri Back(bool ios) => new Uri("yamworld://vroidhub");
#endif

#if UNITY_ANDROID
        /// Android : le lien de retour rouvre YAM World.
        class Retour : UnityEditor.Android.IPostGenerateGradleAndroidProject
        {
            public int callbackOrder => 10;
            public void OnPostGenerateGradleAndroidProject(string path)
            {
                var back = Back(false);
                if (back != null) AddLink(Path.Combine(path, "src/main/AndroidManifest.xml"), back);
            }
        }
#endif

#if UNITY_IOS
        /// iPhone et iPad : lien de retour et bibliothèques de connexion d'Apple.
        [UnityEditor.Callbacks.PostProcessBuild(10)]
        static void Ios(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
#if YAM_VROID
            var file = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(path);
            var p = new UnityEditor.iOS.Xcode.PBXProject();
            p.ReadFromFile(file);
            foreach (var f in new[] { "SafariServices.framework", "AuthenticationServices.framework" }) p.AddFrameworkToProject(p.GetUnityFrameworkTargetGuid(), f, false);
            p.WriteToFile(file);
#endif
            var back = Back(true);
            if (back == null) return;
            var info = Path.Combine(path, "Info.plist");
            var d = new UnityEditor.iOS.Xcode.PlistDocument();
            d.ReadFromFile(info);
            var types = d.root.values.TryGetValue("CFBundleURLTypes", out var had) ? had.AsArray() : d.root.CreateArray("CFBundleURLTypes");
            types.AddDict().CreateArray("CFBundleURLSchemes").AddString(back.Scheme);
            d.WriteToFile(info);
        }
#endif

        /// Ajoute le lien de retour à l'activité de lancement.
        public static void AddLink(string manifest, Uri back)
        {
            XNamespace a = "http://schemas.android.com/apk/res/android";
            var doc = XDocument.Load(manifest);
            var main = doc.Descendants("activity").First(x => x.Descendants("category").Any(c => (string)c.Attribute(a + "name") == "android.intent.category.LAUNCHER"));
            var data = new XElement("data", new XAttribute(a + "scheme", back.Scheme));
            if (back.Host != "") data.Add(new XAttribute(a + "host", back.Host));
            main.Add(new XElement("intent-filter",
                new XElement("action", new XAttribute(a + "name", "android.intent.action.VIEW")),
                new XElement("category", new XAttribute(a + "name", "android.intent.category.DEFAULT")),
                new XElement("category", new XAttribute(a + "name", "android.intent.category.BROWSABLE")), data));
            doc.Save(manifest);
        }
    }
}
