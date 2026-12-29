using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    [CreateAssetMenu(menuName = "TINS/Interface/Tema", fileName = "CampaignUITheme")]
    public sealed class CampaignUITheme : ScriptableObject
    {
        private static CampaignUITheme current;
        public static CampaignUITheme Current => current != null ? current : current = Resources.Load<CampaignUITheme>("CampaignUITheme");

        [Header("Escala e ritmo")]
        [Min(180)] public int referenceHeight = 360;
        [Min(1)] public int margin = 8;
        [Min(.01f)] public float transition = .3f;
        [Min(.01f)] public float frameDuration = .075f;
        [Min(.01f)] public float rewardDuration = .42f;
        [Header("Paleta")]
        public Color space = new Color32(10, 9, 24, 255);
        public Color surface = new Color32(23, 18, 42, 255);
        public Color raised = new Color32(40, 31, 65, 255);
        public Color ink = new Color32(247, 242, 255, 255);
        public Color secondary = new Color32(196, 186, 220, 255);
        public Color violet = new Color32(187, 153, 255, 255);
        public Color muted = new Color32(125, 114, 154, 255);
        public Color gold = new Color32(255, 203, 112, 255);
        public Color light = new Color32(114, 237, 213, 255);
        public Color danger = new Color32(255, 116, 145, 255);
        public Color forecast = new Color32(48, 30, 70, 255);

        [Header("Tipografia • Títulos, subtítulos, texto, apoio e indicadores")]
        public TMP_FontAsset display, heading, body, fallback, readout;
        [Tooltip("Fontes para o teste de habilidade, que usa componentes Text do uGUI.")]
        public Font legacyHeading, legacyBody;
        [Min(1)] public float titleSize = 18, buttonSize = 13, copySize = 11, captionSize = 10;

        [Header("Painéis e ornamentos • Pixel UI & HUD")]
        public Sprite frame, inset, plate, speech, divider, crest;
        [Tooltip("Recorte do fundo nos cantos superior direito e inferior esquerdo da dica, em pixels do sprite.")]
        [Min(0f)] public float speechCornerPixels = 15f;
        [Header("Controles")]
        public Sprite button, buttonHover, buttonDown, primary, primaryHover, primaryDown, key;
        public Sprite slider, sliderFill, sliderDiamondHandle, checkboxOutline, checkedBox;
        public Sprite selectorNextHighlighted, selectorPreviousHighlighted;
        [Header("Habilidades")]
        public Sprite skillSlotLarge, selectorLarge, connectorHorizontal, locked, lockUnlocked;
        [Header("Cursores")]
        public Sprite arrowLarge, handUp, grab, pointerUnavailable, moveAll, crosshairs, hourglassBusy;
        public Texture2D missionReticle;
        [Header("Missão")]
        public Sprite track, fill, ammoLargeSlot, ammoLargeSlotEmpty, jewel, diamondFull, heart, heartEmpty;
        [Header("Sequências")]
        public Sprite[] arrowFrames, focusFrames, clickFrames, purchaseFrames, skillFrames, healFrames, damageFrames;

        public int Pixel => Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(Screen.height, Screen.width * .5625f) / referenceHeight));
    }
}
