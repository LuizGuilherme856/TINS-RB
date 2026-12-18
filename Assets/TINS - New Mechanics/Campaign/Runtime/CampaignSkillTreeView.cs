using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MoreMountains.Feedbacks;

namespace TINS.Campaign
{
    /// <summary>Displays authored scene nodes while keeping campaign purchases in CampaignProfile.</summary>
    public sealed class CampaignSkillTreeView : MonoBehaviour
    {
        [SerializeField] private CampaignSkillTreeNodeView[] nodes = Array.Empty<CampaignSkillTreeNodeView>();
        [SerializeField] private CampaignSkillTreeConnectionView[] connections = Array.Empty<CampaignSkillTreeConnectionView>();
        [SerializeField] private TMP_Text walletLabel;
        [SerializeField] private TMP_Text detailsLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Button buySelectedButton;
        [SerializeField] private Button refundSelectedButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button zoomInButton;
        [SerializeField] private Button zoomOutButton;
        [SerializeField] private Button centerTreeButton;
        [SerializeField] private CampaignSkillTreeScroll treeScrollRect;
        [SerializeField] private TMP_Text detailTitle;
        [SerializeField] private TMP_Text detailCost;
        [SerializeField] private Image detailIcon;
        [SerializeField] private MMF_Player selectionFeedback;
        [SerializeField] private MMF_Player purchaseFeedback;
        [SerializeField] private MMF_Player purchaseErrorFeedback;
        [SerializeField] private MMF_Player resetFeedback;
        [SerializeField, Min(.1f)] private float purchaseInputCooldown = .2f;

        private CampaignCatalog catalog;
        private CampaignProfile profile;
        private Func<CampaignSkill, bool> tryPurchase;
        private Func<CampaignSkill, bool> tryRefund;
        private Action resetSkills;
        private CampaignSkillTreeNodeView selected;
        private string status;
        private TMP_Text furnaceTip;
        private Coroutine walletFlash;
        private bool showDeficit;
        private float lastPurchaseTime = float.NegativeInfinity;
        public Button InitialButton => selected != null ? selected.NodeButton : null;
        private readonly List<CampaignSkillTreeConnectionView> flashBranches = new();
        private float revealStarted;
        internal bool RevealingFlash { get; private set; }

