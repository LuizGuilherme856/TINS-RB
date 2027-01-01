using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Runtime only. Clones (including the four HUD outline copies) inherit the same role and baseline.
    [DisallowMultipleComponent, AddComponentMenu("")]
    internal sealed class TinsTextStyle : MonoBehaviour
    {
        [SerializeField] private TextRole role;
        [SerializeField] private TMP_FontAsset original, translated;
        [SerializeField] private Material material;
        [SerializeField] private FontStyles style;
        [SerializeField] private Font legacy;
        [SerializeField] private FontStyle legacyStyle;
        [SerializeField] private float baseline, applied, minimum, appliedMin;
        [SerializeField] private float fitMin, fitMax;
        [SerializeField] private bool singleLine;
        [SerializeField] private TextWrappingModes wrapping;
        [SerializeField] private bool automatic;
        [SerializeField] private bool changed;

        private static readonly HashSet<TMP_Text> pending = new();
        private static bool refresh;
        private static int language, readyLanguage, width, height;
        private static TinsFontVariant variant;
        private static TinsFontSettings.Family family;
        private static TMP_FontAsset localized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            pending.Clear();
            family = null;
            localized = null;
            language = readyLanguage = -1;
            LocalizationSettings.SelectedLocaleChanged -= LocaleReady;
            LocalizationSettings.SelectedLocaleChanged += LocaleReady;
            refresh = true;
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
            Canvas.preWillRenderCanvases -= Flush;
            Canvas.preWillRenderCanvases += Flush;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(Observe);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(Observe);
        }

        private static void LocaleReady(UnityEngine.Localization.Locale locale)
        {
            readyLanguage = System.Array.IndexOf(CampaignText.Codes, locale.Identifier.Code);
            Refresh();
        }

        internal static void Refresh() => refresh = true;
        private static void SceneLoaded(Scene scene, LoadSceneMode mode) => Refresh();

        // Some inherited prefabs and localizers assign a font after Start. Do not modify
        // the graphics registry from inside TMP's mesh generation callback.
        private static void Observe(Object item)
        {
            if (Application.isPlaying && item is TMP_Text text && text &&
                (family != null ? !family.Owns(text.font) : localized && text.font != localized))
                pending.Add(text);
        }

        private static void Flush()
        {
            if (!Application.isPlaying || !TinsFontSettings.Current) return;
            var settings = TinsFontSettings.Current;
            int next = CampaignText.CurrentIndex;
            // SelectedLocaleAsync changes before menu captions do. Leave the old glyphs intact
            // until SelectedLocaleChanged has also delivered the new strings to the presenters.
            if (readyLanguage < 0 && LocalizationSettings.InitializationOperation.IsDone) readyLanguage = next;
            if (readyLanguage >= 0 && next != readyLanguage) return;
            // The font table can finish loading a frame after the translated strings.
            var selected = Resolve(next, out var fallback);
            if (refresh || language != next || variant != settings.variant || localized != fallback ||
                width != Screen.width || height != Screen.height)
            {
                localized = fallback;
                refresh = false;
                language = next;
                variant = settings.variant;
                width = Screen.width;
                height = Screen.height;
                family = selected;
                pending.Clear();
                foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    Apply(text, family, localized);
                foreach (var text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    ApplyLegacy(text, family, localized);
                return;
            }
            if (pending.Count == 0) return;
            foreach (var text in pending)
                if (text && (family == null || !family.Owns(text.font))) Apply(text, family, localized);
            pending.Clear();
        }

        // Builders must get the right face before measuring text, even on the first frame.
        internal static void Bind(TMP_Text text, TextRole role = TextRole.Auto)
        {
            if (!Application.isPlaying || !text || !TinsFontSettings.Current) return;
            var binding = Get(text);
            binding.role = role;
            ApplyCurrent(text);
        }

        // Some compact labels share a row with a level indicator or have a long translation.
        // Keep their layout overrides separate from the original theme for live A/B switching.
        internal static void Fit(TMP_Text text, float min, float max, bool oneLine = false)
        {
            if (!Application.isPlaying || !text || !TinsFontSettings.Current) return;
            var binding = Get(text);
            binding.fitMin = min;
            binding.fitMax = max;
            binding.singleLine = oneLine;
            if (!binding.changed) binding.wrapping = text.textWrappingMode;
            ApplyCurrent(text);
        }

        internal static void BindLegacy(Text text)
        {
            if (Application.isPlaying && text && TinsFontSettings.Current)
            {
                var selected = Resolve(CampaignText.CurrentIndex, out var fallback);
                ApplyLegacy(text, selected, fallback);
            }
        }

        private static void ApplyCurrent(TMP_Text text)
        {
            var selected = Resolve(CampaignText.CurrentIndex, out var fallback);
            Apply(text, selected, fallback);
        }

        private static TinsFontSettings.Family Resolve(int index, out TMP_FontAsset fallback)
        {
            var selected = TinsFontSettings.Current.Selected;
            fallback = null;
            if (selected == null || CampaignText.UsesLatinTheme(CampaignText.Codes[index])) return selected;
            fallback = CampaignText.LocalizedFont;
            return null;
        }

        private static TinsTextStyle Get(Component text) => text.TryGetComponent<TinsTextStyle>(out var value)
            ? value : text.gameObject.AddComponent<TinsTextStyle>();

        internal static TMP_FontAsset Original(TMP_Text label)
        {
            if (label && label.TryGetComponent<TinsTextStyle>(out var binding) && binding.changed && binding.original)
                return binding.original;
            return label ? label.font : null;
        }

        private static TextRole Identify(TMP_Text text)
        {
            // Names of authored objects are stable across locales. Do not infer a role from translated copy.
            string key = text.name;
            const string edge = " · Contorno";
            if (key.EndsWith(edge, System.StringComparison.Ordinal)) key = key.Substring(0, key.Length - edge.Length);
            if (key is "Amount" or "Rank" or "Quantidade" or "Valor" or "Recompensa" or "Refund value"
                or "Current benefit" or "Next benefit" or "Campaign Skill Price" or "Campaign Tree Wallet"
                or "Souls Label" or "Resources Label" or "Resource Drops" or "Campaign Progress" or "Flash Charges"
                or "ValueTf" or "Bonus" or "Spare ammo" or "ammo on clip" or "Count" or "Score" or "Score TMP"
                or "Time TMP" or "Timer" or "Time" or "Wave TMP" or "Points txt" or "Kills TMP" or "Attempt TMP"
                or "Enemies Killed" or "Quantity Text" or "quantity" or "Price" or "Souls" or "xp txt" or "Count text"
                or "hp txt" or "pontos nessa run txt" or "points number" or "Lvl Text" or "Purification Status" || key.EndsWith(" Counter", System.StringComparison.Ordinal))
                return TextRole.Reward;
            if (key is "Description" or "Instruction Text" or "State" or "Destination Status" or "Campaign Skill Details"
                or "Text description" or "Weapon Description" or "Item description" or "AchievementDescription"
                or "Hint" or "Map Controls" or "Skill explanation" or "TextTf" or "Next Objective")
                return TextRole.Body;
            if (key is "Title" or "Name" or "Planet Name" or "Heading" or "Instruction Heading" or "Name line"
                or "Level name text" or "boss Name" or "Weapon name - text" or "Rune name - text" or "Rune Name"
                or "AchievementTitle" or "Title text" or "Title Text (TMP)" or "Game Title" or "title" or "Big Objective"
                or "pause menu text" or "You Died Text" or "gun name" or "Character name - text" or "item name"
                || key.EndsWith(" Title", System.StringComparison.Ordinal)
                || key.StartsWith("Planet ", System.StringComparison.Ordinal) && key.EndsWith(" Label", System.StringComparison.Ordinal))
                return TextRole.Title;
            if (key is "Action" or "Key" or "Instruction" or "Campaign Status" or "Campaign Tree Status"
                or "Controle" or "Submit glyph" or "Expedition goal" or "Warning" or "Resource shortcut" or "Route Status"
                or "Flash Unlock Hint" or "Campaign Base Instructions" or "are u sure? text" or "Loading text"
                || text.GetComponentInParent<Button>(true)) return TextRole.Action;
            return TextRole.Body;
        }

        private static void Apply(TMP_Text text, TinsFontSettings.Family selected, TMP_FontAsset fallback)
        {
            if (!text || !text.gameObject.scene.IsValid()) return;
            if (!text.TryGetComponent<TinsTextStyle>(out var b))
            {
                if (selected == null && !fallback) return;
                b = Get(text);
            }

            var settings = TinsFontSettings.Current;
            bool ours = settings.a.Owns(text.font) || settings.b.Owns(text.font);
            // The boss reveal owns a runtime shader with the reveal animation and a pixel outline.
            var fx = text.fontSharedMaterial;
            if (!fx || !fx.shader || fx.shader.name != "TINS/Boss Pixel Title") fx = null;
            if (!ours && selected != null && (!b.original || text.font != b.translated))
            {
                b.original = text.font;
                b.material = text.fontSharedMaterial;
                b.style = text.fontStyle;
            }
            bool auto = text.enableAutoSizing;
            float size = auto ? text.fontSizeMax : text.fontSize;
            if (!b.changed || auto != b.automatic || !Mathf.Approximately(size, b.applied))
                b.baseline = size;
            if (!b.changed || !b.automatic || !Mathf.Approximately(text.fontSizeMin, b.appliedMin))
                b.minimum = text.fontSizeMin;
            b.automatic = auto;

            if (selected == null)
            {
                var face = fallback ? fallback : b.original;
                if (face && (ours || (fallback && text.font != fallback)))
                {
                    text.font = face;
                    if (fx) fx.mainTexture = face.atlasTexture;
                    text.fontSharedMaterial = fx ? fx : face == b.original && b.material ? b.material : face.material;
                }
                if (fallback) b.translated = fallback;
                if (b.changed)
                {
                    if (ours) text.fontStyle = b.style;
                    if (b.singleLine) text.textWrappingMode = b.wrapping;
                    if (auto)
                    {
                        text.fontSizeMax = b.baseline;
                        text.fontSizeMin = b.minimum;
                    }
                    else text.fontSize = b.baseline;
                }
                b.changed = false;
                return;
            }

            var role = b.role == TextRole.Auto ? Identify(text) : b.role;
            var target = selected.Face(role);
            if (!target) return;
            if (!b.original) b.original = UIChrome.T.body;
            text.font = target;
            if (fx) fx.mainTexture = target.atlasTexture;
            var zoom = role == TextRole.NodeLabel ? selected.nodeLabel : role == TextRole.NodeRank ? selected.nodeRank : null;
            text.fontSharedMaterial = fx ? fx : zoom && zoom.mainTexture == target.atlasTexture ? zoom : target.material;
            text.fontStyle = b.style & ~(FontStyles.Bold | FontStyles.Italic);
            b.applied = b.baseline;
            b.appliedMin = b.minimum;
            if (auto && b.fitMax > 0)
            {
                float cap = b.fitMax * (CampaignAccess.Larger && b.fitMax < 35 ? 1.18f : 1);
                b.applied = Mathf.Min(cap, b.baseline);
                b.appliedMin = Mathf.Min(b.applied, Mathf.Min(b.minimum, b.fitMin));
                if (b.singleLine) text.textWrappingMode = TextWrappingModes.NoWrap;
            }
            // Keep dynamic map zoom, world labels and animated fixed sizes under their existing controllers.
            if (auto && text is TextMeshProUGUI ui && ui.canvas && ui.canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                float scale = Mathf.Abs(ui.rectTransform.lossyScale.y);
                if (scale > .01f)
                {
                    float unit = target.faceInfo.pointSize / scale;
                    float snapped = Mathf.Max(1, Mathf.RoundToInt(b.applied / unit)) * unit;
                    // A full step can double a small caption. Preserve hierarchy and TMP's fit limits first.
                    if (Mathf.Abs(snapped - b.applied) <= b.applied * .16f && snapped >= b.appliedMin
                        && (b.fitMax <= 0 || snapped <= b.applied))
                        b.applied = snapped;
                }
            }
            if (auto)
            {
                text.fontSizeMin = b.appliedMin;
                text.fontSizeMax = b.applied;
            }
            else if (text.name is "Spare ammo" or "ammo on clip")
            {
                b.applied = Mathf.Min(b.baseline, text.name == "Spare ammo" ? 26 : 40);
                text.fontSize = b.applied;
            }
            b.changed = true;
        }

        private static void ApplyLegacy(Text text, TinsFontSettings.Family selected, TMP_FontAsset fallback)
        {
            if (!text || !text.gameObject.scene.IsValid()) return;
            if (!text.TryGetComponent<TinsTextStyle>(out var b))
            {
                if (selected == null && !fallback) return;
                b = Get(text);
            }
            var settings = TinsFontSettings.Current;
            if (selected != null && !settings.a.Owns(text.font) && !settings.b.Owns(text.font) &&
                (!b.legacy || !b.translated || text.font != b.translated.sourceFontFile))
            {
                b.legacy = text.font;
                b.legacyStyle = text.fontStyle;
            }
            if (selected == null)
            {
                if (fallback) b.translated = fallback;
                if (fallback && fallback.sourceFontFile) text.font = fallback.sourceFontFile;
                else if (b.changed) text.font = b.legacy;
                if (b.changed) text.fontStyle = b.legacyStyle;
                b.changed = false;
                return;
            }
            var target = text.name is "Instruction" or "Result" || text.GetComponentInParent<Button>(true)
                ? selected.legacyAction : text.name.Contains("hit") ? selected.legacyReward : selected.legacyBody;
            if (!target) return;
            text.font = target;
            text.fontStyle = FontStyle.Normal;
            if (target.material && target.material.mainTexture) target.material.mainTexture.filterMode = FilterMode.Point;
            b.changed = true;
        }
    }
}
