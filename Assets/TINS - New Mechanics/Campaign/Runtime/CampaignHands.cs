using System;
using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // The hands and the weapon fire point rotate together under Aim.
    [DefaultExecutionOrder(950)]
    internal sealed class CampaignHands : MonoBehaviour
    {
        private const string Folder = "CampaignHands/";

        [Serializable] private class Sheet
        {
            public int[] frameSize, durationsMs, pivot, playerTopLeft, playerSize;
            public int columns, rows, periodMs;
        }

        private readonly Dictionary<GunData, (int row, Vector2 muzzle)> frames = new();
        private GunManager manager;
        private SpriteRenderer original, display;
        private Sprite[] idle, reload;
        private Sheet sheet;
        private int row = -1;
        private double started;
        private bool reloading;

        internal void Bind(GunManager source, GunData starter, CampaignCatalog catalog)
        {
            if (manager) return;
            manager = source;
            original = source.GetComponent<SpriteRenderer>();
            sheet = JsonUtility.FromJson<Sheet>(Resources.Load<TextAsset>(Folder + "recarga").text);
            var body = GetComponent<SpriteRenderer>().sprite;
            var ppu = body.pixelsPerUnit;
            // Barrel edge in idle frame pixels, measured from the top left of each 56x56 cell.
            frames[starter] = (6, new Vector2(37, 25));
            foreach (var skill in catalog.skills)
            {
                if (!skill || skill.effectType != CampaignSkillEffectType.WeaponUnlock) continue;
                var gun = skill.GetUnlockedWeapon();
                if (!gun) continue;
                switch (skill.id)
                {
                    case "weapon-laser-pistol":     frames[gun] = (0, new Vector2(39, 24.5f)); break;
                    case "weapon-fuzil":            frames[gun] = (1, new Vector2(46, 24.5f)); break;
                    case "weapon-auto-pistol":      frames[gun] = (2, new Vector2(42, 24.5f)); break;
                    case "weapon-simple-revolver":  frames[gun] = (3, new Vector2(44, 25)); break;
                    case "weapon-sawedoff-shotgun": frames[gun] = (4, new Vector2(43, 25)); break;
                    case "weapon-ww1-veteran":      frames[gun] = (5, new Vector2(50, 25.5f)); break;
                }
            }

            idle = Slice("repouso-duas-maos", sheet.rows, 1, ppu);
            reload = Slice("recarga-56x56", sheet.columns, sheet.rows, ppu);
            display = new GameObject("Mãos do piloto").AddComponent<SpriteRenderer>();
            display.transform.SetParent(source.transform.parent, false);
            // The per-item source pivots are already baked into the 56 px frames.
            // Convert the common top-left offset into the player's local coordinates.
            var offset = new Vector2(sheet.pivot[0] - sheet.playerTopLeft[0] - body.pivot.x,
                sheet.playerTopLeft[1] + sheet.playerSize[1] - body.pivot.y - sheet.pivot[1]);
            display.transform.localPosition = offset / ppu;
            display.sharedMaterial = original.sharedMaterial;
            display.sortingLayerID = original.sortingLayerID;
            manager.OnWeaponChange += Change;
            manager.OnStartReloading += StartReload;
            manager.OnFinishReload += EndReload;
            manager.OnCancelReloading += EndReload;
            Change();
        }

        private Sprite[] Slice(string file, int columns, int count, float ppu)
        {
            var texture = Resources.Load<Texture2D>(Folder + file);
            int width = sheet.frameSize[0], height = sheet.frameSize[1];
            var pivot = new Vector2((float)sheet.pivot[0] / width, 1f - (float)sheet.pivot[1] / height);
            var frames = new Sprite[columns * count];
            for (int i = 0; i < frames.Length; i++)
            {
                var rect = new Rect(i % columns * width, texture.height - (1 + i / columns) * height, width, height);
                frames[i] = Sprite.Create(texture, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                frames[i].name = $"{file} {i}";
            }
            return frames;
        }

        private void Change()
        {
            var current = manager.GetEquipedGun();
            row = -1;
            if (current && frames.TryGetValue(current, out var frame))
            {
                row = frame.row;
                var sprite = idle[row];
                var pixel = new Vector2(frame.muzzle.x, sprite.rect.height - frame.muzzle.y);
                var local = (pixel - sprite.pivot) / sprite.pixelsPerUnit;
                manager.SetMuzzlePosition(display.transform.TransformPoint(local));
            }
            original.forceRenderingOff = row >= 0;
            EndReload();
        }

        private void StartReload()
        {
            if (row < 0) return;
            started = Time.timeAsDouble;
            reloading = true;
            display.sprite = reload[row * sheet.columns];
        }

        private void EndReload()
        {
            reloading = false;
            display.sprite = row >= 0 ? idle[row] : null;
        }

        private void LateUpdate()
        {
            if (!manager) return;
            display.enabled = row >= 0 && original.enabled && original.gameObject.activeInHierarchy && original.sprite;
            display.color = original.color;
            display.sortingOrder = original.sortingOrder;
            if (!reloading) return;
            if (!manager.isActiveAndEnabled) { EndReload(); return; }
            int ms = (int)(((Time.timeAsDouble - started) * 1000) % sheet.periodMs);
            int frame = 0;
            while (frame < sheet.columns - 1 && ms >= sheet.durationsMs[frame])
                ms -= sheet.durationsMs[frame++];
            display.sprite = reload[row * sheet.columns + frame];
        }

        private void OnDestroy()
        {
            if (manager)
            {
                manager.OnWeaponChange -= Change;
                manager.OnStartReloading -= StartReload;
                manager.OnFinishReload -= EndReload;
                manager.OnCancelReloading -= EndReload;
            }
            if (original) original.forceRenderingOff = false;
            if (display) Destroy(display.gameObject);
            if (idle != null) foreach (var sprite in idle) Destroy(sprite);
            if (reload != null) foreach (var sprite in reload) Destroy(sprite);
        }
    }
}