        public void Bind(CampaignCatalog campaignCatalog, CampaignProfile campaignProfile,
            Func<CampaignSkill, bool> purchase, Func<CampaignSkill, bool> refund, Action reset)
        {
            catalog = campaignCatalog;
            profile = campaignProfile;
            if (resetButton && !furnaceTip)
            {
                furnaceTip = new GameObject("Furnace tip", typeof(RectTransform), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>();
                var rect = furnaceTip.rectTransform;
                rect.SetParent(resetButton.transform.parent, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.right;
                rect.offsetMin = new Vector2(500f, 22f);
                rect.offsetMax = new Vector2(-342f, 66f);
                UIChrome.Type(furnaceTip, 18, true, UIChrome.T.light);
                furnaceTip.alignment = TextAlignmentOptions.Center;
                furnaceTip.raycastTarget = false;
            }
            if (furnaceTip)
                furnaceTip.text = CampaignText.Pick("10 almas entregues = +1 coração da Fornalha",
                    "10 souls delivered = +1 Furnace heart");
            CampaignResourceTooltip.Attach(walletLabel, campaignCatalog);
            CampaignResourceTooltip.Attach(detailCost, campaignCatalog);
            tryPurchase = purchase;
            tryRefund = refund;
            resetSkills = reset;
            if (buySelectedButton != null)
            {
                buySelectedButton.onClick.RemoveListener(BuySelected);
                buySelectedButton.onClick.AddListener(BuySelected);
            }
            if (resetButton != null)
            {
                resetButton.onClick.RemoveListener(ResetSkills);
                resetButton.onClick.AddListener(ResetSkills);
            }
            BindButton(zoomInButton, ZoomIn);
            BindButton(refundSelectedButton, RefundSelected);
            BindButton(zoomOutButton, ZoomOut);
            BindButton(centerTreeButton, CenterTree);
            status = string.Empty;
            if (treeScrollRect == null) treeScrollRect = GetComponentInChildren<CampaignSkillTreeScroll>(true);
            PrepareFlashBranches();
            Refresh();
            CenterTree();
        }

        private void PrepareFlashBranches()
        {
            if (flashBranches.Count > 0) return;
            var flash = Array.Find(nodes, node => node && node.SkillId == CampaignProfile.FlashSkillId);
            if (!flash) return;
            // The two side branches are gated by requiresFlash, without explicit prerequisite edges.
            var edges = new List<CampaignSkillTreeConnectionView>(connections);
            foreach (var node in nodes)
            {
                if (!node || node == flash) continue;
                var edge = edges.Find(link => link && link.Source == flash && link.Destination == node);
                if (!edge && node.SkillAsset && node.SkillAsset.requiresFlash && node.SkillAsset.visibleAtStart)
                {
                    edge = new GameObject("Flash → " + node.SkillId, typeof(RectTransform), typeof(CanvasRenderer),
                        typeof(CampaignSkillTreeConnectionView)).GetComponent<CampaignSkillTreeConnectionView>();
                    edge.transform.SetParent(flash.transform.parent, false);
                    edge.transform.SetAsFirstSibling();
                    UIChrome.Stretch(edge.rectTransform);
                    edge.Configure(flash, node);
                    edges.Add(edge);
                }
                if (edge) flashBranches.Add(edge);
            }
            connections = edges.ToArray();
        }

        private static void BindButton(Button button, UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        public void Refresh()
        {
            if (catalog == null || profile == null || nodes == null) return;
            foreach (CampaignSkillTreeNodeView node in nodes)
            {
                if (node == null) continue;
                CampaignSkill skill = node.SkillAsset != null ? node.SkillAsset : FindCatalogSkill(node.SkillId);
                node.Bind(skill, profile, SelectNode, BuyNode, PlayHover, profile.IsSkillVisible(skill), CanPurchase(skill), node == selected);
            }
            foreach (CampaignSkillTreeConnectionView connection in connections)
                if (connection != null) connection.RefreshVisibility();
            if (selected == null || !selected.gameObject.activeSelf) selected = FirstVisibleNode();
            CampaignSkill selectedSkill = selected != null ? (selected.SkillAsset != null ? selected.SkillAsset : FindCatalogSkill(selected.SkillId)) : null;
            if (selectedSkill != null) selected.SetSelected(profile.Rank(selectedSkill.id), CanPurchase(selectedSkill), true);
            RefreshDetails();
            RefreshWallet();
            if (resetButton != null)
            {
                resetButton.interactable = profile.skillPurchases != null && profile.skillPurchases.Count > 0;
                int net = 0;
                if (profile.skillPurchases != null)
                    foreach (var purchase in profile.skillPurchases)
                        if (purchase != null) net += CampaignProfile.NetRefund(purchase.soulsPaid);
                var label = resetButton.GetComponentInChildren<TMP_Text>();
                if (label) label.text = resetButton.interactable
                    ? (CampaignText.English ? $"RESET  +{net}\n<size=80%>{CampaignProfile.RefundFeePercent}% fee</size>" : $"REINICIAR  +{net}\n<size=80%>Taxa de {CampaignProfile.RefundFeePercent}%</size>") : CampaignText.Pick("REINICIAR", "RESET");
            }
        }

        private CampaignSkill FindCatalogSkill(string id)
        {
            if (catalog.skills == null) return null;
            foreach (CampaignSkill candidate in catalog.skills)
                if (candidate != null && string.Equals(candidate.id, id, StringComparison.OrdinalIgnoreCase)) return candidate;
            return null;
        }

        public bool CanPurchase(CampaignSkill skill) =>
            skill != null && profile != null && catalog != null && catalog.skills != null &&
            Array.IndexOf(catalog.skills, skill) >= 0 && profile.CanBuy(skill);

        private void SelectNode(CampaignSkillTreeNodeView node)
        {
            bool changed = selected != node;
            selected = node;
            if (changed)
            {
                StopWalletFlash();
                status = string.Empty;
                selectionFeedback?.PlayFeedbacks();
            }
            CampaignAudio.Request(CampaignCue.Forward);
            ScrollSelectedNodeIntoView();
            Refresh();
        }

        private void ScrollSelectedNodeIntoView()
        {
            if (treeScrollRect == null || treeScrollRect.viewport == null || treeScrollRect.content == null || selected == null) return;
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(treeScrollRect.viewport, selected.transform);
            Rect viewport = treeScrollRect.viewport.rect;
            Vector2 offset = Vector2.zero;
            if (bounds.min.x < viewport.min.x) offset.x = viewport.min.x - bounds.min.x;
            else if (bounds.max.x > viewport.max.x) offset.x = viewport.max.x - bounds.max.x;
            if (bounds.min.y < viewport.min.y) offset.y = viewport.min.y - bounds.min.y;
            else if (bounds.max.y > viewport.max.y) offset.y = viewport.max.y - bounds.max.y;
            treeScrollRect.content.anchoredPosition += offset;
            treeScrollRect.StopMovement();
        }

        private void ZoomIn() => treeScrollRect?.Zoom(1.16f);
        private void ZoomOut() => treeScrollRect?.Zoom(1f / 1.16f);
        private void CenterTree()
        {
            if (treeScrollRect == null) return;

            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (CampaignSkillTreeNodeView node in nodes)
            {
                if (node == null) continue;
                // Reserve room for the first reveal so the Flash stays still during the purchase.
                if (!node.gameObject.activeSelf && (profile.HasFlash || !flashBranches.Exists(edge => edge.Destination == node))) continue;
                Vector2 center = ((RectTransform)node.transform).anchoredPosition;
                min = Vector2.Min(min, center - new Vector2(95f, 103f));
                max = Vector2.Max(max, center + new Vector2(95f, 75f));
            }
            if (float.IsPositiveInfinity(min.x)) treeScrollRect.CenterGraph();
            else treeScrollRect.CenterGraph(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
        }

        private static void PlayHover() => CampaignAudio.Request(CampaignCue.Hover);

        private void RefreshDetails()
        {
            CampaignSkill skill = selected != null ? selected.SkillAsset : null;
            int rank = skill != null ? profile.Rank(skill.id) : 0;
            bool maxed = skill != null && rank >= skill.maximumRank;
            bool affordable = CanPurchase(skill);

            bool weapon = skill != null && skill.effectType == CampaignSkillEffectType.WeaponUnlock;
            if (detailTitle != null)
                detailTitle.text = skill != null ? skill.DisplayName : CampaignText.Pick("Selecione uma habilidade", "Select a skill");
            if (detailIcon != null)
            {
                if (detailIcon.transform.parent is RectTransform backing)
                {
                    float width = weapon ? 154f : 70f;
                    UIChrome.Place(backing, Vector2.up, 24f + width * .5f, -61f, width, 70f);
                    UIChrome.Stretch(detailIcon.rectTransform, weapon ? 5f : 12f);
                }
                detailIcon.sprite = skill != null ? skill.icon : null;
                detailIcon.enabled = detailIcon.sprite != null;
            }
            if (detailsLabel != null)
            {
                detailsLabel.text = string.Empty;
                UIChrome.Type(detailsLabel, UIChrome.T.copySize * 1.85f, true, UIChrome.T.secondary);
                if (skill != null)
                {
                    string effect = FormatEffectProgress(skill, rank);
                    string rankText = skill.id == CampaignProfile.FlashSkillId && rank > 0
                        ? (CampaignText.English ? $"Level {rank} · Active" : $"Nível {rank} · Ativo") : (CampaignText.English ? $"LEVEL {rank}/{skill.maximumRank}" : $"NÍVEL {rank}/{skill.maximumRank}");
                    string heading = weapon ? (rank == 0 ? CampaignText.Pick("Equipada ao comprar.", "Equipped on purchase.") : CampaignText.Pick("Disponível na armaria.", "Available in the armory.")) : rankText;
                    detailsLabel.text = $"<color=#C4ABFF>{heading}</color>\n\n{skill.Description}";
                    if (!string.IsNullOrEmpty(effect)) detailsLabel.text += "\n\n" + effect;
                }
            }
            if (detailCost != null)
            {
                detailCost.text = string.Empty;
                if (skill != null && !maxed)
                {
                    int materialCost = skill.ResourceCostForRank(rank);
                    detailCost.text = CampaignCatalog.Price("almas", skill.CostForRank(rank), profile.souls);
                    if (materialCost > 0)
                        detailCost.text += "   " + CampaignCatalog.Price(skill.ResourceIdForRank(rank), materialCost, profile.Resource(skill.ResourceIdForRank(rank)));
                }
                else if (maxed) detailCost.text = string.Empty;
            }
            if (buySelectedButton != null)
            {
                // Keep the button clickable when blocked to explain the failure and play feedback.
                buySelectedButton.interactable = skill != null;
                if (buySelectedButton.TryGetComponent<UIActionSkin>(out var buy))
                    buy.Accent(maxed ? UIChrome.T.gold : affordable ? null : UIChrome.T.secondary);
                TMP_Text label = buySelectedButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = maxed ? CampaignText.Pick("NÍVEL MÁXIMO", "MAX LEVEL") : CampaignText.Pick("COMPRAR", "BUY");
            }
            if (refundSelectedButton != null)
            {
                refundSelectedButton.interactable = profile.HasRefundableRank(skill);
                var buttonText = refundSelectedButton.GetComponentInChildren<TMP_Text>();
                if (buttonText) buttonText.text = refundSelectedButton.interactable
                    ? (CampaignText.English ? $"REFUND  +{profile.RefundValue(skill)}\n<size=80%>{CampaignProfile.RefundFeePercent}% fee</size>" : $"DEVOLVER  +{profile.RefundValue(skill)}\n<size=80%>Taxa de {CampaignProfile.RefundFeePercent}%</size>") : CampaignText.Pick("REEMBOLSAR", "REFUND");
            }
            if (statusLabel != null)
            {
                string reason = skill != null && !maxed ? GetRequirementMessage(skill) : string.Empty;
                if (skill != null && !maxed && !affordable && string.IsNullOrEmpty(reason))
                    reason = CampaignText.Pick("Recursos insuficientes", "Not enough resources");
                statusLabel.text = string.IsNullOrEmpty(status) ? reason : status;
            }
        }

        private string GetRequirementMessage(CampaignSkill skill)
        {
            CampaignSkill conflictingSkill = profile.ConflictingSkill(skill);
            if (conflictingSkill != null) return (CampaignText.English ? $"Incompatible with {conflictingSkill.DisplayName}." : $"Incompatível com {conflictingSkill.DisplayName}.");
            if (skill.id == CampaignProfile.FlashSkillId && !profile.IntroVictoryClaimed && !profile.HasFlash)
                return CampaignText.Pick("Conclua Primeira luz em Dumont 14b.", "Complete First Light on Dumont 14b.");
            if (skill.requiresFlash && !profile.HasFlash && catalog.FlashSkill != null)
                return (CampaignText.English ? $"Requires {catalog.FlashSkill.DisplayName}" : $"Requer: {catalog.FlashSkill.DisplayName}");
            if (profile.MeetsSkillRequirements(skill)) return string.Empty;
            List<string> missing = new List<string>();
            foreach (CampaignSkillPrerequisite prerequisite in skill.prerequisites)
                if (prerequisite != null && prerequisite.skill != null && profile.Rank(prerequisite.skill.id) < prerequisite.minimumRank)
                    missing.Add(prerequisite.skill.DisplayName + CampaignText.Pick(" nível ", " level ") + prerequisite.minimumRank);
            return missing.Count > 0 ? CampaignText.Pick("Requer: ", "Requires ") + string.Join(skill.requireAllPrerequisites ? CampaignText.Pick(" e ", " and ") : CampaignText.Pick(" ou ", " or "), missing) : CampaignText.Pick("Pré-requisito indisponível.", "Prerequisite unavailable.");
        }

        private string FormatEffectProgress(CampaignSkill skill, int rank)
        {
            if (skill.effectType == CampaignSkillEffectType.None) return string.Empty;
            if (skill.effectType == CampaignSkillEffectType.WeaponUnlock)
            {
                var gun = skill.GetUnlockedWeapon();
                if (!gun) return string.Empty;
                var equipped = FindCatalogSkill(profile.SelectedWeaponSkillId)?.GetUnlockedWeapon();
                if (!equipped) equipped = Resources.Load<GunData>("CampaignGuns/TINS Starting Pistol");
                return new CampaignWeaponStats(gun).Card(new CampaignWeaponStats(equipped ? equipped : gun));
            }

            if (skill.id == CampaignProfile.FlashSkillId && rank == 0)
                return CampaignText.Pick("A primeira compra libera o Flash.", "The first purchase unlocks Flash.");
            if (skill.effectType == CampaignSkillEffectType.GunCritical)
            {
                string text = (CampaignText.English ? $"Current chance  {skill.EffectAtRank(rank).x:0.#}%" : $"Chance atual: {skill.EffectAtRank(rank).x:0.#}%");
                if (rank >= skill.maximumRank) return text + (CampaignText.English ? $"\n{skill.secondaryEffectPerRank * 100f:0.#}% of critical hits are super critical." : $"\n{skill.secondaryEffectPerRank * 100f:0.#}% dos críticos são supercríticos.");
                return text + (CampaignText.English ? $"\nNext level  {skill.EffectAtRank(rank + 1).x:0.#}% critical chance." : $"\nPróximo nível: {skill.EffectAtRank(rank + 1).x:0.#}% de crítico.");
            }

            Vector2 current = skill.EffectAtRank(rank);
            if (skill.effectType == CampaignSkillEffectType.SoulDropChance)
            {
                var chances = new List<string>();
                foreach (var planet in catalog.planets)
                    if (planet != null && planet.AvailableInDemo)
                        chances.Add($"{planet.displayName}   {planet.SoulChance(current.x) * 100f:0.#}%");
                return string.Join("\n", chances);
            }
            bool hasNextEffect = rank < skill.maximumRank && rank + 1 >= Mathf.Max(1, skill.effectStartsAtRank);
            string currentText = FormatEffectValue(skill, current.x, current.y);
            if (string.IsNullOrEmpty(currentText)) return string.Empty;
            if (!hasNextEffect) return CampaignText.Pick("Benefício atual: ", "Current bonus  ") + currentText;
            Vector2 next = skill.EffectAtRank(rank + 1);
            string nextText = FormatEffectValue(skill, next.x, next.y);
            return CampaignText.Pick("Atual   ", "Current   ") + currentText + CampaignText.Pick("\nPróximo   ", "\nNext   ") + nextText;
        }

        private static string FormatEffectValue(CampaignSkill skill, float primary, float secondary)
        {
            switch (skill.effectType)
            {
                case CampaignSkillEffectType.GunDamage: return (CampaignText.English ? $"+{primary * 100f:0.#}% damage" : $"+{primary * 100f:0.#}% de dano");
                case CampaignSkillEffectType.FlashRepulsion: return (CampaignText.English ? $"{primary:0.#} units/s · radius {secondary:0.#}" : $"{primary:0.#} un./s · raio {secondary:0.#}");
                case CampaignSkillEffectType.FlashConePush: return (CampaignText.English ? $"+{primary:0.#} units/s max push" : $"+{primary:0.#} un./s de empurrão máximo");
                case CampaignSkillEffectType.FlashDuration: return (CampaignText.English ? $"+{primary * 100f:0.#}% duration" : $"+{primary * 100f:0.#}% de duração");
                case CampaignSkillEffectType.FlashArea: return (CampaignText.English ? $"+{primary:0.#}° and +{secondary * 100f:0.#}% range" : $"+{primary:0.#}° e +{secondary * 100f:0.#}% de alcance");
                case CampaignSkillEffectType.FlashCapacity: return (CampaignText.English ? $"+{primary:0.#} charge(s)" : $"+{primary:0.#} carga(s)");
                case CampaignSkillEffectType.FlashRecharge: return (CampaignText.English ? $"−{primary * 100f:0.#}% recharge time" : $"−{primary * 100f:0.#}% de recarga");
                case CampaignSkillEffectType.MovementSpeed: return (CampaignText.English ? $"+{primary * 100f:0.#}% speed" : $"+{primary * 100f:0.#}% de velocidade");
                case CampaignSkillEffectType.PlayerHealth: return (CampaignText.English ? $"+{primary:0.#} health" : $"+{primary:0.#} de vida");
                case CampaignSkillEffectType.TowerHealth: return (CampaignText.English ? $"+{primary:0.#} max furnace health" : $"+{primary:0.#} de vida máxima da torre");
                case CampaignSkillEffectType.ExtraDash: return (CampaignText.English ? $"+{primary:0.#} dash charge" : $"+{primary:0.#} carga de dash");
                case CampaignSkillEffectType.CrystalMagnet: return (CampaignText.English ? $"+{primary:0.#} range" : $"+{primary:0.#} un. de alcance");
                case CampaignSkillEffectType.GuardianBlades: return (CampaignText.English ? $"{primary:0.#} blade(s)" : $"{primary:0.#} lâmina(s)");
                case CampaignSkillEffectType.DoubleTap: return (CampaignText.English ? $"{primary * 100f:0.#}% extra shot chance" : $"{primary * 100f:0.#}% de disparar outra bala");
                case CampaignSkillEffectType.LightGrowth: return (CampaignText.English ? $"+{primary * 100f:0.#}% radius per soul" : $"+{primary * 100f:0.#}% de raio por alma");
                case CampaignSkillEffectType.SoulDropChance: return (CampaignText.English ? $"+{primary * 100f:0.#}% soul drop chance" : $"+{primary * 100f:0.#}% de chance de cair alma");
                default: return string.Empty;
            }
        }

        private void BuyNode(CampaignSkillTreeNodeView node)
        {
            if (selected != node) SelectNode(node);
            BuySelected();
        }

        private void BuySelected()
        {
            if (RevealingFlash) return;
            CampaignSkill skill = selected != null ? (selected.SkillAsset != null ? selected.SkillAsset : FindCatalogSkill(selected.SkillId)) : null;
            if (skill == null) return;
            if (confirmation || Time.unscaledTime - lastPurchaseTime < purchaseInputCooldown) return;
            lastPurchaseTime = Time.unscaledTime;
            if (!CanPurchase(skill) || tryPurchase == null || !tryPurchase(skill))
            {
                status = profile.Rank(skill.id) >= skill.maximumRank ? CampaignText.Pick("Esta habilidade já está no máximo.", "This skill is at max level.") : GetRequirementMessage(skill);
                if (string.IsNullOrEmpty(status)) status = profile.CanBuy(skill) ? CampaignText.Pick("Compra indisponível.", "Purchase unavailable.") : CampaignText.Pick("Recursos insuficientes.", "Not enough resources.");
                selected?.Pulse(false);
                CampaignAudio.Request(CampaignCue.Error);
                purchaseErrorFeedback?.PlayFeedbacks();
                StopWalletFlash();
                int rank = profile.Rank(skill.id);
                if (!CampaignOptions.InfiniteResources && rank < skill.maximumRank && (profile.souls < skill.CostForRank(rank) ||
                    profile.Resource(skill.ResourceIdForRank(rank)) < skill.ResourceCostForRank(rank)))
                    walletFlash = StartCoroutine(FlashWallet());
                Refresh();
                return;
            }
            status = skill.effectType == CampaignSkillEffectType.WeaponUnlock
                ? CampaignText.Pick("Equipada para a próxima missão.", "Equipped for the next mission.") : skill.DisplayName + CampaignText.Pick(" melhorado.", " upgraded.");
            selected?.Pulse(true);
            purchaseFeedback?.PlayFeedbacks();
            Refresh();
            if (skill.id == CampaignProfile.FlashSkillId && profile.Rank(skill.id) == 1 && flashBranches.Count > 0)
            {
                CenterTree();
                revealStarted = Time.unscaledTime;
                CampaignAudio.Play(CampaignSound.Branches, .32f);
                RevealingFlash = true;
                AnimateBranches(0f);
            }
        }

        private void LateUpdate()
        {
            if (RevealingFlash) AnimateBranches(Time.unscaledTime - revealStarted);
        }

        private void AnimateBranches(float elapsed)
        {
            // Reveal the branches in three beats, grouped by direction.
            const float end = 3.67f;
            foreach (var edge in flashBranches)
            {
                if (!edge.gameObject.activeSelf) continue;
                var node = edge.Destination;
                Vector3 offset = node.transform.localPosition - edge.Source.transform.localPosition;
                bool vertical = Mathf.Abs(offset.y) > Mathf.Abs(offset.x);
                float start = vertical ? 1.34f : offset.x > 0 ? .07f : 2.47f;
                float arrival = vertical ? 1.60f : offset.x > 0 ? .44f : 3.34f;
                edge.DrawUntil(Mathf.InverseLerp(start, arrival, elapsed));
                node.ShowUnlock(Mathf.Clamp01((elapsed - arrival) / .33f), false);
            }
            flashBranches[0].Source.ShowUnlock(Mathf.InverseLerp(.07f, .40f, elapsed), true);
            RevealingFlash = elapsed < end;
        }

        private GameObject confirmation;
        private GameObject priorSelection;

        internal bool CancelConfirmation()
        {
            if (!confirmation) return false;
            confirmation.SetActive(false);
            Destroy(confirmation);
            confirmation = null;
            if (priorSelection && priorSelection.activeInHierarchy)
                EventSystem.current?.SetSelectedGameObject(priorSelection);
            priorSelection = null;
            return true;
        }

        private void ConfirmReturn(string question, int souls, UnityAction confirm)
        {
            if (confirmation) return;
            priorSelection = EventSystem.current?.currentSelectedGameObject;
            var root = resetButton.GetComponentInParent<Canvas>().rootCanvas.transform;
            var overlay = UIChrome.Layer(root, "Confirmação de reembolso", new Color(0, 0, .04f, .76f));
            confirmation = overlay.gameObject;
            overlay.raycastTarget = true;
            var panel = UIChrome.Layer(overlay.transform, "Aviso", Color.white);
            UIChrome.Place(panel.rectTransform, UIChrome.Center, 0, 0, 580, 265);
            UIChrome.Panel(panel);
            var title = new GameObject("Pergunta", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            title.transform.SetParent(panel.transform, false);
            UIChrome.Place(title.rectTransform, UIChrome.Center, 0, 69, 534, 82);
            title.text = question;
            title.alignment = TextAlignmentOptions.Center;
            UIChrome.Type(title, 31, true, UIChrome.T.gold);
            var detail = Instantiate(title, panel.transform);
            UIChrome.Place(detail.rectTransform, UIChrome.Center, 0, 0, 540, 62);
            detail.text = (CampaignText.English ? $"You will get {souls} souls after the {CampaignProfile.RefundFeePercent}% fee.\nAll materials will be returned." : $"Você receberá {souls} almas após a taxa de {CampaignProfile.RefundFeePercent}%.\nOs materiais serão devolvidos integralmente.");
            UIChrome.Type(detail, 22);
            Button Choice(string label, float x, bool primary, UnityAction action)
            {
                var image = UIChrome.Layer(panel.transform, label, Color.white);
                UIChrome.Place(image.rectTransform, UIChrome.Center, x, -78, 222, 54);
                image.raycastTarget = true;
                var button = image.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var caption = Instantiate(title, image.transform);
                UIChrome.Stretch(caption.rectTransform, 4);
                caption.text = label;
                UIChrome.Type(caption, 25, true);
                UIChrome.Action(button, primary);
                button.onClick.AddListener(action);
                return button;
            }
            var cancel = Choice(CampaignText.Pick("Cancelar", "Cancel"), -121, true, () => CancelConfirmation());
            var accept = Choice(CampaignText.Pick("Confirmar", "Confirm"), 121, false, () => { if (CancelConfirmation()) confirm(); });
            cancel.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = accept };
            accept.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = cancel };
            EventSystem.current?.SetSelectedGameObject(cancel.gameObject);
        }

        private void RefundSelected()
        {
            if (RevealingFlash || confirmation) return;
            CampaignSkill skill = selected != null ? selected.SkillAsset : null;
            if (skill == null || !profile.HasRefundableRank(skill)) return;
            if (profile.GetRefundBlocker(skill, catalog.skills) != null)
            {
                ApplyRefund(skill);
                return;
            }
            ConfirmReturn((CampaignText.English ? $"Refund one level of {skill.DisplayName}?" : $"Reembolsar um nível de {skill.DisplayName}?"), profile.RefundValue(skill),
                () => ApplyRefund(skill));
        }

        private void ApplyRefund(CampaignSkill skill)
        {
            lastPurchaseTime = Time.unscaledTime;
            int value = profile.RefundValue(skill);
            CampaignSkill blocker = profile.GetRefundBlocker(skill, catalog.skills);
            if (blocker != null || tryRefund == null || !tryRefund(skill))
            {
                status = blocker != null ? (CampaignText.English ? $"Refund {blocker.DisplayName} first." : $"Reembolse {blocker.DisplayName} primeiro.") : CampaignText.Pick("Nenhum nível pago para reembolsar.", "No purchased levels to refund.");
                CampaignAudio.Request(CampaignCue.Error);
                purchaseErrorFeedback?.PlayFeedbacks();
            }
            else
            {
                status = (CampaignText.English ? $"+{value} souls after fees." : $"+{value} almas após a taxa.");
                CampaignAudio.Play(CampaignSound.Refund, .29f, replacesClick: true);
                resetFeedback?.PlayFeedbacks();
            }
            Refresh();
            if (skill.id == CampaignProfile.FlashSkillId && !profile.HasFlash) CenterTree();
        }

        private void ResetSkills()
        {
            if (RevealingFlash || confirmation || profile.skillPurchases == null || profile.skillPurchases.Count == 0) return;
            int net = 0;
            foreach (var paid in profile.skillPurchases)
                if (paid != null) net += CampaignProfile.NetRefund(paid.soulsPaid);
            ConfirmReturn(CampaignText.Pick("Reiniciar todas as habilidades compradas?", "Reset all purchased skills?"), net, ApplyReset);
        }

        private void ApplyReset()
        {
            int previousBalance = profile.souls;
            resetSkills?.Invoke();
            status = (CampaignText.English ? $"Souls refunded with a {CampaignProfile.RefundFeePercent}% fee." : $"Reembolso com taxa de {CampaignProfile.RefundFeePercent}% nas almas.");
            if (profile.souls > previousBalance)
                CampaignAudio.Play(CampaignSound.RefundAll, .32f, replacesClick: true);
            resetFeedback?.PlayFeedbacks();
            Refresh();
            CenterTree();
        }

        private CampaignSkillTreeNodeView FirstVisibleNode()
        {
            foreach (CampaignSkillTreeNodeView node in nodes)
                if (node != null && node.gameObject.activeSelf) return node;
            return null;
        }

        private void RefreshWallet()
        {
            if (walletLabel == null || profile == null) return;
            var skill = selected != null ? selected.SkillAsset : null;
            int rank = skill != null ? profile.Rank(skill.id) : 0;
            bool buying = !CampaignOptions.InfiniteResources && skill != null && rank < skill.maximumRank;
            string material = buying && skill.ResourceCostForRank(rank) > 0 ? skill.ResourceIdForRank(rank) : null;
            bool lowSouls = showDeficit && buying && profile.souls < skill.CostForRank(rank);
            string lowMaterial = showDeficit && material != null && profile.Resource(material) < skill.ResourceCostForRank(rank)
                ? material : null;
            walletLabel.text = CampaignCatalog.SoulBalance(profile.souls, lowSouls ? "#FF535F" : null)
                + "    " + CampaignCatalog.MaterialBalances(profile, material, lowMaterial);
        }

        private IEnumerator FlashWallet()
        {
            for (int i = 0; i < 6; i++)
            {
                showDeficit = i % 2 == 0;
                RefreshWallet();
                yield return new WaitForSecondsRealtime(.16f);
            }
            walletFlash = null;
        }

        private void StopWalletFlash()
        {
            if (walletFlash != null) StopCoroutine(walletFlash);
            walletFlash = null;
            showDeficit = false;
        }

        private void OnDisable()
        {
            CancelConfirmation();
            StopWalletFlash();
            if (RevealingFlash)
            {
                CampaignAudio.Stop(CampaignSound.Branches);
                AnimateBranches(float.MaxValue);
            }
        }
    }

}
