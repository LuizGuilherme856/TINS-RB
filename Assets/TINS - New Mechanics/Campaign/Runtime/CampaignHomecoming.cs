using System.Collections;
using UnityEngine;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        private CampaignCat orange;
        private bool reunion;
        private bool CanPetOrange => orange != null && playerInput &&
            ((Vector2)playerInput.transform.position - orange.Position).sqrMagnitude < 2.56f;

        internal void LaunchSun()
        {
            if (launchingMission || CampaignMissionVignette.IsLoading || !SolarFinale.Ready(catalog, profile)) return;
            if (!Application.CanStreamedLevelBeLoaded(CampaignTravel.MissionScene))
            {
                OnMissionLoadFailed();
                return;
            }
            if (!SaveBeforeFlight()) return;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            CampaignTravel.QueueMission("sun");
            launchingMission = true;
            CampaignAudio.Request(CampaignCue.MissionStart);
            CampaignMissionVignette.LoadScene(CampaignTravel.MissionScene, Get("final.ready"));
        }

        private void StartHomecoming(BaseStationInteractable board)
        {
            if (!profile.logbook.sunFreed || CampaignEdition.Demo || !playerInput) return;
            Vector2 home = board ? (Vector2)board.transform.position + Vector2.down * 4.5f : (Vector2)playerInput.transform.position + Vector2.up * 2;
            orange = new CampaignCat(home, statusLabel, Get("cat.pet.cat"), "OrangeTabby");
            if (profile.logbook.epilogue) return;
            reunion = true;
            enteringShip = false;
            SetPlayerPaused(true);
            StartCoroutine(Sunrise());
        }

        private IEnumerator Sunrise()
        {
            while (CampaignMissionVignette.IsLoading) yield return null;
            var view = CampaignPanel.Open(Get("final.earth"), ReleaseRecords, true, 740, 398);
            if (view)
            {
                view.Label(Get("final.home"), 7, 23, 150);
                view.Choice(Get("ship.back"), -119, view.Close, primary: true);
                while (view) yield return null;
            }
            var sprite = planetWindow ? planetWindow.GetComponent<SpriteRenderer>() : null;
            if (sprite)
            {
                var rays = new GameObject("Sunrise").AddComponent<WorldSignal>();
                Vector2 p = sprite.bounds.center;
                float size = Mathf.Max(1, sprite.bounds.size.x);
                var star = rays.Draw(WorldSignal.Mark.Star, new Color(1, .79f, .38f), size, p);
                star.sortingLayerID = sprite.sortingLayerID;
                star.sortingOrder = sprite.sortingOrder - 1;
                for (float t = 0; t < 1; t += Time.deltaTime * .28f)
                {
                    star.transform.position = p + new Vector2(.48f, .3f) * size * Mathf.SmoothStep(0, 1, t);
                    sprite.color = Color.Lerp(new Color(.35f, .28f, .5f), Color.white, t);
                    yield return null;
                }
                sprite.color = Color.white;
            }
        }

        private void GreetOrange()
        {
            if (orange == null || !playerInput) return;
            orange.Face(playerInput.transform.position.x - orange.Position.x);
            orange.Animate(orange.Happy ? CampaignCat.Pose.Paw : CampaignCat.Pose.Idle2);
            orange.Prompt(CanPetOrange && !orange.Happy && !launchingMission && currentPanel == Panel.None && !CampaignPanel.Blocking);
        }

        private bool PetOrange()
        {
            if (!CanPetOrange || orange.Happy) return false;
            orange.Prompt(false);
            orange.Celebrate();
            CampaignAudio.Meow(.4f);
            CampaignAudio.Play(CampaignSound.CatPurr, .53f);
            if (reunion)
            {
                profile.logbook.epilogue = true;
                if (!profile.Save())
                {
                    profile.logbook.epilogue = false;
                    if (statusLabel) statusLabel.text = Get("save.error");
                    return true;
                }
                launchingMission = true;
                SetPlayerPaused(true);
                StartCoroutine(ClosingScene());
            }
            return true;
        }

        private IEnumerator ClosingScene()
        {
            var clip = Resources.Load<AudioClip>("Abertura/Musica");
            if (clip && catalog.missionMixer)
            {
                var groups = catalog.missionMixer.audioMixer.FindMatchingGroups("Music");
                foreach (var old in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    if (old.isPlaying && old.outputAudioMixerGroup && System.Array.IndexOf(groups, old.outputAudioMixerGroup) >= 0) old.Stop();
                var music = gameObject.AddComponent<AudioSource>();
                music.outputAudioMixerGroup = groups.Length > 0 ? groups[0] : catalog.missionMixer;
                music.spatialBlend = 0;
                music.clip = clip;
                music.Play();
                for (float t = 0; t < 6f; t += Time.unscaledDeltaTime)
                {
                    music.volume = Mathf.Clamp01(6f - t);
                    yield return null;
                }
            }
            else yield return new WaitForSecondsRealtime(3);
            CampaignMainMenu.EndingCredits = true;
            CampaignMissionVignette.LoadScene(CampaignMainMenu.TitleScene);
        }
    }
}
