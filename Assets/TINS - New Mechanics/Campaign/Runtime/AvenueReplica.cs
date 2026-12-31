using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TINS.Campaign
{
    // The second process owns presentation only. Static scenery comes from the same scene.
    // Complete frames can be skipped without losing a spawn or leaving a dead enemy behind.
    internal sealed class AvenueReplica
    {
        private readonly CampaignMissionRuntime mission;
        private readonly Health first, second;
        private readonly Dictionary<Sprite, uint> keys = new();
        private readonly Dictionary<uint, Sprite> art = new();
        private readonly List<SpriteRenderer> pool = new();
        private readonly List<SpriteRenderer> visible = new();
        private readonly Light2D[] cones = new Light2D[2];
        private Camera camera;
        private Vector3 eye;
        private float size;
        private bool initialized;
        private const int MaxSprites = 512;
        private const int SpriteSize = 36;
        private const int PlayerSize = 38;
        private const int ConeSize = 32;
        private const int MissionSize = 35;
        private const int BeaconSize = 4 * sizeof(float);
        private CampaignExtractionBeam remoteBeam;
        internal int FirstBag { get; private set; }
        internal int SecondBag { get; private set; }
        internal bool Ready { get; private set; }
        internal bool Paused { get; private set; }
        internal bool Extracting { get; private set; }
        internal float Rescue { get; private set; }
        internal int Enemies { get; private set; }
        internal int RenderedEnemies { get; private set; }

        internal AvenueReplica(CampaignMissionRuntime owner, Health a, Health b)
        {
            mission = owner;
            first = a;
            second = b;
        }

        private uint Key(Sprite sprite)
        {
            if (!sprite) return 0;
            if (keys.TryGetValue(sprite, out uint key)) return key;
            key = 2166136261;
            foreach (char c in sprite.texture.name + "/" + sprite.name)
                key = unchecked((key ^ c) * 16777619);
            keys[sprite] = key;
            return key;
        }

        private void Collect<T>() where T : Component
        {
            foreach (var item in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (visible.Count == MaxSprites) break;
                var renderer = item.GetComponentInChildren<SpriteRenderer>();
                if (renderer && renderer.enabled && renderer.sprite) visible.Add(renderer);
            }
        }

        internal void Send(BinaryWriter w)
        {
            if (!camera) camera = Camera.main;
            Ready = mission.FurnaceReady;
            Paused = Time.timeScale <= 0 || mission.ChoosingBonus;
            w.Write(Ready);
            w.Write(Paused);
            var beam = mission.Extraction;
            // 0 = combat, 1 = original beacon-only frame, 2 = beam phase appended after the sprites.
            w.Write((byte)(beam ? 2 : 0));
            w.Write(mission.Duo.RescueProgress);
            w.Write(camera.transform.position.x);
            w.Write(camera.transform.position.y);
            w.Write(camera.orthographicSize);
            w.Write(mission.SoulsCollected);
            w.Write(mission.SoulsDelivered);
            w.Write(mission.CoreLife);
            w.Write(mission.TowerLight.Radius);
            WritePlayer(w, first);
            WritePlayer(w, second);
            visible.Clear();
            Collect<EnemyHealth>();
            Enemies = visible.Count;
            Collect<BulletStats>();
            Collect<BlueCrystalPickup>();
            w.Write((ushort)Enemies);
            w.Write((ushort)visible.Count);
            foreach (var sprite in visible)
            {
                var t = sprite.transform;
                w.Write(Key(sprite.sprite));
                w.Write(t.position.x);
                w.Write(t.position.y);
                w.Write(t.eulerAngles.z);
                w.Write(t.lossyScale.x);
                w.Write(t.lossyScale.y);
                w.Write(sprite.sortingLayerID);
                w.Write((short)sprite.sortingOrder);
                w.Write(sprite.flipX);
                w.Write(sprite.flipY);
                Color32 tint = sprite.color;
                w.Write(tint.r);
                w.Write(tint.g);
                w.Write(tint.b);
                w.Write(tint.a);
            }
            if (beam)
            {
                w.Write(beam.transform.position.x);
                w.Write(beam.transform.position.y);
                w.Write(beam.Age);
                w.Write(beam.LiftTime);
            }
        }

        private void WritePlayer(BinaryWriter w, Health actor)
        {
            var charges = actor.GetComponent<BeamMeleeUsesManager>();
            var sprite = actor.GetComponent<SpriteRenderer>();
            w.Write(actor.transform.position.x);
            w.Write(actor.transform.position.y);
            w.Write(actor.GetComponent<PlayerInputHandler>().GetAimAngle());
            w.Write(actor.GetCurrentHealth());
            w.Write(actor.GetComponentInChildren<GunManager>(true).Ammo?.Rounds ?? 0);
            w.Write(actor.GetComponent<BlueCrystalInventory>().Count);
            w.Write(charges.UsesRemaining);
            w.Write(charges.RechargeProgress);
            w.Write(Key(sprite.sprite));
            w.Write(sprite.flipX);
            var cone = actor.GetComponent<BeamMeleeAttack>().CurrentCone;
            w.Write(cone != null);
            if (!cone) return;
            w.Write(cone.transform.position.x);
            w.Write(cone.transform.position.y);
            w.Write(cone.transform.eulerAngles.z);
            w.Write(cone.pointLightOuterRadius);
            w.Write(cone.pointLightInnerRadius);
            w.Write(cone.pointLightOuterAngle);
            w.Write(cone.pointLightInnerAngle);
            w.Write(cone.intensity);
        }

        private void Prepare()
        {
            initialized = true;
            camera = Camera.main;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            if (brain) brain.enabled = false;
            var controller = camera.GetComponentInParent<CameraController>();
            if (controller) controller.enabled = false;
            foreach (var actor in new[] { first, second })
            {
                // World time is frozen on the guest, so a local trail would never expire.
                foreach (var trail in actor.GetComponentsInChildren<TrailRenderer>(true))
                {
                    trail.emitting = false;
                    trail.Clear();
                }
                actor.GetComponent<Rigidbody2D>().simulated = false;
                var animator = actor.GetComponent<Animator>();
                if (animator) animator.enabled = false;
            }
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
                if (s && s.texture) art[Key(s)] = s;
        }

        // Reject incomplete or malformed frames before applying any part of them to the scene.
        private static bool HasCompleteFrame(BinaryReader r)
        {
            var stream = r.BaseStream;
            var start = stream.Position;
            if (stream.Length - start < MissionSize + 2 * PlayerSize + 4) return false;
            stream.Position += 2;
            byte phase = r.ReadByte();
            if (phase > 2) return false;
            stream.Position = start + MissionSize;
            for (int i = 0; i < 2; i++)
            {
                stream.Position += PlayerSize - 1;
                if (stream.Position >= stream.Length) return false;
                if (r.ReadBoolean()) stream.Position += ConeSize;
            }
            if (stream.Position + 4 > stream.Length) return false;
            int enemies = r.ReadUInt16(), count = r.ReadUInt16();
            bool valid = enemies <= count && count <= MaxSprites &&
                stream.Length - stream.Position == count * SpriteSize + (phase == 2 ? BeaconSize : 0);
            if (valid && phase == 2)
            {
                stream.Position += count * SpriteSize;
                float x = r.ReadSingle(), y = r.ReadSingle(), age = r.ReadSingle(), lift = r.ReadSingle();
                valid = float.IsFinite(x) && float.IsFinite(y) && age >= 0 && age < int.MaxValue / 24f &&
                    (lift == -1 || (lift >= 0 && lift <= CampaignExtractionBeam.Departure));
            }
            stream.Position = start;
            return valid;
        }

        internal bool Receive(BinaryReader r)
        {
            if (!HasCompleteFrame(r)) return false;
            if (!initialized) Prepare();
            Ready = r.ReadBoolean();
            Paused = r.ReadBoolean();
            byte phase = r.ReadByte();
            Extracting = phase != 0;
            Rescue = r.ReadSingle();
            eye = new Vector3(r.ReadSingle(), r.ReadSingle(), camera.transform.position.z);
            size = r.ReadSingle();
            mission.SyncViewer(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadSingle());
            FirstBag = ReadPlayer(r, first, 0);
            SecondBag = ReadPlayer(r, second, 1);
            Enemies = r.ReadUInt16();
            int count = r.ReadUInt16();
            RenderedEnemies = 0;
            while (pool.Count < count)
                pool.Add(new GameObject("Avenue remote sprite").AddComponent<SpriteRenderer>());
            for (int i = 0; i < count; i++)
            {
                var renderer = pool[i];
                renderer.enabled = art.TryGetValue(r.ReadUInt32(), out var sprite);
                renderer.sprite = sprite;
                if (i < Enemies && sprite) RenderedEnemies++;
                var position = new Vector3(r.ReadSingle(), r.ReadSingle(), 0);
                renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, r.ReadSingle()));
                renderer.transform.localScale = new Vector3(r.ReadSingle(), r.ReadSingle(), 1);
                renderer.sortingLayerID = r.ReadInt32();
                renderer.sortingOrder = r.ReadInt16();
                renderer.flipX = r.ReadBoolean();
                renderer.flipY = r.ReadBoolean();
                renderer.color = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            }
            for (int i = count; i < pool.Count; i++) pool[i].enabled = false;
            if (phase == 2)
            {
                var point = new Vector3(r.ReadSingle(), r.ReadSingle());
                float age = r.ReadSingle(), lift = r.ReadSingle();
                if (!remoteBeam) remoteBeam = CampaignExtractionBeam.Create(point, 1, remote: true);
                remoteBeam.Sync(age, lift, first, second);
            }
            return true;
        }

        private int ReadPlayer(BinaryReader r, Health actor, int slot)
        {
            actor.transform.position = new Vector3(r.ReadSingle(), r.ReadSingle(), actor.transform.position.z);
            actor.GetComponent<PlayerInputHandler>().SyncSeatAngle(r.ReadSingle());
            actor.SetCurrentHealth(r.ReadSingle());
            int rounds = r.ReadInt32();
            var ammo = actor.GetComponentInChildren<GunManager>(true).Ammo;
            if (ammo != null && ammo.Rounds != rounds) ammo.SetRounds(rounds);
            int carried = r.ReadInt32();
            actor.GetComponent<BeamMeleeUsesManager>().SyncCharges(r.ReadInt32(), r.ReadSingle());
            var renderer = actor.GetComponent<SpriteRenderer>();
            if (art.TryGetValue(r.ReadUInt32(), out var sprite)) renderer.sprite = sprite;
            renderer.flipX = r.ReadBoolean();
            renderer.color = (slot == 0 ? Color.white : ShipCrew.Tint) * (actor.IsAlive() ? 1f : .55f);
            bool lit = r.ReadBoolean();
            if (lit && !cones[slot])
                cones[slot] = Object.Instantiate(FlashData.Shared.coneLightPrefab).GetComponent<Light2D>();
            var cone = cones[slot];
            if (cone) cone.enabled = lit;
            if (!lit) return carried;
            cone.transform.position = new Vector3(r.ReadSingle(), r.ReadSingle(), 0);
            cone.transform.rotation = Quaternion.Euler(0, 0, r.ReadSingle());
            cone.pointLightOuterRadius = r.ReadSingle();
            cone.pointLightInnerRadius = r.ReadSingle();
            cone.pointLightOuterAngle = r.ReadSingle();
            cone.pointLightInnerAngle = r.ReadSingle();
            cone.intensity = r.ReadSingle();
            return carried;
        }

        internal void Display()
        {
            Time.timeScale = 0;
            if (!camera || size <= 0) return;
            camera.transform.position = eye;
            camera.orthographicSize = size;
        }

        internal void Dispose()
        {
            if (remoteBeam) Object.Destroy(remoteBeam.gameObject);
            foreach (var renderer in pool) if (renderer) Object.Destroy(renderer.gameObject);
            foreach (var cone in cones) if (cone) Object.Destroy(cone.gameObject);
        }
    }
}
