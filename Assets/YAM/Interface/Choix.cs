using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Choix d'un fichier de l'ordinateur, entièrement à la souris et identique sur Windows, macOS et Linux.
    public class Choix : VisualElement
    {
        static string _last = "";
        public static Choix Now { get; private set; }
        readonly string[] _ext;
        readonly Action<string> _picked;
        readonly Label _where = Ui.Label("", 14, 600, "doux").Class("une-ligne");
        readonly VisualElement _list = Ui.Col(5);
        readonly ScrollView _area;
        string _dir;

        /// Dossiers proposés d'un clic.
        static List<(string name, string path)> Places()
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var l = new List<(string, string)> { ("Téléchargements", Path.Combine(home, "Downloads")), ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)), ("Bureau", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)), ("Images", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)) };
            try { l.AddRange(DriveInfo.GetDrives().Where(d => d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)).Take(6).Select(d => (d.Name.TrimEnd('\\'), d.Name))); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return l.Where(p => p.Item2 != "" && Directory.Exists(p.Item2)).ToList();
        }

        public static void Ask(string title, string[] extensions, Action<string> picked)
        {
            if (Appareil.Choisit) Appareil.Choisir(extensions, picked);
            else Hud.Me.Root.Add(Now = new Choix(title, extensions, picked));
        }

        Choix(string title, string[] extensions, Action<string> picked)
        {
            (_ext, _picked) = (extensions, picked);
            this.Stretch();
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            style.backgroundColor = Ui.Veil(0.35f);
            RegisterCallback<PointerDownEvent>(e => { if (e.target == this) RemoveFromHierarchy(); });
            var places = Ui.Flow(6);
            foreach (var (name, path) in Places()) places.Put(Ui.Button(name, () => Go(path)));
            _area = Ui.Scroll(_list, 360);
            var box = Ui.Col(12, Ui.Row(10, Ui.Label(title, 22, 700), Ui.Spacer(), Ui.IconButton("close", "Annuler", RemoveFromHierarchy, "", 20)), places,
                Ui.Row(8, Ui.IconButton("left", "Dossier parent", () => { if (Directory.GetParent(_dir) is DirectoryInfo p) Go(p.FullName); }, "", 20), _where.Grow()), _area).Class("plein");
            box.style.width = Mathf.Min(620, Hud.View.x - 24);
            box.style.paddingLeft = box.style.paddingRight = box.style.paddingTop = box.style.paddingBottom = 20;
            Add(box);
            Go(Directory.Exists(_last) ? _last : Places().Select(p => p.path).FirstOrDefault() ?? Directory.GetCurrentDirectory());
        }

        public void Go(string dir)
        {
            string[] dirs, files;
            try
            {
                bool Seen(string p) => !Path.GetFileName(p).StartsWith(".") && (File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) == 0;
                dirs = Directory.GetDirectories(dir).Where(Seen).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase).ToArray();
                files = Directory.GetFiles(dir).Where(f => _ext.Contains(Path.GetExtension(f).ToLowerInvariant()) && Seen(f)).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                _where.Words("Ce dossier ne peut pas être ouvert.");
                return;
            }
            _dir = _last = dir;
            _where.Words(Langue.Brut(dir));
            _list.Clear();
            Button Row(string icon, string name, Action action)
            {
                var b = Ui.Button("", action);
                b.style.minHeight = 40;
                b.style.justifyContent = Justify.Center;
                b.Add(Ui.Row(10, new Icone(icon, 20), Ui.Label(Langue.Brut(name), 15, 600).Class("une-ligne").Grow()).Ghost());
                b.name = name;
                return b;
            }
            var l = (Pile)_list;
            foreach (var f in files) l.Put(Row(_ext.Contains(".png") ? "camera" : "person", Path.GetFileName(f), () => { RemoveFromHierarchy(); _picked(f); }).Pressed(true));
            foreach (var d in dirs.Take(400)) l.Put(Row("box", Path.GetFileName(d), () => Go(d)));
            if (files.Length == 0) l.Insert(0, Ui.Para("Aucun fichier " + string.Join(", ", _ext) + " dans ce dossier.", 14));
            _area.scrollOffset = Vector2.zero;
        }
    }
}
