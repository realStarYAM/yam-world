#if YAM_VROID
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Pixiv.VroidSdk;
using Pixiv.VroidSdk.Api;
using Pixiv.VroidSdk.Api.DataModel;
using Pixiv.VroidSdk.Browser;
using Pixiv.VroidSdk.Cache;
using Pixiv.VroidSdk.Cache.DataModel;
using Pixiv.VroidSdk.Cache.Migrate;
using Pixiv.VroidSdk.IO;
using Pixiv.VroidSdk.Oauth;
using Pixiv.VroidSdk.Unity.Crypt;
using UnityEngine;

namespace Yam
{
    /// Relie YAM World au SDK officiel de VRoid Hub (0.5.2). Compilé seulement quand le SDK est installé : voir SdkVroid (Editor).
    /// Le SDK se charge de la connexion, des téléchargements et du cache chiffré. YAM World lit le VRM avec son propre lecteur.
    public class VroidSdkPont : IHub
    {
        public const string Resource = "vroid_credential";
        const int Page = 20;
        ISdkConfig _config;
        Client _client;
        DefaultApi _api;
        ModelDataCache _cache;
        IManualCodeRegistrable _browser;
        TaskCompletionSource<bool> _login;
        string _me = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Start() => VroidHub.Source = new VroidSdkPont();

        public VroidSdkPont()
        {
            var json = Resources.Load<TextAsset>(Resource)?.text;
#if UNITY_EDITOR
            foreach (var f in new[] { "Prive/credential.json.bytes", "Prive/credential.json" }) if (json == null && File.Exists(f)) json = File.ReadAllText(f);
#endif
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                ISdkConfig config;
                if (Application.platform == RuntimePlatform.LinuxPlayer)
                {
                    // Le SDK ne prévoit pas de retour automatique sur Linux : pixiv affiche un code à recopier.
                    var c = Pixiv.VroidSdk.Oauth.DataModel.Credential.FromJson(json);
                    c.RedirectUri = "urn:ietf:wg:oauth:2.0:oob";
                    config = new Pixiv.VroidSdk.Unity.Environments.DefaultConfig(c);
                }
                else config = OauthProvider.CreateSdkConfig(json);
                if (string.IsNullOrEmpty(config.Credential?.ApplicationId)) throw new FormatException();
                _client = OauthProvider.CreateOauthClient(config, SynchronizationContext.Current);
                _api = new DefaultApi(_client);
                _config = config;
            }
            catch (Exception e) { Debug.LogError("VRoid Hub : identifiants illisibles (" + e.GetType().Name + ")."); } // jamais leur contenu
        }

        public bool Configured => _config != null;
        public bool Saved => Configured && _client.IsAccountFileExist();
        public bool Manual => Configured && _config.IsManualLogin;

        // --- Compte ----------------------------------------------------------------------------------------

        public async Task<string> Login()
        {
            for (int k = 0; ; k++)
            {
                if (!Saved) await Browse();
                try
                {
                    var a = await Ask<Account>(_api.GetAccount);
                    _me = a.user_detail?.user?.id ?? "";
                    return a.user_detail?.user?.name ?? "";
                }
                catch (HubErreur e) when (e.Expired && k == 0) { _client.ReleaseAuthorizedAccount(); }
            }
        }

        Task Browse()
        {
            // Le SDK écoute encore : la page est seulement rouverte.
            if (_login != null && !_login.Task.IsCompleted && _browser is Navigateur again && again.Reopen()) return _login.Task;
            var t = _login = new TaskCompletionSource<bool>();
            _browser = new Navigateur(_client.State, _config.Credential.AndroidUrlScheme, Application.platform == RuntimePlatform.Android ? null : BrowserProvider.Create(_client, _config));
            _client.Login(_browser, _ => t.TrySetResult(true), e => t.TrySetException(new HubErreur(e is RegisterCodeCancelException ? "Connexion annulée." : "La connexion à VRoid Hub n'a pas abouti.")));
            return t.Task;
        }

        public void Code(string code) => _browser?.OnRegisterCode(code.Trim());

        public void Logout()
        {
            if (!Configured) return;
            _client.ReleaseAuthorizedAccount();
            _me = "";
        }

        /// Page de connexion : celle du SDK, sauf sur Android où le lien de retour est reçu par Unity,
        /// sans l'activité Java du SDK ni la bibliothèque qu'elle fait télécharger.
        class Navigateur : IManualCodeRegistrable
        {
            readonly string _state, _back;
            readonly IManualCodeRegistrable _sdk;
            string _url;
            Action<string> _ok;

