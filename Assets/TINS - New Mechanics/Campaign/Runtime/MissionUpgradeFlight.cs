using System;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.FurnaceUpgradeCard;

namespace TINS.Campaign
{
    // The card, particle and icon sheets are already animated at their native size.
    // Only their UV windows and pixel centers change during playback.
    internal sealed class MissionUpgradeFlight
    {
#pragma warning disable CS0649
        [Serializable] internal sealed class Strip
        {
            public int[] celula, elevacao;
            public float[] progresso;
            public int inicio, quadros, ultimoFrameTexto, amostrasPorPasso;
        }

        [Serializable] internal sealed class Timing
        {
            public int msPorFrame, quadros;
            public int[] opacidadeUI;
            public Strip recolher, voo, rastro, absorcao;
            public double Step => msPorFrame * .001;
        }
#pragma warning restore CS0649

        private readonly Timing timing;
        private readonly RawImage icon, impact;
        private readonly RawImage[] particles;
        private readonly RectTransform root;
        private readonly CanvasGroup backdrop;
        private readonly FurnaceUpgradeCard card;
        private readonly MissionUpgrade upgrade;
        private readonly Func<UpgradeTarget, Vector3> destination;
        private readonly double start;
        private Vector2 origin, target;
        private float headroom;
        private int last = -1;

        internal MissionUpgradeFlight(CanvasGroup backdrop, FurnaceUpgradeCard card, MissionUpgrade upgrade,
            Func<UpgradeTarget, Vector3> destination, double start)
        {
            this.backdrop = backdrop;
            this.card = card;
            this.upgrade = upgrade;
            this.destination = destination;
            this.start = start;
            root = (RectTransform)backdrop.transform.parent;
            timing = FurnaceCardLayout.Current.transferencia;
            particles = new RawImage[5 * timing.rastro.amostrasPorPasso + 4];
            var trail = Resources.Load<Texture2D>(FurnaceCardLayout.Path + "Efeitos/rastro");
            for (int i = 0; i < particles.Length; i++)
                particles[i] = SpriteStrip("Trail", timing.rastro, trail);
            icon = SpriteStrip("In flight", timing.voo,
                Resources.Load<Texture2D>(FurnaceCardLayout.Path + "Icones/" + upgrade.id + "/voo"));
            impact = SpriteStrip("Absorption", timing.absorcao,
                Resources.Load<Texture2D>(FurnaceCardLayout.Path + "Efeitos/absorcao"));
        }

        private RawImage SpriteStrip(string name, Strip strip, Texture2D texture)
        {
            var image = Picture(root, name, 0, 0, strip.celula[0], strip.celula[1]);
            image.texture = texture;
            image.enabled = false;
            return image;
        }

        private void Locate()
        {
            // Sample once at launch so camera shake cannot bend the trail mid-flight.
            origin = root.InverseTransformPoint(card.IconCenter);
            var canvas = root.GetComponent<Canvas>();
            var cam = Camera.main;
            target = Vector2.zero;
            if (cam)
            {
                var screen = cam.WorldToScreenPoint(destination(upgrade.target));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen,
                    canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out target);
            }
            target = Vector2Int.RoundToInt(target);
            float margin = root.rect.yMax - Mathf.Max(origin.y, target.y) - timing.voo.celula[1] * .5f;
            headroom = Mathf.Clamp01(margin / Mathf.Max(1, Mathf.Max(timing.voo.elevacao)));
        }

        private Vector2 Position(float time)
        {
            var path = timing.voo;
            int a = Mathf.FloorToInt(time), b = Mathf.Min(a + 1, path.quadros - 1);
            float progress = Mathf.Lerp(path.progresso[a], path.progresso[b], time - a);
            float lift = Mathf.Lerp(path.elevacao[a], path.elevacao[b], time - a);
            return Vector2Int.RoundToInt(Vector2.Lerp(origin, target, progress) + Vector2.up * (lift * headroom));
        }

        private static void Show(RawImage image, Vector2 position, int frame, Strip strip)
        {
            image.enabled = frame >= 0 && frame < strip.quadros;
            if (!image.enabled) return;
            image.rectTransform.anchoredPosition = position;
            image.uvRect = Cell(frame, strip.quadros);
        }

        private void Trail(int f)
        {
            int count = 0;
            var trail = timing.rastro;
            int rate = trail.amostrasPorPasso;
            if (f >= trail.inicio && f < timing.voo.quadros + 4)
                for (int n = rate * 5; n >= 1; n--)
                {
                    float t = f - (float)n / rate;
                    if (t < trail.inicio - 1 || t > timing.voo.quadros - 1) continue;
                    Vector2 pos = Position(t);
                    int size = Mathf.Min(trail.quadros - 1, (n - 1) / rate + Mathf.Max(0, f - (timing.voo.quadros - 2)));
                    Show(particles[count++], pos, size, trail);
                    if (n % rate != 0 || n < rate * 2) continue;
                    int step = Mathf.RoundToInt(t);
                    Vector2 offset = new Vector2(step % 4 + 3, 2 - n) * (step % 2 == 0 ? 1 : -1);
                    Show(particles[count++], pos + offset, n <= rate * 3 ? 3 : 5, trail);
                }
            while (count < particles.Length) particles[count++].enabled = false;
        }

        internal void Draw(double now)
        {
            int f = Math.Min(timing.quadros - 1, (int)Math.Floor((now - start) / timing.Step));
            if (f < 0 || last == f) return;
            if (last < 0) Locate();
            last = f;
            backdrop.alpha = f < timing.opacidadeUI.Length ? timing.opacidadeUI[f] / 255f : 0;
            card.Fold(f, timing.recolher);
            Trail(f);
            Show(icon, Position(Mathf.Min(f, timing.voo.quadros - 1)), f, timing.voo);
            Show(impact, target, f - timing.absorcao.inicio, timing.absorcao);
        }
    }
}
