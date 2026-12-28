using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEngine;

namespace Yam
{
    /// Mesures : images par seconde, mémoire, déchets par image et temps de chargement. --ui=perf --modeles=dossier
    public partial class EssaiInterface
    {
        const float Mo = 1f / 1048576;
        static float Used(ProfilerRecorder r) => r.Valid ? r.LastValue * Mo : -1;

        IEnumerator Perf()
        {
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "CPU Main Thread Frame Time", 600);
            using var total = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            using var heap = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            using var gfx = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Gfx Used Memory");
            using var system = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            string Memory() => $"processus {Used(system):0} Mo, Unity {Used(total):0}, C# {Used(heap):0}, graphique {Used(gfx):0}, textures {Texture.currentTextureMemory * Mo:0}";
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            IEnumerator Frames(string name)
            {
                yield return new Pause(1.2f);
                var dt = new List<float>();
                main.Reset(); main.Start();
                long heap0 = GC.GetTotalMemory(false), made = 0;
                for (float t0 = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t0 < 2.5f;) { yield return null; dt.Add(Time.unscaledDeltaTime * 1000); long now = GC.GetTotalMemory(false); if (now > heap0) made += now - heap0; heap0 = now; }
                dt.Sort();
                double cpu = Enumerable.Range(0, main.Count).Select(i => main.GetSample(i).Value * 1e-6).DefaultIfEmpty(-1).Average(), kb = made / 1024.0 / dt.Count;
                Debug.Log($"YAM perf {name} : {1000 / dt.Average():0} images/s, médiane {dt[dt.Count / 2]:0.0} ms, 1 % pires {dt[(int)(dt.Count * 0.99f)]:0.0} ms, processeur {cpu:0.00} ms, déchets {kb:0.0} Ko/image");
            }

            Reglages.Put("daytime", "jour");
            Reglages.Put("theme", "clair");
            yield return Frames("place");
            Debug.Log("YAM perf mémoire au départ : " + Memory());
            Reglages.Put("skin", Theme.All.First(t => t.Rgb).Id);
            yield return Frames("place, thème lumineux");
            H.Open("studio");
            yield return Frames("studio ouvert");
            H.CloseWindow();
            H.Open("shop");
            yield return Frames("boutique ouverte");
            H.CloseWindow();
            Reglages.Put("skin", "classic");

            var files = Options.Get("modeles") == "" ? new string[0] : Directory.GetFiles(Options.Get("modeles"), "*.vrm").OrderBy(f => f).ToArray();
            foreach (var f in files)
            {
                yield return null; // l'enregistrement de l'image précédente ne compte pas
                yield return null;
                float t0 = Time.realtimeSinceStartup, worst = 0;
                var load = W.Me.Avatar.Use(f);
                while (!load.IsCompleted) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                float took = Time.realtimeSinceStartup - t0;
                for (int i = 0; i < 6; i++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                _check(load.Result == "", "avatar chargé " + load.Result);
                yield return new Pause(0.8f);
                Debug.Log($"YAM perf avatar {Path.GetFileName(f)} ({new FileInfo(f).Length * Mo:0} Mo) : {took:0.00} s, à-coup {worst * 1000:0} ms ; {Memory()}");
                if (f == files.Last()) yield return Frames("place avec avatar importé");
                yield return _shot("perf_" + Path.GetFileNameWithoutExtension(f));
            }
            _ = W.Me.Avatar.Use("");
            foreach (var id in new[] { "cafe", "garden", "city", "plaza" })
            {
                float t0 = Time.realtimeSinceStartup, worst = 0;
                H.Travel(id);
                for (int i = 0; i < 40 || Partie.Room.S("id") != id && i < 4000; i++) { yield return null; worst = Mathf.Max(worst, Time.unscaledDeltaTime); }
                Debug.Log($"YAM perf voyage {id} : à-coup {worst * 1000:0} ms, {Time.realtimeSinceStartup - t0:0.00} s");
                _check(Partie.Room.S("id") == id, "arrivée : " + id);
                yield return Frames(id);
            }
            Debug.Log("YAM perf mémoire à la fin : " + Memory());
        }
    }
}
