using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Two independent meters. The creature can still be fed while the heart is exposed.
    internal sealed class SacrificeHud
    {
        private readonly Image panel, health, birth;
        private readonly TMP_Text healthText, birthText, timer;
        private int lastHealth = -1, lastBirth = -1, lastTime = -1;
        private bool lastOpen;

        internal SacrificeHud(TMP_Text anchor, int segments)
        {
            panel = Layer(anchor.transform.parent, "Sacrifício", new Color32(13, 10, 30, 237));
            Place(panel.rectTransform, new Vector2(.5f, 1), 0, -43, 686, 66);

            TMP_Text Label(string name, float x, float y, int width)
            {
                var label = SideGoals.Hud(anchor, name, Center, x, y, width, 34, 21);
                label.transform.SetParent(panel.transform, false);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true;
                label.fontSizeMin = 15;
                return label;
            }
            Image Bar(string name, float x, Color tint)
            {
                var track = Layer(panel.transform, name, T.muted);
                Slice(track, T.track, T.muted);
                Place(track.rectTransform, Center, x, -13, 218, 16);
                var fill = Layer(track.transform, "Progresso", tint);
                Place(fill.rectTransform, new Vector2(0, .5f), 4, 0, 210, 8);
                fill.rectTransform.pivot = new Vector2(0, .5f);
                return fill;
            }
            healthText = Label("Vida do coração", -218, 11, 224);
            birthText = Label("Nascimento", 218, 11, 224);
            timer = Label("Vulnerabilidade", 0, 0, 208);
            health = Bar("Coração", -218, T.light);
            birth = Bar("Nascimento", 218, T.danger);
            for (int i = 1; i < segments; i++)
            {
                var divider = Layer(health.transform.parent, "Segmento", T.space);
                Place(divider.rectTransform, new Vector2(0, .5f), 4 + Mathf.Round(210f * i / segments), 0, 4, 10);
            }
        }

        internal void Draw(float life, float progress, bool open, int seconds, float fed)
        {
            int hp = Mathf.CeilToInt(life * 100);
            int percent = Mathf.FloorToInt(progress * 100 + .0001f);
            if (hp != lastHealth)
            {
                healthText.text = $"Coração  {hp}%";
                lastHealth = hp;
            }
            if (percent != lastBirth)
            {
                birthText.text = $"Nascimento  {percent}%";
                lastBirth = percent;
            }
            if (seconds != lastTime || open != lastOpen)
            {
                timer.text = open ? $"Ataque!  {seconds} s" : $"Abre em  {seconds} s";
                timer.color = open ? T.gold : T.ink;
                health.color = open ? T.gold : T.light;
                lastTime = seconds;
                lastOpen = open;
            }
            birthText.color = progress >= .75f ? T.danger : T.ink;
            birth.color = Color.Lerp(T.danger, Color.white, fed);
            health.rectTransform.sizeDelta = new Vector2(210 * life, 8);
            birth.rectTransform.sizeDelta = new Vector2(210 * progress, 8);
        }

        internal void Resolve(float life, float progress)
        {
            Draw(life, progress, false, 0, 0);
            timer.text = life <= 0 ? "Destruído" : "Nasceu!";
            timer.color = life <= 0 ? T.light : T.danger;
        }

        internal void Hide() => panel.gameObject.SetActive(false);
    }
}
