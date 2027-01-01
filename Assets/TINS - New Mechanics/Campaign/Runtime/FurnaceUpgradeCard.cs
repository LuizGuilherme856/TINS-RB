using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // Coordinates in the animation manifest start at the top left of the 640x360 design.
    [Serializable]
    internal sealed class FurnaceCardLayout
    {
#pragma warning disable CS0649 // Populated by JsonUtility from animacoes.json
        [Serializable] internal class Cards { public int[] celula, x; public int y; }
        [Serializable] internal class Icons { public int[] celula; public int x, yRelativo; }
        [Serializable] internal class Art { public string id, cenario; }
        [Serializable] internal class Clip
        {
            public int quadros, primeiroFrameTexto, ultimoFrameTexto, ultimoFrameIcone;
            public int[] topo, dourado;
            public bool mostrarTecla = true;
        }
        [Serializable] internal class Clips { public Clip entrada, hover, retorno, escolha, descarte; }
        public int[] tela;
        public int atrasoFrames, msPorFrame;
        public Cards cartas;
        public Icons icones;
        public Art[] habilidades;
        public Clips clips;
        public MissionUpgradeFlight.Timing transferencia;
#pragma warning restore CS0649

        internal const string Path = "FurnaceCards/";
        internal double Step => msPorFrame * .001;
        internal double Arrival => (clips.entrada.quadros + atrasoFrames * (cartas.x.Length - 1)) * Step;

        private static FurnaceCardLayout layout;
        internal static FurnaceCardLayout Current => layout ??= JsonUtility.FromJson<FurnaceCardLayout>(
            Resources.Load<TextAsset>(Path + "animacoes").text);
    }

    // The selectable never moves. Only the two UV windows and their overlaid text change.
    internal sealed class FurnaceUpgradeCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerMoveHandler, IMoveHandler
    {
        private const float HitCenterY = -33.5f;
        private FurnaceCardLayout layout;
        private FurnaceCardLayout.Clip clip;
        private RawImage frame, icon;
        private Texture2D fold, normal, hover, exit, chosen, discard, revealIcon, hoverIcon, chosenIcon;
        private RectTransform copy;
        private TMP_Text title, effect, shortcut;
        private double started;
        private int first, drawn = -1;
        private Action<FurnaceUpgradeCard> point;
        internal Button Button { get; private set; }
        internal bool UnderPointer { get; private set; }

        internal static RawImage Picture(Transform parent, string name, float x, float y, float w, float h)
        {
            var image = new GameObject(name, typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent, false);
            image.raycastTarget = false;
            Place(image.rectTransform, Center, x, y, w, h);
            return image;
        }

        internal static FurnaceUpgradeCard Create(Transform parent, int index, int count, string id,
            string name, string bonus, Action<FurnaceUpgradeCard> onPoint)
        {
            var model = FurnaceCardLayout.Current;
            var hit = Layer(parent, id, Color.clear);
            hit.raycastTarget = true;
            int slot = count == 1 ? 1 : index;
            float left = count == 2 ? Mathf.Round((model.cartas.x[slot] + model.cartas.x[slot + 1]) * .5f)
                : model.cartas.x[slot];
            float x = left + model.cartas.celula[0] * .5f - model.tela[0] * .5f;
            Place(hit.rectTransform, Center, x, HitCenterY, 168, 207);
            var card = hit.gameObject.AddComponent<FurnaceUpgradeCard>();
            card.point = onPoint;
            card.Button = hit.gameObject.AddComponent<Button>();
            card.Button.transition = Selectable.Transition.None;
            card.Button.interactable = false;
            card.layout = model;
            card.SetArt(id, name, bonus);
            return card;
        }

        private void SetArt(string id, string name, string bonus)
        {
            var art = Array.Find(layout.habilidades, item => item.id == id);
            string landscape = FurnaceCardLayout.Path + "Cartas/" + (art?.cenario ?? "cristal") + "/";
            string symbol = FurnaceCardLayout.Path + "Icones/" + id + "/";
            fold = Resources.Load<Texture2D>(landscape + "recolher");
            normal = Resources.Load<Texture2D>(landscape + "entrada");
            hover = Resources.Load<Texture2D>(landscape + "hover");
            exit = Resources.Load<Texture2D>(landscape + "retorno");
            chosen = Resources.Load<Texture2D>(landscape + "escolha");
            discard = Resources.Load<Texture2D>(landscape + "descarte");
            chosenIcon = Resources.Load<Texture2D>(symbol + "escolha");
            revealIcon = Resources.Load<Texture2D>(symbol + "entrada");
            hoverIcon = Resources.Load<Texture2D>(symbol + "hover");
            var size = layout.cartas.celula;
            float top = layout.tela[1] * .5f - layout.cartas.y - HitCenterY;
            frame = Picture(transform, "Frame", 0, top - size[1] * .5f, size[0], size[1]);
            copy = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            copy.SetParent(frame.transform, false);
            Place(copy, Center, 0, 0, size[0], 0);
            var sprite = layout.icones;
            icon = Picture(copy, "Icon", sprite.x + (sprite.celula[0] - size[0]) * .5f,
                -sprite.yRelativo - sprite.celula[1] * .5f, sprite.celula[0], sprite.celula[1]);
            title = Label(copy, "Name", name, 0, -102, 154, 30, 16, Color.white);
            effect = Label(copy, "Bonus", bonus, 0, -143, 154, 43, 16, Mint);
            shortcut = Label(copy, "Key", "", 0, -183, 25, 17, 16, Color.white);
            shortcut.spriteAsset = CampaignControls.Icons;
        }

        internal Vector3 IconCenter => icon.rectTransform.position;

        internal void Fold(int index, MissionUpgradeFlight.Strip strip)
        {
            if (index >= strip.quadros)
            {
                frame.gameObject.SetActive(false);
                return;
            }
            frame.texture = fold;
            frame.uvRect = Cell(index, strip.quadros);
            icon.gameObject.SetActive(false);
            title.gameObject.SetActive(index <= strip.ultimoFrameTexto);
            effect.gameObject.SetActive(index <= strip.ultimoFrameTexto);
        }

        internal void Begin(double time)
        {
            clip = layout.clips.entrada;
            started = time;
            frame.gameObject.SetActive(false);
        }

        internal void Confirm(double time, bool accepted)
        {
            // Stop pointer/move callbacks, including hover on disabled buttons.
            // The mission keeps drawing the final frames explicitly while paused.
            enabled = false;
            Button.interactable = false;
            clip = accepted ? layout.clips.escolha : layout.clips.descarte;
            first = 0;
            drawn = -1;
            started = time;
            Draw(time, false);
        }

        internal void SetShortcut(string value) => shortcut.text = value;

        private int Index(double now) => Math.Min(clip.quadros - 1,
            first + (int)Math.Floor((now - started) / layout.Step));

        internal void Draw(double now, bool focused)
        {
            int f = Index(now);
            if (f < 0) return;
            bool accepted = clip == layout.clips.escolha;
            bool dismissed = clip == layout.clips.descarte;
            if (!accepted && !dismissed && focused != (clip == layout.clips.hover))
            {
                // On a quick reversal match the current height on the rising/falling branch.
                int level = clip.topo[f];
                clip = focused ? layout.clips.hover : layout.clips.retorno;
                first = 0;
                if (!focused || level < layout.clips.entrada.topo[^1])
                    for (int i = 1; i < (focused ? 4 : clip.quadros); i++)
                        if (Math.Abs(clip.topo[i] - level) < Math.Abs(clip.topo[first] - level)) first = i;
                started = now;
                drawn = -1;
                f = first;
                if (focused) CampaignAudio.Request(CampaignCue.Hover);
            }
            if (drawn == f) return;
            drawn = f;
            frame.gameObject.SetActive(true);
            bool entering = clip == layout.clips.entrada;
            bool returning = clip == layout.clips.retorno;
            frame.texture = accepted ? chosen : dismissed ? discard :
                entering ? normal : returning ? exit : hover;
            frame.uvRect = Cell(f, clip.quadros);
            copy.anchoredPosition = new Vector2(0, layout.cartas.celula[1] * .5f - clip.topo[f]);
            icon.gameObject.SetActive(!dismissed || f <= clip.ultimoFrameIcone);
            icon.enabled = revealIcon;
            icon.texture = accepted ? chosenIcon : entering ? revealIcon : hoverIcon;
            icon.uvRect = returning || dismissed ? Cell(layout.clips.hover.quadros - 1, layout.clips.hover.quadros) : frame.uvRect;
            bool visible = f >= clip.primeiroFrameTexto && (!dismissed || f <= clip.ultimoFrameTexto);
            title.gameObject.SetActive(visible);
            shortcut.gameObject.SetActive(visible && (!accepted || clip.mostrarTecla));
            effect.gameObject.SetActive(visible);
            bool gold = clip.dourado[f] != 0;
            title.color = gold ? new Color32(255,227,156,255) : new Color32(255,246,255,255);
            shortcut.color = gold ? new Color32(48,20,42,255) : new Color32(244,234,255,255);
        }

        internal static Rect Cell(int frame, int length) => new((float)frame / length, 0, 1f / length, 1);

        internal static readonly Color32 Mint = new(132,255,230,255);
        internal static TMP_Text Label(Transform parent, string name, string value, float x, float y,
            float width, float height, float size, Color color)
        {
            var label = new GameObject(name, typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            label.transform.SetParent(parent, false);
            Place(label.rectTransform, Center, x, y, width, height);
            Type(label, size, false, color);
            label.font = CampaignText.Face(Resources.Load<TMP_FontAsset>(FurnaceCardLayout.Path + "PixelOperatorHB"));
            label.fontSharedMaterial = label.font.material;
            TinsTextStyle.Bind(label);
            label.fontSizeMin = size * .56f;
            label.alignment = TextAlignmentOptions.Midline;
            label.raycastTarget = false;
            if (name == "Name") label.lineSpacing = -4;
            if (name == "Bonus") label.lineSpacing = -2;
            label.text = value;
            return label;
        }

        public void OnPointerEnter(PointerEventData e) { UnderPointer = true; point(this); }
        public void OnPointerMove(PointerEventData e) { if (e.delta != Vector2.zero) point(this); }
        public void OnPointerExit(PointerEventData e) { UnderPointer = false; }
        public void OnMove(AxisEventData e) => point(null);
    }
}

