using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Keep the source text intact: language switches, counters and recycled labels can write to it normally.
    internal sealed class CampaignSkillReference : MonoBehaviour, ITextPreprocessor,
        IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private const string Atlas = "CampaignSkillIcons";
        private static readonly Dictionary<string, CampaignSkill> names = new(StringComparer.OrdinalIgnoreCase);
        private static CampaignCatalog catalog;
        private static Regex pattern;
        private static int language = -1;
        private TMP_Text source;
        private RectTransform box;
        private TMP_Text explanation;
        private string shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            language = -1;
            pattern = null;
            names.Clear();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(Inspect);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(Inspect);
            TMP_Text.OnSpriteAssetRequest -= FindAtlas;
            TMP_Text.OnSpriteAssetRequest += FindAtlas;
        }

        private static TMP_SpriteAsset FindAtlas(int hash, string name) =>
            name == Atlas ? Resources.Load<TMP_SpriteAsset>(Atlas) : null;

        private static bool Ready()
        {
            if (!catalog) catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (!catalog) return false;
#if !UNITY_EDITOR
            if (!UnityEngine.Localization.Settings.LocalizationSettings.InitializationOperation.IsDone) return false;
#endif
            int current = CampaignText.CurrentIndex;
            if (current == language && pattern != null) return true;
            names.Clear();
            foreach (var skill in catalog.skills)
                if (skill && !string.IsNullOrWhiteSpace(skill.DisplayName) && skill.TreeIcon)
                    names[skill.DisplayName] = skill;
            if (names.Count == 0) return false;
            // CJK words need no surrounding spaces. Keep rich text tags out of the search.
            var words = names.Keys.OrderByDescending(n => n.Length).Select(Regex.Escape);
            var boundary = current is 1 or 7 or 9 ? "" : @"[\p{L}\p{N}_]";
            string group = "(" + string.Join("|", words) + ")";
            if (boundary.Length > 0) group = "(?<!" + boundary + ")" + group + "(?!" + boundary + ")";
            pattern = new Regex("<[^>]+>|" + group, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            language = current;
            return true;
        }

        private static void Inspect(UnityEngine.Object changed)
        {
            if (!Application.isPlaying || changed is not TextMeshProUGUI label || !label || !label.richText ||
                label.textPreprocessor != null || string.IsNullOrEmpty(label.text) || label.name == "Skill explanation" ||
                !label.canvas || label.text.Length < 2 || !Ready()) return;
            foreach (Match match in pattern.Matches(label.text))
            {
                if (!match.Groups[1].Success) continue;
                // TMP is still rebuilding this canvas. Request a second layout in Start, outside that pass.
                if (!label.TryGetComponent<CampaignSkillReference>(out var link))
                    link = label.gameObject.AddComponent<CampaignSkillReference>();
                link.source = label;
                label.textPreprocessor = link;
                break;
            }
        }

        private void Start()
        {
            source.raycastTarget = true;
            source.havePropertiesChanged = true;
            source.SetAllDirty();
        }

        public string PreprocessText(string text)
        {
            if (string.IsNullOrEmpty(text) || !Ready()) return text;
            int nesting = 0;
            return pattern.Replace(text, match =>
            {
                string value = match.Value;
                if (value.StartsWith("<link=", StringComparison.OrdinalIgnoreCase)) nesting++;
                else if (value.Equals("</link>", StringComparison.OrdinalIgnoreCase)) nesting = Math.Max(0, nesting - 1);
                if (nesting != 0 || !match.Groups[1].Success || !names.TryGetValue(value, out var skill)) return value;
                return $"<link=\"skill:{skill.id}\"><sprite=\"{Atlas}\" name=\"{skill.id}\">\u00a0<color=#56F3D1>{value}</color></link>";
            });
        }

        public void OnPointerEnter(PointerEventData data) => OnPointerMove(data);
        public void OnPointerExit(PointerEventData data) => Hide();

        public void OnPointerMove(PointerEventData data)
        {
            if (!source || !source.canvas) return;
            int index = TMP_TextUtilities.FindIntersectingLink(source, data.position, data.enterEventCamera);
            string id = index < 0 ? null : source.textInfo.linkInfo[index].GetLinkID();
            if (id == null || !id.StartsWith("skill:", StringComparison.Ordinal)) { Hide(); return; }
            var root = (RectTransform)source.canvas.rootCanvas.transform;
            if (!box)
            {
                var panel = UIChrome.Layer(root, "Skill tooltip", Color.white);
                panel.raycastTarget = false;
                UIChrome.Slice(panel, UIChrome.T.inset, Color.white);
                box = panel.rectTransform;
                box.anchorMin = box.anchorMax = UIChrome.Center;
                box.pivot = Vector2.zero;
                explanation = new GameObject("Skill explanation", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                explanation.rectTransform.SetParent(box, false);
                UIChrome.Stretch(explanation.rectTransform, 14);
                UIChrome.Type(explanation, 20);
                explanation.raycastTarget = false;
                explanation.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (shown != id)
            {
                var skill = Array.Find(catalog.skills, s => s && "skill:" + s.id == id);
                if (!skill) { Hide(); return; }
                shown = id;
                explanation.text = $"<color=#56F3D1><sprite=\"{Atlas}\" name=\"{skill.id}\"> {skill.DisplayName}</color>\n{skill.Description}";
                float width = Mathf.Min(390, root.rect.width - 32);
                box.sizeDelta = new Vector2(width, 34 + explanation.GetPreferredValues(explanation.text, width - 28, 800).y);
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, data.position, data.enterEventCamera, out var pos);
            if (pos.y + box.rect.height + 24 > root.rect.yMax) pos.y -= box.rect.height + 36;
            box.localPosition = new Vector2(Mathf.Clamp(pos.x + 12, root.rect.xMin + 8, root.rect.xMax - box.rect.width - 8),
                Mathf.Clamp(pos.y + 16, root.rect.yMin + 8, root.rect.yMax - box.rect.height - 8));
            box.SetAsLastSibling();
            box.gameObject.SetActive(true);
        }

        private void Hide() { if (box) box.gameObject.SetActive(false); shown = null; }
        private void OnDisable() => Hide();
        private void OnDestroy() { if (box) Destroy(box.gameObject); }
    }
}
