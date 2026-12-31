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
        private Coroutine walletFlash;
        private bool showDeficit;
        private int controlsRevision = -1;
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
            CampaignResourceTooltip.Attach(walletLabel, campaignCatalog);
            CampaignResourceTooltip.Attach(detailCost, campaignCatalog, price: true);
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
            BindSpecializations();
            PrepareFlashBranches();
            Refresh();
            CenterTree();
        }

        // Also works in scenes authored before the five specialization nodes existed.
        private void BindSpecializations()
        {
            if (!treeScrollRect || connections.Length==0 || !connections[0])return;
            foreach(var skill in catalog.skills)
            {
                if (!skill || !skill.id.StartsWith("mastery-",StringComparison.Ordinal) ||
                    Array.Exists(nodes,n=>n && n.SkillId==skill.id))continue;
                var from=Array.Find(nodes,n=>n && n.SkillId==skill.prerequisites[0].skill.id);
                if (!from)continue;
                var node=Instantiate(from,from.transform.parent);
                node.name=skill.id;
                node.SetSkill(skill);
                ((RectTransform)node.transform).anchoredPosition=skill.editorPosition;
                treeScrollRect.Include(skill.editorPosition);
                Array.Resize(ref nodes,nodes.Length+1);
                nodes[nodes.Length-1]=node;
                var line=Instantiate(connections[0],connections[0].transform.parent);
                line.name=from.SkillId+" to "+skill.id;
                line.transform.SetAsFirstSibling();
                line.Configure(from,node);
                Array.Resize(ref connections,connections.Length+1);
                connections[connections.Length-1]=line;
            }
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
                    ? CampaignText.Format("skill.tree.view.reset.fee", net, CampaignProfile.RefundFeePercent) : CampaignText.Get("skill.tree.view.reset");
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
            if (CampaignControls.UsingPad)
            {
                treeScrollRect.StopMovement();
                treeScrollRect.content.anchoredPosition += viewport.center - (Vector2)bounds.center;
                return;
            }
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
                min = Vector2.Min(min, center - new Vector2(115f, 133f));
                max = Vector2.Max(max, center + new Vector2(115f, 88f));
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
                detailTitle.text = skill != null ? skill.DisplayName : CampaignText.Get("skill.tree.view.select.a.skill");
            if (detailIcon != null)
            {
                if (detailIcon.transform.parent is RectTransform backing)
                    UIChrome.Place(backing, Vector2.up, 59f, -61f, 70f, 70f);
                UIChrome.Place(detailIcon.rectTransform, UIChrome.Center, 0, 0, 0, 0);
                UIChrome.Icon(detailIcon, skill ? skill.TreeIcon : null, Color.white);
                detailIcon.enabled = detailIcon.sprite != null;
            }
            if (detailsLabel != null)
            {
                detailsLabel.text = string.Empty;
                UIChrome.Type(detailsLabel, UIChrome.T.copySize * 2f, false, UIChrome.T.ink);
                if (skill != null)
                {
                    string effect = FormatEffectProgress(skill, rank);
                    string rankText = skill.id == CampaignProfile.FlashSkillId && rank > 0
                        ? CampaignText.Format("skill.tree.view.level.active", rank) : CampaignText.Format("skill.tree.view.level.caps", rank, skill.maximumRank);
                    string heading = weapon && skill.GetUnlockedWeapon() ? new CampaignWeaponStats(skill.GetUnlockedWeapon()).WeaponClass(skill) : rankText;
                    detailsLabel.text = $"<color=#D7C5FF>{heading}</color>" + (weapon ? "" : "\n\n" + skill.Description);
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
                if (label != null)
                {
                    label.spriteAsset = CampaignControls.Icons;
                    label.text = maxed ? CampaignText.Get("skill.tree.view.max.level") :
                        (CampaignControls.UsingPad ? CampaignControls.SubmitIcon + " " : "") + CampaignText.Get("skill.tree.view.buy");
                }
            }
            if (refundSelectedButton != null)
            {
                refundSelectedButton.interactable = profile.HasRefundableRank(skill);
                var buttonText = refundSelectedButton.GetComponentInChildren<TMP_Text>();
                if (buttonText) buttonText.text = refundSelectedButton.interactable
                    ? CampaignText.Format("skill.tree.view.refund.fee", profile.RefundValue(skill), CampaignProfile.RefundFeePercent) : CampaignText.Get("skill.tree.view.refund");
                if (buttonText && CampaignControls.UsingPad)
                {
                    buttonText.spriteAsset = CampaignControls.Icons;
                    buttonText.text = CampaignControls.Display("<Gamepad>/buttonWest", CampaignControls.DeviceType) + " " + buttonText.text;
                }
            }
            if (statusLabel != null)
            {
                string reason = skill != null && !maxed ? GetRequirementMessage(skill) : string.Empty;
                if (skill != null && !maxed && !affordable && string.IsNullOrEmpty(reason))
                    reason = CampaignText.Get("skill.tree.view.not.enough.resources");
                statusLabel.text = string.IsNullOrEmpty(status) ? reason : status;
            }
        }

        private string GetRequirementMessage(CampaignSkill skill)
        {
            CampaignSkill conflictingSkill = profile.ConflictingSkill(skill);
            if (conflictingSkill != null) return CampaignText.Format("skill.tree.view.incompatible.with", conflictingSkill.DisplayName);
            if (skill.id == CampaignProfile.FlashSkillId && !profile.IntroVictoryClaimed && !profile.HasFlash)
                return CampaignText.FirstLightRequirement;
            if (skill.requiresFlash && !profile.HasFlash && catalog.FlashSkill != null)
                return CampaignText.Format("skill.tree.view.requires.label", catalog.FlashSkill.DisplayName);
            if (profile.MeetsSkillRequirements(skill)) return string.Empty;
            List<string> missing = new List<string>();
            foreach (CampaignSkillPrerequisite prerequisite in skill.prerequisites)
                if (prerequisite != null && prerequisite.skill != null && profile.Rank(prerequisite.skill.id) < prerequisite.minimumRank)
                    missing.Add(prerequisite.skill.DisplayName + CampaignText.Get("skill.tree.view.level") + prerequisite.minimumRank);
            return missing.Count > 0 ? CampaignText.Get("skill.tree.view.requires") + string.Join(skill.requireAllPrerequisites ? CampaignText.Get("skill.tree.view.and") : CampaignText.Get("skill.tree.view.or"), missing) : CampaignText.Get("skill.tree.view.prerequisite.unavailable");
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
                return CampaignText.Get("skill.tree.view.the.first.purchase.unlocks.flash");
            if (skill.effectType == CampaignSkillEffectType.GunCritical)
            {
                string text = CampaignText.Format("skill.tree.view.current.chance", skill.EffectAtRank(rank).x);
                if (rank >= skill.maximumRank) return text;
                return text + CampaignText.Format("skill.tree.view.next.level.critical.chance", skill.EffectAtRank(rank + 1).x);
            }

            Vector2 current = skill.EffectAtRank(rank);
            if (skill.effectType == CampaignSkillEffectType.SoulDropChance)
            {
                var chances = new List<string>();
                foreach (var planet in catalog.planets)
                    if (planet != null && planet.AvailableInEdition)
                        chances.Add($"{planet.displayName}   {planet.SoulChance(current.x) * 100f:0.#}%");
                return string.Join("\n", chances);
            }
            bool hasNextEffect = rank < skill.maximumRank && rank + 1 >= Mathf.Max(1, skill.effectStartsAtRank);
            string currentText = FormatEffectValue(skill, current.x, current.y);
            if (string.IsNullOrEmpty(currentText)) return string.Empty;
            if (!hasNextEffect) return CampaignText.Get("skill.tree.view.current.bonus") + currentText;
            Vector2 next = skill.EffectAtRank(rank + 1);
            string nextText = FormatEffectValue(skill, next.x, next.y);
            return CampaignText.Get("skill.tree.view.current") + currentText + CampaignText.Get("skill.tree.view.next") + nextText;
        }

        internal static string FormatEffectValue(CampaignSkill skill, float primary, float secondary)
        {
            switch (skill.effectType)
            {
                case CampaignSkillEffectType.CatCourier:
                case CampaignSkillEffectType.ChainFlash:
                case CampaignSkillEffectType.RailShot:
                case CampaignSkillEffectType.SoulBurst:
                case CampaignSkillEffectType.SolarWake:
                case CampaignSkillEffectType.Sanctuary:
                    return primary>0 ? "1 / 1" : "0 / 1";
                case CampaignSkillEffectType.FurnaceRepair:
                    return primary > 0 ? CampaignText.Format("skill.tree.repair-cost", CampaignCatalog.ResourceIcon("almas") + (11 - Mathf.RoundToInt(primary))) : "—";
                case CampaignSkillEffectType.GunDamage: return CampaignText.Format("skill.tree.view.damage", primary * 100f);
                case CampaignSkillEffectType.FlashRepulsion: return CampaignText.Format("skill.tree.view.units.s.radius", primary, secondary);
                case CampaignSkillEffectType.FlashConePush: return CampaignText.Format("skill.tree.view.units.s.max.push", primary);
                case CampaignSkillEffectType.FlashDuration: return CampaignText.Format("skill.tree.view.duration", primary * 100f);
                case CampaignSkillEffectType.FlashArea: return CampaignText.Format("skill.tree.view.and.range", primary, secondary * 100f);
                case CampaignSkillEffectType.FlashCapacity: return CampaignText.Format("skill.tree.charges", primary);
                case CampaignSkillEffectType.FlashRecharge: return CampaignText.Format("skill.tree.view.recharge.time", primary * 100f);
                case CampaignSkillEffectType.MovementSpeed: return CampaignText.Format("skill.tree.view.speed", primary * 100f);
                case CampaignSkillEffectType.DeliverySpeed:
                case CampaignSkillEffectType.ImpactResistance: return $"{primary * 100f:0}%";
                case CampaignSkillEffectType.TowerHealth: return CampaignText.Format("skill.tree.view.max.furnace.health", primary);
                case CampaignSkillEffectType.ExtraDash: return CampaignText.Format("skill.tree.view.dash.charge", primary);
                case CampaignSkillEffectType.CrystalMagnet: return CampaignText.Format("skill.tree.view.range", primary);
                case CampaignSkillEffectType.GuardianBlades: return CampaignText.Format("skill.tree.blades", primary);
                case CampaignSkillEffectType.DoubleTap: return CampaignText.Format("skill.tree.view.extra.shot.chance", primary * 100f);
                case CampaignSkillEffectType.LightGrowth: return CampaignText.Format("skill.tree.view.radius.per.soul", primary * 100f);
                case CampaignSkillEffectType.SoulDropChance: return CampaignText.Format("skill.tree.view.soul.drop.chance", primary * 100f);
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
                status = profile.Rank(skill.id) >= skill.maximumRank ? CampaignText.Get("skill.tree.view.this.skill.is.at.max.level") : GetRequirementMessage(skill);
                if (string.IsNullOrEmpty(status)) status = profile.CanBuy(skill) ? CampaignText.Get("skill.tree.view.purchase.unavailable") : CampaignText.Get("skill.tree.view.not.enough.resources.label");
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
                ? CampaignText.Get("skill.tree.view.equipped.for.the.next.mission") : skill.DisplayName + CampaignText.Get("skill.tree.view.upgraded");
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
            if (controlsRevision != CampaignControls.Revision)
            {
                controlsRevision = CampaignControls.Revision;
                if (profile != null && selected) RefreshDetails();
            }
            if (RevealingFlash) AnimateBranches(Time.unscaledTime - revealStarted);
            if (!CampaignControls.UsingPad || confirmation || !treeScrollRect || CampaignJourneyPopup.IsOpen || CampaignPanel.Blocking) return;
            if (CampaignControls.PadViewport(out var delta, out float scale))
            {
                treeScrollRect.StopMovement();
                treeScrollRect.content.anchoredPosition -= delta;
                treeScrollRect.Zoom(scale);
            }
            if (UnityEngine.InputSystem.Gamepad.current?.buttonWest.wasPressedThisFrame == true &&
                refundSelectedButton && refundSelectedButton.interactable && !CampaignInterface.Switching) RefundSelected();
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
        internal bool Confirming => confirmation;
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
            UIChrome.Place(panel.rectTransform, UIChrome.Center, 0, 0, 690, 318);
            UIChrome.Panel(panel);
            var title = new GameObject("Pergunta", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            title.transform.SetParent(panel.transform, false);
            UIChrome.Place(title.rectTransform, UIChrome.Center, 0, 86, 642, 95);
            title.text = question;
            title.alignment = TextAlignmentOptions.Center;
            UIChrome.Title(title, 31, UIChrome.T.gold);
            var detail = Instantiate(title, panel.transform);
            UIChrome.Place(detail.rectTransform, UIChrome.Center, 0, 0, 638, 82);
            detail.text = CampaignText.Format("skill.tree.refund.details", souls, CampaignProfile.RefundFeePercent);
            UIChrome.Type(detail, 28, false, UIChrome.T.ink);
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
            var cancel = Choice(CampaignText.Get("skill.tree.view.cancel"), -121, true, () => CancelConfirmation());
            var accept = Choice(CampaignText.Get("skill.tree.view.confirm"), 121, false, () => { if (CancelConfirmation()) confirm(); });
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
            ConfirmReturn(CampaignText.Format("skill.tree.view.refund.one.level.of", skill.DisplayName), profile.RefundValue(skill),
                () => ApplyRefund(skill));
        }

        private void ApplyRefund(CampaignSkill skill)
        {
            lastPurchaseTime = Time.unscaledTime;
            int value = profile.RefundValue(skill);
            CampaignSkill blocker = profile.GetRefundBlocker(skill, catalog.skills);
            if (blocker != null || tryRefund == null || !tryRefund(skill))
            {
                status = blocker != null ? CampaignText.Format("skill.tree.view.refund.first", blocker.DisplayName) : CampaignText.Get("skill.tree.view.no.purchased.levels.to.refund");
                CampaignAudio.Request(CampaignCue.Error);
                purchaseErrorFeedback?.PlayFeedbacks();
            }
            else
            {
                status = CampaignText.Format("skill.tree.view.souls.after.fees", value);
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
            ConfirmReturn(CampaignText.Get("skill.tree.view.reset.all.purchased.skills"), net, ApplyReset);
        }

        private void ApplyReset()
        {
            int previousBalance = profile.souls;
            resetSkills?.Invoke();
            status = CampaignText.Format("skill.tree.view.souls.refunded.with.a.fee", CampaignProfile.RefundFeePercent);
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