            public Navigateur(string state, string back, IManualCodeRegistrable sdk) { _state = state; _back = back ?? ""; _sdk = sdk; }

            public void OpenBrowserWindow(string url, Action<string> onCode, Action<Exception> onFailed)
            {
                _url = url;
                _ok = onCode;
                if (_sdk != null) { _sdk.OpenBrowserWindow(url, onCode, onFailed); return; }
                Application.deepLinkActivated -= Back;
                Application.deepLinkActivated += Back;
                Application.OpenURL(url);
            }

            public bool Reopen()
            {
                if (_url == null || Application.platform == RuntimePlatform.IPhonePlayer) return false;
                Application.OpenURL(_url);
                return true;
            }

            void Back(string url)
            {
                var code = VroidHub.CodeFrom(url, _back, _state);
                if (code == "") return; // lien d'une autre application ou d'une demande précédente
                Application.deepLinkActivated -= Back;
                _ok?.Invoke(code);
            }

            public void OnRegisterCode(string code) { if (_sdk != null) _sdk.OnRegisterCode(code); else _ok?.Invoke(code); }
            public void CleanUp() { Application.deepLinkActivated -= Back; _sdk?.CleanUp(); }
        }

        // --- Demandes ----------------------------------------------------------------------------------------

        static Task<T> Ask<T>(Action<Action<T>, Action<ApiErrorFormat>> call)
        {
            var t = new TaskCompletionSource<T>();
            call(r => t.TrySetResult(r), e => t.TrySetException(Error(e)));
            return t.Task;
        }

        static HubErreur Error(ApiErrorFormat e)
        {
            var code = (e?.code ?? "").ToUpperInvariant();
            Debug.LogWarning("VRoid Hub : réponse " + code);
            if (code.Contains("AUTHORIZED")) return new HubErreur("La connexion à VRoid Hub a expiré. Reconnectez-vous.", true);
            if (code.Contains("TOO_MANY") || code.Contains("RATE") || code.Contains("429")) return new HubErreur("VRoid Hub reçoit trop de demandes. Réessayez dans quelques minutes.");
            if (code.Contains("NOT_FOUND")) return new HubErreur("Cet avatar n'est plus disponible sur VRoid Hub.");
            if (code.Contains("FORBIDDEN") || code.Contains("LICENSE") || code.Contains("PERMISSION")) return new HubErreur("VRoid Hub n'autorise pas cet avatar dans YAM World.");
            return new HubErreur(Application.internetReachability == NetworkReachability.NotReachable ? "Pas de connexion Internet." : "VRoid Hub ne répond pas. Réessayez plus tard.");
        }

        public async Task<(List<ModeleHub> Models, object Next)> List(string which, object next)
        {
            var (list, links) = await Ask<(List<CharacterModel>, ApiLinksFormat)>((ok, no) =>
            {
                void Got(List<CharacterModel> l, ApiLinksFormat k) => ok((l, k));
                if (next is ApiLink link) link.RequestLink<List<CharacterModel>>(Got, no);
                else if (which == "miens") _api.GetAccountCharacterModels(Page, Got, no);
                else _api.GetHearts(Page, Got, no);
            });
            return ((list ?? new List<CharacterModel>()).Select(Read).ToList(), string.IsNullOrEmpty(links?.next?.href) ? null : links.next);
        }

        public async Task<ModeleHub> Find(string id) => Read((await Ask<CharacterModelDetail>((ok, no) => _api.GetCharacterModels(id, ok, no))).character_model);

        public Task<byte[]> Bytes(ModeleHub m, Action<float> progress)
        {
            // Une réponse du réseau arrive toujours plus tard : une erreur immédiate et sans code vient de la copie locale.
            var t = new TaskCompletionSource<byte[]>();
            bool now = true;
            var broken = new HubErreur("L'avatar gardé sur cet appareil est illisible. Touchez « Libérer l'espace », puis réessayez.", local: true);
            try
            {
                var c = _cache ??= Open();
                c.Fetch((CharacterModel)m.Raw, r => t.TrySetResult(r), progress, e => t.TrySetException(now && string.IsNullOrEmpty(e?.code) ? broken : Error(e)));
            }
            catch (Exception e)
            {
                Debug.LogWarning("VRoid Hub : copie locale (" + e.GetType().Name + ")");
                t.TrySetException(broken);
            }
            now = false;
            return t.Task;
        }

        // --- Cache du SDK : fichiers chiffrés, en nombre limité ----------------------------------------------------

        string Folder => Path.Combine(Application.temporaryCachePath, _config.BaseDirectoryName);

