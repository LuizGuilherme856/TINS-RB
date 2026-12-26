using UnityEngine;

namespace TINS.Campaign
{
    // Opt-in Windows development smoke test. Only the guest generates input.
    // Each peer independently checks the live components after commands traverse the link.
    internal sealed class AvenueProbe
    {
        private readonly Health guest;
        private readonly CampaignMissionRuntime mission;
        private readonly double born = Time.realtimeSinceStartupAsDouble;
        private double start = -1;
        private Vector2 origin;
        private int ammo, uses, mostEnemies, rendered, step, nextLog;
        private bool fired, flashed, completed, captured, interruption, recovered;
        private int firstAmmo;
        // Drop only P2's outgoing datagrams. Both peers must see the host freeze and subsequently resume.
        internal bool DropInput => start >= 0 && Elapsed >= 6 && Elapsed < 9.5;
        private float moved;
        private bool audioOk = true;

        private static bool CheckAudio()
        {
            int legacy = 0;
            foreach (var source in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (source.clip && source.clip.name == "baixo" && (source.playOnAwake || source.isPlaying)) legacy++;
            int scores = Object.FindObjectsByType<PixelVoidMusic>(FindObjectsSortMode.None).Length;
            Debug.Log($"[Avenue] legacy={legacy} scores={scores} listener={AudioListener.volume:F2}");
            return legacy == 0 && scores == (AvenueLink.Viewer && !AvenueLink.SeparateAudio ? 0 : 1) && AudioListener.volume == 0;
        }

        private static void CaptureWorld()
        {
            var camera = Camera.main;
            var path = Application.consoleLogPath;
            if (!camera || string.IsNullOrEmpty(path)) return;
            // Hidden DX windows can have an empty backbuffer. Render the mission camera offscreen.
            var target = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32);
            var originalTarget = camera.targetTexture;
            var active = RenderTexture.active;
            var pixels = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                System.IO.File.WriteAllBytes(System.IO.Path.ChangeExtension(path, ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = originalTarget;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }
        private double Elapsed => Time.realtimeSinceStartupAsDouble - start;

        internal AvenueProbe(CampaignMissionRuntime owner, Health player)
        {
            mission = owner;
            guest = player;
        }

        internal AvenueCommands Sample(bool connected, bool ready)
        {
            if (!connected || !ready || start < 0) return default;
            double t = Elapsed;
            AvenueButtons press = 0;
            if (step == 0 && t > .7) { press = AvenueButtons.Fire; step++; }
            else if (step == 1 && t > 1.6) { press = AvenueButtons.Flash; step++; }
            else if (step == 2 && t > 2.6) { press = AvenueButtons.Fire; step++; }
            else if (step == 3 && t > 3.4) { press = AvenueButtons.Flash; step++; }
            return new AvenueCommands(t > .3 && t < 1.1 ? Vector2.down : Vector2.zero,
                Vector2.right, press, press & AvenueButtons.Fire);
        }

        internal void Check(AvenueLink link, AvenueReplica replica)
        {
            if (completed) return;
            double age = Time.realtimeSinceStartupAsDouble - born;
            var gun = guest.GetComponentInChildren<GunManager>(true).Ammo;
            var charges = guest.GetComponent<BeamMeleeUsesManager>();
            if (link.Connected && replica.Ready && !replica.Paused && gun != null && start < 0)
            {
                origin = guest.transform.position;
                firstAmmo = mission.SpawnPlayer.GetComponentInChildren<GunManager>(true).Ammo.Rounds;
                ammo = gun.Rounds;
                uses = charges.UsesRemaining;
                start = Time.realtimeSinceStartupAsDouble;
                Debug.Log($"[Avenue] ready P2={origin} ammo={ammo} flash={uses} core={mission.CoreLife}");
            }
            if (start >= 0 && gun != null)
            {
                moved = Mathf.Max(moved, Vector2.Distance(origin, guest.transform.position));
                fired |= gun.Rounds < ammo;
                flashed |= charges.UsesRemaining < uses;
                mostEnemies = Mathf.Max(mostEnemies, replica.Enemies);
                rendered = Mathf.Max(rendered, replica.RenderedEnemies);
                if (!captured && Elapsed > 4.5)
                {
                    captured = true;
                    CaptureWorld();
                }
                if (Elapsed >= 7 && replica.Paused) interruption = true;
                if (interruption && !replica.Paused && link.Connected) recovered = true;
            }
            bool done = start >= 0 && Elapsed > (AvenueLink.Viewer ? 12 : 13);
            if (age > nextLog || done)
            {
                audioOk &= CheckAudio();
                Debug.Log($"[Avenue] age={age:F1} packets={link.Packets} linked={link.Connected} ready={replica.Ready} paused={replica.Paused} P2={guest.transform.position} ammo={gun?.Rounds} flash={charges.UsesRemaining} enemies={replica.Enemies} rendered={replica.RenderedEnemies}");
                nextLog += 2;
            }
            if (!done && age < 55) return;
            bool independent = mission.SpawnPlayer.GetComponentInChildren<GunManager>(true).Ammo?.Rounds == firstAmmo;
            bool ok = done && audioOk && independent && recovered && link.Packets >= 30 && moved > .25f && fired && flashed && mostEnemies > 0
                && (!AvenueLink.Viewer || rendered > 0);
            completed = true;
            Debug.Log($"[Avenue] {(ok ? "PASS" : "FAIL")} packets={link.Packets} moved={moved:F2} shot={fired} flash={flashed} enemies={mostEnemies} rendered={rendered} P1unchanged={independent} reconnected={recovered} audio={audioOk}");
            Application.Quit(ok ? 0 : 1);
        }
    }
}
