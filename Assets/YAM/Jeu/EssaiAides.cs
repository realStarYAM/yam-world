using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Yam
{
    /// Équipements dans les mains, fauteuil poussé et marche à côté : mesures et images, puis à deux joueurs en ligne.
    public partial class EssaiInterface
    {
        /// Des vues côte à côte, prises de près autour d'un point.
        IEnumerator Views(string name, Func<Vector3> mid, params Vector3[] eyes)
        {
            const int w = 460, h = 480;
            var rt = new RenderTexture(w, h, 24);
            var cam = new GameObject("Vue d'essai").AddComponent<Camera>();
            cam.fieldOfView = 26;
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.85f, 0.9f);
            var all = new Texture2D(w * eyes.Length, h, TextureFormat.RGB24, false);
            for (int i = 0; i < eyes.Length; i++)
            {
                yield return new WaitForEndOfFrame();
                cam.transform.position = mid() + eyes[i];
                cam.transform.LookAt(mid());
                cam.Render();
                RenderTexture.active = rt;
                all.ReadPixels(new Rect(0, 0, w, h), w * i, 0);
                RenderTexture.active = null;
            }
            File.WriteAllBytes(Path.Combine(Essai.Folder, name + ".png"), all.EncodeToPNG());
            UnityEngine.Object.Destroy(cam.gameObject);
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(all);
        }

        /// Clic par le texte français, traduit si besoin, dans la fenêtre ou sur l'écran.
        IEnumerator Press(string name)
        {
            foreach (var root in new[] { H.Window, H.Root })
                foreach (var n in new[] { name, Langue.T(name) })
                    if (root != null && Find(n, root) != null) { yield return Click(n, root); yield break; }
            yield return Click(name);
        }

        Personne Extra(string id)
        {
            var o = new GameObject().AddComponent<Personne>();
            o.transform.SetParent(W.Me.transform.parent, false);
            o.View = W;
            o.Setup(new Obj { ["id"] = id, ["name"] = id, ["look"] = Catalogue.DefaultLook(), ["x"] = 3, ["y"] = 3, ["dir"] = 0, ["state"] = "" }, false, null);
            o.Avatar.Thrifty = false;
            return o;
        }

        static void Stand(Personne p, Vector2Int t, int dir) => p.Settle(new Obj { ["x"] = t.x, ["y"] = t.y, ["dir"] = dir, ["state"] = "", ["jump"] = true }, null);

        /// `part` : _objets, _fauteuils, _vroid, _grosplan ou _jeu ; vide pour tout.
        IEnumerator Aids(string part)
        {
            yield return Until(() => W != null && W.Me != null && W.Me.Avatar.Ready, "ville chargée", 40);
            if (part == "_vroid") { yield return AidsVroid(); yield break; }
            if (part == "_grosplan") { yield return AidsCloseUp(); yield break; }
            Personne a = Extra("essai a"), b = Extra("essai b");
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            var g = W.Grid;
            // Un rectangle de sol dégagé.
            int L = 7, H_ = 4;
            Vector2Int? Room() => Enumerable.Range(1, g.Size.x - L - 1).SelectMany(x => Enumerable.Range(1, g.Size.y - H_ - 1).Select(y => new Vector2Int(x, y))).Cast<Vector2Int?>()
                .FirstOrDefault(p => p is Vector2Int t && Enumerable.Range(0, L).All(x => Enumerable.Range(0, H_).All(y => g.Free(t + new Vector2Int(x, y)))));
            while (Room() == null) { if (L > 5) L--; else (L, H_) = (7, H_ - 1); }
            var at = Room().Value;
            Debug.Log($"YAM sol dégagé : {L} sur {H_}");
            b.gameObject.SetActive(false);
            var bases = new[] { "base_mina", "base_ren", "base_shibu", "base_victoria" };
            int n = 0;
            foreach (var aid in new[] { "aid_bequilles", "aid_deambulateur", "aid_canne", "aid_canne_blanche" })
            {
                if (part != "" && part != "_objets") break;
                a.Dress(Catalogue.DefaultLook().With("base", bases[n++]).With("aid", aid).With("chair_color", 1 + n * 2).With("ear", "ear_appareils"));
                Stand(a, at, 0);
                yield return Until(() => a.Avatar.Ready, "prêt : " + aid, 30);
                yield return new Pause(0.8f);
                var mid = (Func<Vector3>)(() => a.transform.position + Vector3.up * 0.8f);
                _check(a.Avatar.Body.HandMiss < 0.03f, $"{aid} : mains à {a.Avatar.Body.HandMiss * 100:0.0} cm");
                yield return Views(aid + "_arret", mid, Rep.V(4.4f, 0.5f, 0), Rep.V(1.6f, 0.4f, 4.2f), Rep.V(0.3f, 0.6f, -4.4f));
                a.Walk(Personne.Tiles(new List<object>()).Append(at).Append(at + Vector2Int.right * (L - 1)).ToList(), Pas.Walk);
                float miss = 0;
                for (float t = 0; t < 0.5f; t += Time.deltaTime) yield return null;
                for (float t = 0; t < 0.6f; t += Time.deltaTime) { miss = Mathf.Max(miss, a.Avatar.Body.HandMiss); yield return null; }
                _check(miss < 0.04f, $"{aid} : en marchant, mains à {miss * 100:0.0} cm");
                yield return Views(aid + "_marche", mid, Rep.V(1, 0.4f, 4.4f), Rep.V(1.5f, 0.4f, 4.2f), Rep.V(4.4f, 0.5f, 0.5f));
                yield return Until(() => !a.Walking, "arrivé", 5);
                a.Avatar.Play("clap");
                yield return new Pause(1.2f);
                yield return Views(aid + "_bravo", mid, Rep.V(4.2f, 0.5f, 1.6f));
                a.Avatar.StopEmote();
            }
            b.gameObject.SetActive(true);
            n = 0;
            foreach (var chair in part == "_epilot" ? new[] { "chair_epilot", "chair_rouge" } : AllChairs)
            {
                if (part != "" && part != "_fauteuils" && part != "_epilot") break;
                bool push = Monde.Pushable(chair);
                a.Dress(Catalogue.DefaultLook().With("base", bases[n % 4]));
                b.Dress(Catalogue.DefaultLook().With("base", bases[++n % 4]).With("chair", chair).With("chair_color", n));
                Stand(a, at + new Vector2Int(1, 1), 0);
                Stand(b, at + new Vector2Int(2, 1), 0);
                yield return Until(() => a.Avatar.Ready && b.Avatar.Ready, "prêts : " + chair, 30);
                Personne.Pair(a, b, push);
                yield return new Pause(1.6f);
                var mid = (Func<Vector3>)(() => (a.transform.position + b.transform.position) * 0.5f + Vector3.up * 0.7f);
                if (push) _check(a.Avatar.Handles != null && a.Avatar.Body.HandMiss < 0.03f, $"{chair} : mains sur les poignées, {a.Avatar.Body.HandMiss * 100:0.0} cm");
                yield return Views("aide_" + chair + "_arret", mid, Rep.V(0.6f, 0.7f, 5), Rep.V(-3.2f, 1.2f, 3.2f), Rep.V(4.6f, 0.8f, 0.6f));
                // Tout droit, un virage, un demi-tour : on mesure à chaque image.
                float near = 9, far = 0, hands = 0, jump = 0, askew = 0;
                int step = 0;
                foreach (var to in new[] { new Vector2Int(L - 1, 1), new Vector2Int(L - 1, H_ - 1), new Vector2Int(1, H_ - 1), new Vector2Int(4, 0) })
                {
                    var goal = at + to;
                    var path = g.Path(Vector2Int.RoundToInt(b.Pos), goal);
                    b.Walk(path, Pas.Walk);
                    a.Walk(path.Take(path.Count - 1).Prepend(Vector2Int.RoundToInt(a.Pos)).ToList(), Pas.Walk);
                    var last = a.Pos;
                    float t0 = 0;
                    bool shot = false;
                    while ((b.Walking || t0 < 0.2f) && t0 < 8)
                    {
                        yield return null;
                        t0 += Time.deltaTime;
                        // Distance du corps debout au bord du fauteuil, dans le repère du fauteuil.
                        float yaw = b.Avatar.Turned * Mathf.Deg2Rad;
                        var d = a.Pos - b.Pos;
                        var local = new Vector2(d.x * Mathf.Cos(yaw) - d.y * Mathf.Sin(yaw), d.x * Mathf.Sin(yaw) + d.y * Mathf.Cos(yaw));
                        var box = b.Avatar.Chair.Box;
                        var edge = new Vector2(Mathf.Clamp(local.x, box.xMin, box.xMax), Mathf.Clamp(local.y, box.yMin, box.yMax));
                        near = Mathf.Min(near, Vector2.Distance(local, edge));
                        far = Mathf.Max(far, d.magnitude);
                        if (Time.deltaTime < 0.06f) jump = Mathf.Max(jump, Vector2.Distance(last, a.Pos) / Mathf.Max(Time.deltaTime, 0.004f));
                        last = a.Pos;
                        if (push && a.Avatar.Handles != null) hands = Mathf.Max(hands, a.Avatar.Body.HandMiss);
                        if (push) askew = Mathf.Max(askew, Mathf.Abs(Mathf.DeltaAngle(a.Avatar.Turned, b.Avatar.Turned)));
                        if (!shot && t0 > 0.55f)
                        {
                            shot = true;
                            yield return Views($"aide_{chair}_marche{step}", mid, Rep.V(0.6f, 0.9f, 5), Rep.V(-3.4f, 1.6f, 3.2f), Rep.V(4.6f, 1, -0.8f));
                            last = a.Pos;
                        }
                    }
                    step++;
                    yield return new Pause(0.3f);
                }
                Debug.Log($"YAM mesure : {chair} : corps au fauteuil {near * 100:0} cm, écart au plus {far:0.00} m, mains {hands * 100:0.0} cm, allure au plus {jump:0.0} m/s, angle {askew:0}°");
                _check(near > 0.12f, $"{chair} : jamais de chevauchement");
                _check(far < 1.35f, $"{chair} : toujours ensemble");
                if (push) _check(hands < 0.05f && askew < 2, $"{chair} : mains tenues et même direction");
                _check(jump < 9.5f, $"{chair} : aucun saut");
                a.Part();
                _check(a.Mate == null && b.Mate == null && a.Avatar.Handles == null, chair + " : aide terminée");
            }
            foreach (var q in W.People.Values) q.gameObject.SetActive(true);
            a.gameObject.SetActive(false);
            b.gameObject.SetActive(false);

            if (part != "" && part != "_jeu") yield break;
            // Hors ligne : on propose à un habitant en fauteuil, il accepte ; on avance ensemble, on arrête.
            var bot = W.People.Values.FirstOrDefault(q => q.Bot && q.Look.S("chair") != "");
            if (bot == null) { _check(false, "aucun habitant en fauteuil ici"); yield break; }
            W.Help(bot.Pid);
            yield return Until(() => W.Me.Mate == bot && W.Me.Joined, "habitant accompagné", 25);
            yield return new Pause(1);
            yield return _shot("aide_habitant");
            _check(H.Root.Q("aide en cours") != null && Visible(H.Root.Q("aide en cours")), "bandeau de l'aide");
            var from = bot.Pos;
            var free = Enumerable.Range(3, 5).SelectMany(r => Pas.Dirs.Select(d => Vector2Int.RoundToInt(from) + d * r)).First(t => W.Grid.Free(t) && W.Grid.Path(Vector2Int.RoundToInt(from), t).Count > 2);
            yield return Partie.Act("move", new Obj { ["x"] = free.x, ["y"] = free.y }, true);
            yield return Until(() => bot.Walking, "départ à deux", 3);
            yield return Until(() => !bot.Walking, "arrivée à deux", 12);
            _check(Vector2.Distance(from, bot.Pos) > 1.5f && Vector2.Distance(W.Me.Pos, bot.Pos) < 1.35f, "déplacés ensemble");
            yield return Press("Arrêter");
            yield return Until(() => W.Me.Mate == null, "aide arrêtée");
            yield return new Pause(0.6f);
            _check(!Visible(H.Root.Q("aide en cours")), "bandeau retiré");

            // L'étape, dans le studio d'un compte existant.
            H.AccessWindow();
            yield return new Pause(1.5f);
            yield return _shot("studio_acces");
            yield return Press("Avec handicap");
            yield return Press("Aide à la marche");
            yield return Click(H.Window.Query<Button>().Where(q => q.userData as string == "aid_bequilles").First(), "béquilles");
            yield return new Pause(1);
            yield return _shot("studio_bequilles");
            yield return Press("Porter cette tenue");
            yield return Until(() => H.Window == null && P.O("look").S("aid") == "aid_bequilles" && P.I("access") == 2, "équipement et préférence enregistrés");
            H.AccessWindow();
            yield return new Pause(0.6f);
            yield return Press("Sans handicap");
            _check(H.Window.Q<StudioMode>().Look.S("aid") == "", "sans handicap : équipement retiré");
            yield return Press("Préfère ne pas préciser");
            yield return Press("Porter cette tenue");
            yield return Until(() => H.Window == null && P.I("access") == 3, "préférence modifiée");
        }

        /// Fauteuils électriques : conduite autonome, conduite assistée, puis reprise du contrôle.
        IEnumerator TwoModes(string part)
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            yield return new Pause(1.5f);
            Personne a = Extra("essai a"), b = Extra("essai b");
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            var g = W.Grid;
            int L = 6;
            Vector2Int? Free() => Enumerable.Range(1, g.Size.x - L - 1).SelectMany(x => Enumerable.Range(1, g.Size.y - 4).Select(y => new Vector2Int(x, y))).Cast<Vector2Int?>().FirstOrDefault(p => p is Vector2Int t && Enumerable.Range(0, L).All(x => Enumerable.Range(0, 3).All(y => g.Free(t + new Vector2Int(x, y)))));
            while (Free() == null && L > 3) L--;
            var at = Free().Value;
            Debug.Log($"YAM conduite : sol de {L} cases");
            int n = 0;
            foreach (var chair in part == "2" ? new[] { "chair_q4" } : new[] { "chair_electrique", "chair_rouge" })
                for (int left = 0; left < 2; left++)
                {
                    var tag = $"{chair} {(left == 1 ? "gauche" : "droite")}";
                    bool rear = chair != "chair_rouge";
                    a.Dress(Catalogue.DefaultLook().With("base", n % 2 == 0 ? "base_mina" : "base_ren"));
                    b.Dress(Catalogue.DefaultLook().With("base", ++n % 2 == 0 ? "base_shibu" : "base_victoria").With("chair", chair).With("chair_side", left).With("chair_color", n));
                    Stand(a, at + new Vector2Int(1, 1), 0);
                    Stand(b, at + new Vector2Int(2, 1), 0);
                    yield return Until(() => a.Avatar.Ready && b.Avatar.Ready, "prêts : " + tag, 30);
                    Personne.Pair(a, b, false);
                    yield return new Pause(1);
                    var bone = left == 1 ? "LeftHand" : "RightHand";
                    var body = b.Avatar.Body;
                    float ToKnob() => Vector3.Distance(body.Bone(bone).position, b.Avatar.Chair.Stick.Knob);
                    // Écart de la main vers l'intérieur, depuis le joystick.
                    float Inside() => Mathf.Abs(b.Avatar.Chair.Root.transform.InverseTransformPoint(b.Avatar.Chair.Stick.Knob).x) - Mathf.Abs(b.Avatar.Chair.Root.transform.InverseTransformPoint(body.Bone(bone).position).x);
                    var mid = (Func<Vector3>)(() => (a.transform.position + b.transform.position) * 0.5f + Vector3.up * 0.7f);
                    _check(b.Avatar.Chair.Rear == rear, tag + " : poignées arrière " + (rear ? "présentes" : "absentes"));
                    _check(ToKnob() < 0.13f && a.Avatar.Handles == null, $"{tag} : autonome, main au joystick, {ToKnob() * 100:0} cm");
                    a.Steer(true);
                    // La main quitte le joystick sans saut.
                    float jump = 0;
                    var last = b.transform.InverseTransformPoint(body.Bone(bone).position);
                    for (float t = 0; t < 2.8f; t += Time.deltaTime)
                    {
                        yield return new WaitForEndOfFrame();
                        var p = b.transform.InverseTransformPoint(body.Bone(bone).position);
                        if (Time.deltaTime > 0.002f && Time.deltaTime < 0.05f) jump = Mathf.Max(jump, Vector3.Distance(p, last) / Time.deltaTime);
                        last = p;
                    }
                    _check(jump < 2.5f, $"{tag} : main sans saut, {jump:0.0} m/s");
                    _check(Inside() > 0.07f && body.HandMiss < 0.03f, $"{tag} : assistée, main au repos à {Inside() * 100:0} cm du joystick, but à {body.HandMiss * 100:0.0} cm");
                    _check((a.Avatar.Handles != null) == rear, tag + " : place de l'accompagnateur");
                    if (rear) _check(a.Avatar.Body.HandMiss < 0.03f, $"{tag} : mains aux poignées arrière, {a.Avatar.Body.HandMiss * 100:0.0} cm");
                    yield return Views($"conduite_{chair}_{left}", mid, Rep.V(0.6f, 0.9f, 4.4f), Rep.V(-3f, 1.3f, 3f), Rep.V(3.6f, 1.1f, left == 1 ? -2 : 2));
                    float near = 9, far = 0, hands = 0, knob = 9;
                    foreach (var to in new[] { new Vector2Int(L - 1, 1), new Vector2Int(L - 1, 2), new Vector2Int(1, 0) })
                    {
                        var path = g.Path(Vector2Int.RoundToInt(b.Pos), at + to);
                        b.Walk(path, Pas.Walk);
                        a.Walk(path.Take(path.Count - 1).Prepend(Vector2Int.RoundToInt(a.Pos)).ToList(), Pas.Walk);
                        for (float t = 0; (b.Walking || t < 0.2f) && t < 8; t += Time.deltaTime)
                        {
                            yield return new WaitForEndOfFrame();
                            float yaw = b.Avatar.Turned * Mathf.Deg2Rad;
                            var d = a.Pos - b.Pos;
                            var local = new Vector2(d.x * Mathf.Cos(yaw) - d.y * Mathf.Sin(yaw), d.x * Mathf.Sin(yaw) + d.y * Mathf.Cos(yaw));
                            var box = b.Avatar.Chair.Box;
                            near = Mathf.Min(near, Vector2.Distance(local, new Vector2(Mathf.Clamp(local.x, box.xMin, box.xMax), Mathf.Clamp(local.y, box.yMin, box.yMax))));
                            far = Mathf.Max(far, d.magnitude);
                            knob = Mathf.Min(knob, Inside());
                            if (a.Avatar.Handles != null) hands = Mathf.Max(hands, a.Avatar.Body.HandMiss);
                        }
                    }
                    Debug.Log($"YAM conduite : {tag} : corps au fauteuil {near * 100:0} cm, écart {far:0.00} m, mains arrière {hands * 100:0.0} cm, main au plus près du joystick {knob * 100:0} cm");
                    _check(near > 0.12f && far < 1.35f, tag + " : ni chevauchement ni séparation");
                    _check(knob > 0.07f && hands < 0.05f, tag + " : en route, main au repos et poignées tenues");
                    a.Steer(false);
                    yield return new Pause(1.6f);
                    _check(ToKnob() < 0.13f && a.Avatar.Handles == null, tag + " : contrôle repris, main au joystick");
                    a.Part();
                    _check(!b.Avatar.Guided, tag + " : fin");
                }
            // Les habitants cachés ne doivent gêner personne.
            var kept = W.People.ToList();
            foreach (var q in kept) W.People.Remove(q.Key);
            // Cinquante départs au hasard, obstacles compris : on arrive toujours.
            Time.timeScale = 5;
            int late = 0, trips = 0;
            var spots = Enumerable.Range(0, g.Size.x).SelectMany(x => Enumerable.Range(0, g.Size.y).Select(y => new Vector2Int(x, y))).Where(t => g.Free(t)).ToList();
            var rng = new System.Random(7);
            a.Dress(Catalogue.DefaultLook());
            b.Dress(Catalogue.DefaultLook().With("chair", part == "2" ? "chair_q4" : "chair_ville"));
            yield return Until(() => a.Avatar.Ready && b.Avatar.Ready, "prêts : trajets", 30);
            Personne.Pair(a, b, part != "2", part == "2");
            yield return new Pause(1);
            for (int i = 0; i < 50; i++)
            {
                var path = g.Path(Vector2Int.RoundToInt(b.Pos), spots[rng.Next(spots.Count)]);
                if (path.Count < 2) continue;
                trips++;
                b.Walk(path, Pas.Walk);
                a.Walk(path.Take(path.Count - 1).Prepend(Vector2Int.RoundToInt(a.Pos)).ToList(), Pas.Walk);
                float t = 0, most = path.Count / Pas.Walk * 1.6f + 4;
                for (; b.Walking && t < most; t += Time.deltaTime) yield return null;
                if (t >= most) { late++; Debug.Log($"YAM trajet {i} : {path.Count} cases, bloqué en {b.Pos}, {b.Stuck}"); }
            }
            foreach (var q in kept) W.People[q.Key] = q.Value;
            Time.timeScale = 1;
            _check(late == 0 && trips > 40, $"trajets au hasard : {trips}, dont {late} bloqués");
            a.Part();
            foreach (var q in W.People.Values) q.gameObject.SetActive(true);
            a.gameObject.SetActive(false);
            b.gameObject.SetActive(false);
        }

        /// À deux joueurs, sur le serveur : demande, accord, trajets liés, arrêt, refus.
        IEnumerator Helping()
        {
            yield return Done(Compte.Create("Zoé" + UnityEngine.Random.Range(100, 999), "autre", "1990-05-17"), "compte créé");
            yield return Done(Partie.GoOnline(), "liaison ouverte");
            yield return Done(Partie.Act("create_profile", new Obj { ["name"] = "Zoé " + UnityEngine.Random.Range(100, 999), ["look"] = Catalogue.DefaultLook() }), "personnage créé");
            H.CloseWindow();
            var b = new Autre();
            yield return Done(b.Start("Milo " + UnityEngine.Random.Range(100, 999), "1991-02-03", "chair_ville"), "seconde personne");
            if (Partie.Room.S("id") != "plaza") yield return Done(b.Do("travel", new Obj { ["room"] = Partie.Room.S("id") }), "même ville");
            yield return Until(() => W.People.ContainsKey(b.Id), "seconde personne visible");
            yield return new Pause(1);
            foreach (var (chair, push) in new[] { ("chair_ville", true), ("chair_electrique", false) })
            {
                yield return Done(b.Do("set_look", new Obj { ["look"] = Catalogue.DefaultLook().With("chair", chair) }), chair);
                yield return Until(() => W.People[b.Id].Look.S("chair") == chair, "fauteuil visible");
                W.PersonOpen(b.Id);
                yield return new Pause(0.8f);
                yield return _shot("fiche_" + chair);
                yield return Press(push ? "Aider : pousser le fauteuil" : "Aider : marcher à côté");
                yield return new Pause(0.6f);
                _check(W.Me.Mate == null, "rien sans accord");
                yield return Done(b.Do("aide", new Obj { ["id"] = Partie.Me }), "accepté");
                yield return Until(() => W.Me.Joined, "ensemble : " + chair, 15);
                yield return new Pause(1.2f);
                yield return _shot("ensemble_" + chair);
                // L'autre personne dirige, puis nous.
                foreach (bool mine in new[] { false, true })
                {
                    var o = W.People[b.Id];
                    if (mine && !push)
                    {
                        // On propose de conduire, l'autre accepte.
                        yield return Press("Proposer de conduire");
                        yield return new Pause(0.5f);
                        _check(!W.Me.Drives, "pas de conduite sans accord");
                        yield return Done(b.Do("aide_mode", new Obj { ["on"] = 1 }), "conduite accordée");
                        yield return Until(() => W.Me.Drives && o.Avatar.Guided, "conduite assistée", 4);
                        yield return new Pause(2.5f);
                        yield return _shot("assistee");
                    }
                    var from = Vector2Int.RoundToInt(o.Pos);
                    var to = Enumerable.Range(3, 5).SelectMany(r => Pas.Dirs.Select(d => from + d * r)).First(t => W.Grid.Free(t) && W.Grid.Path(from, t).Count > 3);
                    var p = new Obj { ["x"] = to.x, ["y"] = to.y };
                    if (mine) yield return Partie.Act("move", p, true); else yield return Done(b.Do("move", p), "l'autre dirige");
                    yield return Until(() => o.Walking && W.Me.Walking, "en route ensemble", 4);
                    yield return new Pause(0.4f);
                    if (mine) yield return _shot("route_" + chair);
                    yield return Until(() => !o.Walking, "arrivés", 12);
                    _check(Vector2.Distance(o.Pos, to) < 0.05f && Vector2.Distance(W.Me.Pos, o.Pos) < 1.35f, "arrivés ensemble : " + chair);
                }
                if (!push)
                {
                    yield return Done(b.Do("aide_mode", new Obj { ["on"] = 0 }), "contrôle repris");
                    yield return Until(() => !W.Me.Drives, "retour en conduite autonome", 4);
                }
                if (push) yield return Press("Arrêter"); else yield return Done(b.Do("aide_stop"), "l'autre arrête");
                yield return Until(() => W.Me.Mate == null, "aide arrêtée");
                yield return new Pause(1);
            }
            // Cette fois, nous sommes dans le fauteuil électrique : on laisse conduire, puis on reprend de deux façons.
            yield return Done(b.Do("set_look", new Obj { ["look"] = Catalogue.DefaultLook() }), "l'autre debout");
            yield return Partie.Act("set_look", new Obj { ["look"] = Catalogue.DefaultLook().With("chair", "chair_q4") }, true);
            yield return Until(() => W.Me.Look.S("chair") == "chair_q4" && W.Me.Avatar.Ready && W.People[b.Id].Look.S("chair") == "", "nous en fauteuil électrique", 15);
            yield return Done(b.Do("aide", new Obj { ["id"] = Partie.Me }), "aide proposée");
            yield return Until(() => H.Window != null, "proposition affichée");
            yield return Press("Accepter");
            yield return Until(() => W.Me.Joined, "accompagnés", 15);
            yield return new Pause(1.5f);
            yield return _shot("assis_autonome");
            foreach (bool button in new[] { true, false })
            {
                yield return Done(b.Do("aide_mode", new Obj { ["on"] = 1 }), "conduite proposée");
                yield return Until(() => H.Window != null, "demande de conduite affichée");
                yield return new Pause(0.5f);
                yield return _shot("conduite_demande");
                _check(!W.Me.Drives, "notre accord d'abord");
                yield return Press("Accepter");
                yield return Until(() => W.Me.Drives && W.Me.Avatar.Guided, "l'autre conduit", 4);
                yield return new Pause(2);
                yield return _shot("assis_assiste");
                if (button) yield return Press("Reprendre le contrôle");
                else
                {
                    var from = Vector2Int.RoundToInt(W.Me.Pos);
                    var to = Enumerable.Range(2, 5).SelectMany(r => Pas.Dirs.Select(d => from + d * r)).First(t => W.Grid.Free(t) && W.Grid.Path(from, t).Count > 2);
                    yield return Partie.Act("move", new Obj { ["x"] = to.x, ["y"] = to.y }, true);
                }
                yield return Until(() => !W.Me.Drives && !W.Me.Avatar.Guided, button ? "repris par le bouton" : "repris en se déplaçant", 4);
                yield return new Pause(1);
            }
            var refused = b.Do("move", new Obj { ["x"] = 3, ["y"] = 3 });
            yield return Done(refused, "l'autre essaie de conduire");
            _check(refused.Result.S("error") == "aide_drive", "refusé sans accord");
            yield return Press("Arrêter");
            yield return Until(() => W.Me.Mate == null, "aide terminée");
            yield return Partie.Act("set_look", new Obj { ["look"] = Catalogue.DefaultLook() }, true);
            yield return Done(b.Do("set_look", new Obj { ["look"] = Catalogue.DefaultLook().With("chair", "chair_electrique") }), "rôles rendus");
            yield return new Pause(1);
            // La demande vient de l'autre personne ; on refuse.
            yield return Done(b.Do("aide", new Obj { ["id"] = Partie.Me }), "demande d'aide");
            yield return Until(() => H.Window != null, "demande affichée");
            yield return new Pause(0.4f);
            yield return _shot("demande");
            yield return Press("Non merci");
            yield return new Pause(0.5f);
            var again = b.Do("aide", new Obj { ["id"] = Partie.Me });
            yield return Done(again, "nouvelle demande");
            _check(again.Result.S("error") == "duo_closed", "refus respecté");
        }

        /// Aides à la marche sur avatars VRoid autonomes, onglet Accessibilité sur avatar importé, et changement chair_royal -> chair_ichair en jeu.
        IEnumerator AidsVroid()
        {
            Personne a = Extra("essai vroid");
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            var g = W.Grid;
            int L = 6, H_ = 4;
            Vector2Int? Room() => Enumerable.Range(1, g.Size.x - L - 1).SelectMany(x => Enumerable.Range(1, g.Size.y - H_ - 1).Select(y => new Vector2Int(x, y))).Cast<Vector2Int?>()
                .FirstOrDefault(p => p is Vector2Int t && Enumerable.Range(0, L).All(x => Enumerable.Range(0, H_).All(y => g.Free(t + new Vector2Int(x, y)))));
            while (Room() == null && L > 4) L--;
            var at = Room().Value;
            var vrms = new[] { Path.Combine(Catalogue.Root, "avatars", "naya.vrm"), Path.Combine(Catalogue.Root, "avatars", "ombre.vrm") };
            foreach (var vrm in vrms)
            {
                var tag = Path.GetFileNameWithoutExtension(vrm);
                var load = a.Avatar.Use(vrm);
                while (!load.IsCompleted) yield return null;
                _check(load.Result == "", $"vroid {tag} chargé");
                int n = 0;
                foreach (var aid in new[] { "aid_bequilles", "aid_deambulateur", "aid_canne", "aid_canne_blanche" })
                {
                    a.Dress(Catalogue.DefaultLook().With("aid", aid).With("chair_color", 2 + n++ * 2));
                    Stand(a, at, 0);
                    yield return new Pause(0.8f);
                    var mid = (Func<Vector3>)(() => a.transform.position + Vector3.up * 0.8f);
                    _check(a.Avatar.Body.HandMiss < 0.035f, $"vroid {tag} {aid} : mains à {a.Avatar.Body.HandMiss * 100:0.0} cm");
                    yield return Views($"vroid_{tag}_{aid}_arret", mid, Rep.V(4.4f, 0.5f, 0), Rep.V(1.6f, 0.4f, 4.2f), Rep.V(0.3f, 0.6f, -4.4f));
                    a.Walk(Personne.Tiles(new List<object>()).Append(at).Append(at + Vector2Int.right * (L - 1)).ToList(), Pas.Walk);
                    float miss = 0;
                    for (float t = 0; t < 0.45f; t += Time.deltaTime) yield return null;
                    for (float t = 0; t < 0.55f; t += Time.deltaTime) { miss = Mathf.Max(miss, a.Avatar.Body.HandMiss); yield return null; }
                    _check(miss < 0.045f, $"vroid {tag} {aid} : en marchant, mains à {miss * 100:0.0} cm");
                    yield return Views($"vroid_{tag}_{aid}_marche", mid, Rep.V(1, 0.4f, 4.4f), Rep.V(1.5f, 0.4f, 4.2f), Rep.V(4.4f, 0.5f, 0.5f));
                    yield return Until(() => !a.Walking, "arrivé", 5);
                }
            }
            a.gameObject.SetActive(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(true);

            // Porte un avatar VRoid importé + fauteuil YAM Royal Comfort, puis ouvre Fashion Studio et passe au YAM iChair Pro Max + nouvelles couleurs.
            var model = Path.Combine(Catalogue.Root, "avatars", "naya.vrm");
            Reglages.Put("model", model);
            yield return Partie.Act("set_look", new Obj { ["look"] = Catalogue.DefaultLook().With("chair", "chair_royal").With("chair_color", 2).With("chair_seat", 3) }, true);
            yield return Until(() => W.Me.Avatar.OwnFile == model && W.Me.Avatar.Rolling && W.Me.Look.S("chair") == "chair_royal", "vroid en chair_royal", 15);
            yield return new Pause(1.2f);
            H.WardrobeWindow();
            var studio = H.Window.Q<StudioMode>();
            yield return Until(() => !studio.Busy && studio.Target == model, "studio ouvert sur l'avatar importé", 15);
            yield return Press("Accessibilité");
            yield return new Pause(0.5f);
            _check(studio.Section == "Accessibilité" && studio.Target == model, "onglet Accessibilité accessible directement depuis l'avatar importé");
            yield return Press("Avec handicap");
            yield return new Pause(0.4f);
            yield return Click(H.Window.Query<Button>().Where(q => q.userData as string == "chair_ichair").First(), "chair_ichair");
            yield return new Pause(0.5f);
            studio.Put("chair_color", 7);
            studio.Put("chair_seat", 9);
            yield return new Pause(1.2f);
            _check(studio.Look.S("chair") == "chair_ichair" && studio.Stage.Avatar.Look.S("chair") == "chair_ichair", "aperçu chair_ichair mis à jour sur l'avatar importé");
            yield return _shot("studio_vroid_accessibilite");
            yield return Press("Porter cette tenue");
            yield return Until(() => H.Window == null && P.O("look").S("chair") == "chair_ichair" && W.Me.Look.S("chair") == "chair_ichair", "chair_ichair appliqué en jeu", 10);
            yield return new Pause(1.4f);
            var car = W.Me.Avatar.Chair.Root.GetComponentInChildren<Carrosserie>();
            _check(car != null && car.M.Id == "ichair_pro" && car.Ready, "mesh ichair_pro actif en jeu");
            var mr = car?.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(r => r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Paint"));
            Color wantPaint = Catalogue.Col("CLOTH_COLORS", 7).linear, wantCloth = Catalogue.Col("CLOTH_COLORS", 9).linear;
            bool colOk = mr != null && Vector4.Distance(mr.sharedMaterial.GetVector("_Paint"), wantPaint) < 0.02f && Vector4.Distance(mr.sharedMaterial.GetVector("_Cloth"), wantCloth) < 0.02f;
            _check(colOk, "matériaux et couleurs ichair_pro mis à jour en jeu");
            yield return _shot("jeu_vroid_ichair");
            Reglages.Put("model", "");
        }

        /// Distance entre un point et la première surface du modèle juste en dessous (99 : rien dessous).
        static float Below(GameObject root, Vector3 at)
        {
            float best = 99;
            foreach (var f in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = f.sharedMesh;
                if (m == null || !m.isReadable || !f.GetComponent<Renderer>().bounds.Contains(new Vector3(at.x, f.GetComponent<Renderer>().bounds.center.y, at.z))) continue;
                var v = m.vertices.Select(p => f.transform.TransformPoint(p)).ToArray();
                var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-10f) continue;
                    float u = ((b.z - c.z) * (at.x - c.x) + (c.x - b.x) * (at.z - c.z)) / d, w = ((c.z - a.z) * (at.x - c.x) + (a.x - c.x) * (at.z - c.z)) / d;
                    if (u < 0 || w < 0 || u + w > 1) continue;
                    float gap = at.y - (u * a.y + w * b.y + (1 - u - w) * c.y);
                    if (gap > -0.02f) best = Mathf.Min(best, gap);
                }
            }
            return best;
        }

        /// Gros plans des 9 fauteuils, mains/accoudoirs/mains courantes/joysticks, aides à la marche, appareils auditifs et assistance (YAM, naya.vrm VRM 1.0, sol.vrm VRM 0.x).
        IEnumerator AidsCloseUp()
        {
            _ = Partie.Act("travel", new Obj { ["room"] = "garden" }, true);
            H.enabled = false;
            H.Root.Show(false);
            foreach (var q in W.People.Values) q.gameObject.SetActive(false);
            W.enabled = false;
            foreach (var f in W.Place.Furniture.Values) f.gameObject.SetActive(false);
            var mid = Rep.Tile(new Vector2Int(8, 8));
            var cam = W.Rig.Cam;
            cam.fieldOfView = 24;
            cam.nearClipPlane = 0.05f;
            const int w = 420, h = 420;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var o = new GameObject("GrosPlan") { layer = Couche.Person };
            o.transform.position = mid;
            var a = o.AddComponent<Avatar3D>();
            var helperO = new GameObject("Accompagnateur") { layer = Couche.Person };
            helperO.transform.position = mid + Rep.V(0, 0, -0.7f);
            var helper = helperO.AddComponent<Avatar3D>();
            helper.SetLook(Catalogue.DefaultLook().With("base", "base_ren"));
            helperO.SetActive(false);

            var allChairs = new[] { "chair_ville", "chair_sport", "chair_royal", "chair_cloud", "chair_ichair", "chair_electrique", "chair_rouge", "chair_q4", "chair_epilot" };
            var manChairs = new[] { "chair_ville", "chair_sport", "chair_royal", "chair_cloud", "chair_ichair" };
            var aids = new[] { "aid_bequilles", "aid_deambulateur", "aid_canne", "aid_canne_blanche" };
            var models = new[]
            {
                ("yam", ""),
                ("naya", Path.Combine(Catalogue.Root, "avatars", "naya.vrm")),
                ("sol", Path.Combine(Catalogue.Root, "avatars", "sol.vrm")),
            };

            IEnumerator Capture(Texture2D sheet, int col, int row, int rows, Vector3 eye, Vector3 lookAt)
            {
                yield return new WaitForEndOfFrame();
                cam.transform.position = eye;
                cam.transform.LookAt(lookAt);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, w, h), col * w, (rows - 1 - row) * h);
                RenderTexture.active = null;
            }

            foreach (var (tag, file) in models)
            {
                if (file != "")
                {
                    var load = a.Use(file);
                    while (!load.IsCompleted) yield return null;
                    _check(load.Result == "", $"grosplan {tag} chargé");
                }

                // 1) Les 9 fauteuils à l'arrêt : gros plan accoudoir/commande, face, profil, dos.
                var sheet = new Texture2D(w * allChairs.Length, h * 4, TextureFormat.RGB24, false);
                for (int i = 0; i < allChairs.Length; i++)
                {
                    a.Speed = 0;
                    a.Face(0, true);
                    a.SetLook(Catalogue.DefaultLook().With("chair", allChairs[i]).With("chair_color", 2 + i % 10));
                    for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                    yield return new Pause(1.2f);
                    var seat = a.Body.Seat;
                    var center = mid + Rep.V(0, 0.72f, 0.02f);
                    var focusL = mid + Rep.V(seat.Arm is Vector3 r ? new Vector3(r.x, r.y + 0.02f, r.z) : new Vector3(0.24f, 0.72f, 0.08f));
                    var views = new[]
                    {
                        (focusL + Rep.V(0.95f, 0.08f, 0.14f), focusL),
                        (center + Rep.V(0.35f, 0.28f, 2.55f), center),
                        (center + Rep.V(2.65f, 0.18f, 0.08f), center),
                        (center + Rep.V(-0.45f, 0.35f, -2.55f), center),
                    };
                    for (int v = 0; v < 4; v++) yield return Capture(sheet, i, v, 4, views[v].Item1, views[v].Item2);
                    if (seat.Arm is Vector3 ar)
                    {
                        var lHand = Rep.V(a.transform.InverseTransformPoint(a.Body.Bone("LeftHand").position));
                        _check(lHand.y >= ar.y + 0.015f, $"grosplan {tag} {allChairs[i]} : main gauche au-dessus accoudoir ({(lHand.y - ar.y) * 100:0.1} cm)");
                        // La paume repose sur la vraie surface du modèle : une main au-delà du bout de l'accoudoir flotterait dans le vide.
                        var palm = Vector3.Lerp(a.Body.Bone("LeftHand").position, a.Body.Bone("LeftMiddleProximal").position, 0.75f);
                        float gap = Below(a.Chair.Root, palm);
                        _check(gap < 0.075f, $"grosplan {tag} {allChairs[i]} : paume soutenue ({gap * 100:0.0} cm au-dessus du modèle)");
                    }
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"grosplan_fauteuils_{tag}.jpg"), sheet.EncodeToJPG(90));
                UnityEngine.Object.Destroy(sheet);

                // 2) Propulsion des 5 fauteuils manuels : gros plan main courante, face, profil, dos.
                var pSheet = new Texture2D(w * manChairs.Length, h * 4, TextureFormat.RGB24, false);
                for (int i = 0; i < manChairs.Length; i++)
                {
                    a.Speed = 0;
                    a.SetLook(Catalogue.DefaultLook().With("chair", manChairs[i]).With("chair_color", 1 + i));
                    for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                    a.Speed = 1;
                    yield return new Pause(0.85f);
                    var seat = a.Body.Seat;
                    var center = mid + Rep.V(0, 0.72f, 0.02f);
                    var rimFocus = mid + Rep.V(seat.Wheel.x, seat.Wheel.y + seat.WheelR * 0.72f, seat.Wheel.z + 0.08f);
                    var views = new[]
                    {
                        (rimFocus + Rep.V(1.05f, 0.08f, 0.15f), rimFocus),
                        (center + Rep.V(0.45f, 0.28f, 2.55f), center),
                        (center + Rep.V(2.65f, 0.18f, 0.08f), center),
                        (center + Rep.V(-0.45f, 0.35f, -2.55f), center),
                    };
                    for (int v = 0; v < 4; v++) yield return Capture(pSheet, i, v, 4, views[v].Item1, views[v].Item2);
                }
                pSheet.Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"grosplan_propulsion_{tag}.jpg"), pSheet.EncodeToJPG(90));
                UnityEngine.Object.Destroy(pSheet);

                // 3) Les 4 aides à la marche : gros plan poignée/brassard/embout, face, profil, dos (arrêt + marche).
                foreach (var moving in new[] { false, true })
                {
                    var aSheet = new Texture2D(w * aids.Length, h * 4, TextureFormat.RGB24, false);
                    for (int i = 0; i < aids.Length; i++)
                    {
                        a.Speed = moving ? 1 : 0;
                        a.Face(0, true);
                        a.SetLook(Catalogue.DefaultLook().With("aid", aids[i]).With("chair_color", 2 + i * 2));
                        for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                        yield return new Pause(0.8f);
                        var center = mid + Rep.V(0, 0.80f, 0.08f);
                        var gripFocus = mid + Rep.V(aids[i] == "aid_canne" || aids[i] == "aid_canne_blanche" ? -0.22f : 0.25f, 0.85f, 0.18f);
                        var views = new[]
                        {
                            (gripFocus + Rep.V(aids[i] == "aid_canne" || aids[i] == "aid_canne_blanche" ? -0.95f : 0.95f, 0.12f, 0.45f), gripFocus),
                            (center + Rep.V(0.25f, 0.18f, 2.85f), center),
                            (center + Rep.V(aids[i] == "aid_canne" ? -2.85f : 2.85f, 0.15f, 0.12f), center),
                            (center + Rep.V(-0.35f, 0.28f, -2.85f), center),
                        };
                        for (int v = 0; v < 4; v++) yield return Capture(aSheet, i, v, 4, views[v].Item1, views[v].Item2);
                    }
                    aSheet.Apply();
                    File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"grosplan_aides_{(moving ? "marche" : "arret")}_{tag}.jpg"), aSheet.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(aSheet);
                }

                // 4) Appareils auditifs (ear_appareils) : vérification d'attache et gros plans gauche/droite/face.
                a.Speed = 0;
                a.Face(0, true);
                a.SetLook(Catalogue.DefaultLook().With("ear", "ear_appareils").With("chair_color", 4));
                for (float t = 0; t < 20 && !a.Ready; t += Time.unscaledDeltaTime) yield return null;
                yield return new Pause(0.5f);
                var earMeshes = a.Body.Root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name == "Accessoire").ToList();
                _check(earMeshes.Count > 0, $"grosplan {tag} ear_appareils : accessoire attaché ({earMeshes.Count})");
                var eSheet = new Texture2D(w * 3, h, TextureFormat.RGB24, false);
                var headP = a.Body.Bone("Head").position + Vector3.up * 0.10f;
                yield return Capture(eSheet, 0, 0, 1, headP + Rep.V(0.55f, 0.04f, 0.15f), headP);
                yield return Capture(eSheet, 1, 0, 1, headP + Rep.V(-0.55f, 0.04f, 0.15f), headP);
                yield return Capture(eSheet, 2, 0, 1, headP + Rep.V(0.08f, 0.05f, 0.65f), headP);
                eSheet.Apply();
                File.WriteAllBytes(Path.Combine(Options.Get("essai"), $"grosplan_audition_{tag}.jpg"), eSheet.EncodeToJPG(92));
                UnityEngine.Object.Destroy(eSheet);
            }

            // 5) Assistance entre joueurs : gros plan poignées arrière sur manuel, hybride (epilot) et électriques à poignées (q4, electrique).
            helperO.SetActive(true);
            var hLoad = a.Use("");
            while (!hLoad.IsCompleted) yield return null;
            var pushChairs = new[] { "chair_ville", "chair_epilot", "chair_q4", "chair_electrique" };
            var hSheet = new Texture2D(w * pushChairs.Length, h * 3, TextureFormat.RGB24, false);
            for (int i = 0; i < pushChairs.Length; i++)
            {
                a.Speed = 0;
                a.Face(0, true);
                a.SetLook(Catalogue.DefaultLook().With("chair", pushChairs[i]).With("chair_color", 3 + i));
                for (float t = 0; t < 20 && !a.Ready && !helper.Ready; t += Time.unscaledDeltaTime) yield return null;
                yield return new Pause(1.2f);
                var chair = a.Chair;
                chair.Towed = pushChairs[i] == "chair_epilot";
                float gap = helper.PushGap(chair);
                helperO.transform.position = mid + Rep.V(0, 0, -gap);
                helper.Face(0, true);
                helper.Flat = chair.Flat;
                var hp = chair.Handles;
                helper.SetHandles(chair.Root.transform, hp);
                yield return new Pause(0.8f);
                var gripMid = mid + Rep.V(0, hp.y, hp.z - 0.05f);
                var views = new[]
                {
                    (gripMid + Rep.V(0.95f, 0.25f, -0.35f), gripMid),
                    (mid + Rep.V(2.45f, 0.95f, -0.25f), mid + Rep.V(0, 0.72f, -0.25f)),
                    (mid + Rep.V(-0.65f, 1.05f, -2.55f), mid + Rep.V(0, 0.78f, -0.35f)),
                };
                for (int v = 0; v < 3; v++) yield return Capture(hSheet, i, v, 3, views[v].Item1, views[v].Item2);
                helper.ClearHandles();
                chair.Towed = false;
            }
            hSheet.Apply();
            File.WriteAllBytes(Path.Combine(Options.Get("essai"), "grosplan_assistance.jpg"), hSheet.EncodeToJPG(90));
            UnityEngine.Object.Destroy(hSheet);
            UnityEngine.Object.Destroy(helperO);
            UnityEngine.Object.Destroy(o);
            UnityEngine.Object.Destroy(rt);
        }
    }
}
