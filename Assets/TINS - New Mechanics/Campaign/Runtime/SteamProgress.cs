using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_STANDALONE_WIN
using Steamworks;
#endif

namespace TINS.Campaign
{
    // A successful SetAchievement only updates the Steam client's local cache.
    // Keep the batch until StoreStats succeeds, including retries after a lost callback.
    internal sealed class SteamAchievementQueue
    {
        private readonly HashSet<string> pending = new();
        private readonly HashSet<string> confirmed = new();
        private readonly List<string> sent = new();
        private float retryAt;
        private bool dirty;
        internal bool Awaiting { get; private set; }
        internal int Count => pending.Count;

        internal void Enqueue(CampaignAchievements book)
        {
            foreach (var goal in CampaignAchievements.All)
            {
                if (!book.Earned(goal)) continue;
                string key = SteamProgress.ApiName(goal.id);
                if (!confirmed.Contains(key)) pending.Add(key);
            }
        }

        internal void Pump(float now, Func<string, bool?> read, Func<string, bool> unlock, Func<bool> store)
        {
            if (pending.Count == 0 || now < retryAt) return;
            Awaiting = false;
            sent.Clear();
            foreach (string id in pending)
            {
                bool? state = read(id);
                if (!state.HasValue) continue;
                if (!state.Value)
                {
                    if (!unlock(id)) continue;
                    dirty = true;
                }
                sent.Add(id);
            }
            retryAt = now + 120f;
            if (sent.Count == 0) return;
            if (dirty) Awaiting = store();
            else Complete();
        }

        internal void Acknowledge(bool success)
        {
            if (!Awaiting) return;
            Awaiting = false;
            if (success) Complete();
        }

        private void Complete()
        {
            dirty = false;
            foreach (string id in sent)
            {
                confirmed.Add(id);
                pending.Remove(id);
            }
            sent.Clear();
            if (pending.Count == 0) retryAt = 0;
        }
    }

    internal sealed class SteamProgress : MonoBehaviour
    {
        internal static string ApiName(string key) => "TINS_" + key.Replace('-', '_').ToUpperInvariant();
        private static SteamProgress active;
        private readonly SteamAchievementQueue queue = new();

        internal static void Submit(CampaignAchievements book)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return;
#endif
            if (active && book != null) active.queue.Enqueue(book);
        }

#if UNITY_STANDALONE_WIN
        private Callback<UserStatsStored_t> callback;
        private uint expected;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
            if (PlaytestSession.Isolated) return;
#endif
            if(Application.isEditor || Application.isBatchMode || CampaignEdition.Demo || active)return;
#if TINS_AUTOMATED && DEVELOPMENT_BUILD && !UNITY_EDITOR
            if (JourneyVerification.Enabled)return;
#endif
            var config=Resources.Load<TextAsset>("TinsSteamAppId");
            if (!config || !uint.TryParse(config.text.Trim(),out uint app) || app==0 || app==480)return;
            try
            {
                if(!SteamAPI.Init())return;
                if(SteamUtils.GetAppID().m_AppId!=app)
                {
                    SteamAPI.Shutdown();
                    return;
                }
                var host=new GameObject("TINS Steam");
                DontDestroyOnLoad(host);
                active=host.AddComponent<SteamProgress>();
                active.expected=app;
                active.callback=Callback<UserStatsStored_t>.Create(active.Stored);
            }
            catch(System.DllNotFoundException){Debug.LogWarning("Steam not installed. Local progress remains available.");}
            catch(System.EntryPointNotFoundException){Debug.LogWarning("Unsupported Steam runtime. Playing locally.");}
        }

        private void Update()
        {
            if (active != this) return;
            SteamAPI.RunCallbacks();
            if (queue.Count > 0 && SteamUser.BLoggedOn()) Flush(Time.unscaledTime);
        }

        private static bool? Read(string id) =>
            SteamUserStats.GetAchievement(id, out bool state) ? state : (bool?)null;

        private void Flush(float now) =>
            queue.Pump(now, Read, SteamUserStats.SetAchievement, SteamUserStats.StoreStats);

        private void Stored(UserStatsStored_t result)
        {
            if (result.m_nGameID == expected)
                queue.Acknowledge(result.m_eResult == EResult.k_EResultOK);
        }

        private void OnDestroy()
        {
            if (active != this) return;
            if (!queue.Awaiting && queue.Count > 0 && SteamUser.BLoggedOn()) Flush(float.MaxValue);
            callback?.Dispose();
            active = null;
            SteamAPI.Shutdown();
        }
#endif
    }
}
