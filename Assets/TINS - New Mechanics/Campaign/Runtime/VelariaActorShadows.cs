using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TINS.Campaign
{
    // Redraw only the moving silhouettes. The much larger scenery pass stays baked.
    internal sealed class VelariaActorShadows : System.IDisposable
    {
        private static readonly int MaskId = Shader.PropertyToID("_VelariaActorShadows");
        private static readonly int MapId = Shader.PropertyToID("_VelariaActorMap");
        private static readonly int CastId = Shader.PropertyToID("_VelariaCast");
        private static readonly int StrengthId = Shader.PropertyToID("_VelariaCastStrength");

        private readonly struct Actor
        {
            public readonly SpriteRenderer body;
            public readonly Transform feet;
            public readonly EnemyHealth enemy;

            public Actor(Transform root, EnemyHealth enemy = null)
            {
                this.enemy = enemy;
                body = root.GetComponent<SpriteRenderer>();
                // Animated frames have different transparent margins, especially the boss.
                feet = root.Find(enemy ? "Sombra" : "Player Shadow & walk fx");
            }
        }

        private readonly Scene scene;
        private readonly CommandBuffer commands = new() { name = "Velária - silhuetas" };
        private readonly RenderTexture mask;
        private readonly Vector4 bounds;
        private readonly Material material;
        private readonly int pass;
        private readonly List<Actor> enemies = new(32);
        private Actor hero, partner;

        internal VelariaActorShadows(Scene scene, Material material, Vector4 bounds, int size)
        {
            this.scene = scene;
            this.material = material;
            this.bounds = bounds;
            pass = material.FindPass("VelariaActorShadow");
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            mask = new RenderTexture(size, size, 0, format, RenderTextureReadWrite.Linear)
            {
                name = "Velária - sombras dos personagens", hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            if (Application.isPlaying)
                EnemyHealth.CampaignActivated += Track;
            else
            {
                // The Scene view has no mission or spawner to announce actors.
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var enemy in root.GetComponentsInChildren<EnemyHealth>()) Track(enemy);
            }
        }

        private void Track(EnemyHealth enemy)
        {
            if (enemy.gameObject.scene != scene) return;
            // A pool can reuse an enemy before the next LateUpdate.
            foreach (var actor in enemies)
                if (actor.enemy == enemy) return;
            var caster = new Actor(enemy.transform, enemy);
            if (Application.isPlaying && caster.body) caster.body.sortingLayerName = "Player";
            enemies.Add(caster);
        }

        internal void Render(MaterialPropertyBlock block, Transform player, Vector2 center, float radius, float penumbra)
        {
            if (pass < 0) return;
            if (player && (!hero.body || hero.body.transform != player)) hero = new Actor(player);
            if (!mask.IsCreated()) mask.Create();
            commands.Clear();
            commands.SetRenderTarget(mask);
            commands.ClearRenderTarget(false, true, Color.clear);
            commands.SetGlobalVector(MapId, bounds);
            if (player) Project(hero, center, radius, penumbra);
            var duo = CampaignMissionRuntime.Active?.Duo;
            if (duo && duo.Guest)
            {
                if (!partner.body) partner = new Actor(duo.Guest.transform);
                Project(partner, center, radius, penumbra);
            }
            for (int i = enemies.Count - 1; i >= 0; --i)
            {
                var actor = enemies[i];
                if (!actor.enemy || !actor.enemy.isActiveAndEnabled)
                {
                    enemies.RemoveAt(i);
                    continue;
                }
                if (!Application.isPlaying || actor.enemy.currentHealth > 0f)
                    Project(actor, center, radius, penumbra);
            }
            Graphics.ExecuteCommandBuffer(commands);
            block.SetTexture(MaskId, mask);
        }

        private void Project(Actor actor, Vector2 center, float radius, float penumbra)
        {
            var body = actor.body;
            if (!body || !body.enabled || !body.sprite || body.forceRenderingOff || !body.gameObject.activeInHierarchy) return;
            // Extraction disables the ground contact before lifting the player.
            if (actor.feet && !actor.feet.gameObject.activeInHierarchy) return;
            Vector2 foot = actor.feet ? actor.feet.position : body.transform.position;
            Vector2 offset = foot - center;
            float distance = offset.magnitude;
            if (distance < .05f || distance >= radius + penumbra) return;

            // Short under the sphere, with a finite stretch far away. Keep the
            // silhouette attached to the feet even as the light radius grows.
            Vector2 cast = offset * (2f / (3.2f + distance));
            float weight = Mathf.InverseLerp(radius + penumbra, radius, distance);
            commands.SetGlobalVector(CastId, new Vector4(foot.x, foot.y, cast.x, cast.y));
            commands.SetGlobalFloat(StrengthId, .4f * body.color.a * weight);
            commands.DrawRenderer(body, material, 0, pass);
        }

        public void Dispose()
        {
            EnemyHealth.CampaignActivated -= Track;
            commands.Release();
            mask.Release();
            if (Application.isPlaying) Object.Destroy(mask);
            else Object.DestroyImmediate(mask);
        }
    }
}