        ModelDataCache Open()
        {
            const string key = "yam-vroid-cache";
            var pass = PlayerPrefs.GetString(key, "");
            if (pass == "")
            {
                var b = new byte[24];
                using (var r = System.Security.Cryptography.RandomNumberGenerator.Create()) r.GetBytes(b);
                PlayerPrefs.SetString(key, pass = Convert.ToBase64String(b));
                PlayerPrefs.Save();
            }
            return new ModelDataCache(_api, new CharacterModelVersionCacheFile(Path.Combine(Folder, "character_model_version_cache_files"), new UnityFileCryptor(pass)),
                DownloadLicenseCacheStorage.Load(Path.Combine(Folder, _config.SymbolPrefix + "_download_license_cache"), VroidHub.Kept), new LegacyCacheMigrator(_config.SymbolPrefix, Application.persistentDataPath));
        }

        public void Clear()
        {
            if (!Configured) return;
            try { (_cache ??= Open()).DeleteStorage(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("VRoid Hub : cache non vidé (" + e.GetType().Name + ")."); }
        }

        public void Repair()
        {
            Clear();
            _cache = null;
            // Le SDK n'efface que les fichiers qu'il reconnaît.
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning("VRoid Hub : cache non vidé (" + e.GetType().Name + ")."); }
        }

        // --- Fiche et conditions -------------------------------------------------------------------------------------

        ModeleHub Read(CharacterModel c)
        {
            var user = c.character?.user;
            var m = new ModeleHub
            {
                Raw = c, Id = c.id ?? "", Author = user?.name ?? "", Mine = _me != "" && user?.id == _me, Shared = c.is_other_users_available || c.is_downloadable,
                Adult = c.age_limit != null && (c.age_limit.is_adult || c.age_limit.is_r18 || c.age_limit.is_r15),
                Name = !string.IsNullOrEmpty(c.name) ? c.name : c.character?.name ?? "", Thumb = c.portrait_image?.sq300?.url ?? c.portrait_image?.original?.url ?? "",
            };
            if (!string.IsNullOrEmpty(c.character?.id)) m.Page = $"https://hub.vroid.com/en/characters/{c.character.id}/models/{m.Id}";
            var meta = c.latest_character_model_version?.vrm_meta;
            void Term(string label, EnumLicense v, bool credit = false) => m.Terms.Add((label, credit ? VroidHub.Value(v.ToString(), true) : VroidHub.Value(v.ToString())));
            if (meta?.vrm10 != null)
            {
                m.Format = "VRM 1.0";
                var l = new CharacterLicenseVRM10(meta);
                m.AsAvatar = Ok(l.WhatCanUseAvatarByOtherUser());
                m.Credit = l.WhatShowCredit() != EnumLicense.noneed;
                Term("Utilisation comme avatar par d'autres personnes", l.WhatCanUseAvatarByOtherUser());
                Term("Expressions violentes", l.WhatCanUseViolence());
                Term("Expressions sexuelles", l.WhatCanUseSexuality());
                Term("Usage religieux ou politique", l.WhatCanUseReligionOrPolitical());
                Term("Usage antisocial ou haineux", l.WhatCanUseAntisocialOrHatred());
                Term("Usage commercial par une entreprise", l.WhatCanUseCorporate());
                Term("Usage commercial par un particulier", l.WhatCanUseCommercial());
                Term("Redistribution", l.WhatRedistribution());
                Term("Modification", l.WhatModification());
                Term("Redistribution après modification", l.WhatCanRedistributeModified());
                Term("Mention de l'auteur", l.WhatShowCredit(), true);
            }
            else
            {
                m.Format = "VRM 0.x";
                var l = c.license;
                if (l == null) return m;
                m.AsAvatar = Ok(l.WhatCanUseAvatar());
                m.Credit = l.WhatShowCredit() != EnumLicense.noneed;
                Term("Utilisation comme avatar", l.WhatCanUseAvatar());
                Term("Expressions violentes", l.WhatCanUseViolence());
                Term("Expressions sexuelles", l.WhatCanUseSexuality());
                Term("Usage commercial par une entreprise", l.WhatCanUseCorporateCommercial());
                Term("Usage commercial par un particulier", l.WhatCanUsePersonalCommercial());
                Term("Redistribution", l.WhatRedistribution());
                Term("Modification", l.WhatModification());
                Term("Mention de l'auteur", l.WhatShowCredit(), true);
            }
            return m;
        }

        static string Ok(EnumLicense v) => v == EnumLicense.ok ? "ok" : v == EnumLicense.ng ? "ng" : "";
    }
}
#endif
