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
        private bool saveFailed;
        internal void ReportSaveFailure() => saveFailed = true;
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
                if (!skill || string.IsNullOrEmpty(skill.id) || !skill.id.StartsWith("mastery-",StringComparison.Ordinal) ||
                    Array.Exists(nodes,n=>n && n.SkillId==skill.id))continue;
                if (skill.prerequisites == null || skill.prerequisites.Length == 0 || !skill.prerequisites[0]?.skill)
                    continue;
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
            RefreshWeaponShortcut();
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

        private CampaignSkillTreeNodeView nextWeapon;
        private Button weaponShortcut;
        private TMP_Text weaponCaption;

        private void RefreshWeaponShortcut()
        {
            nextWeapon = null;
            if (profile.HasFlash && resetButton)
            {
                foreach (var node in nodes)
                {
                    var gun = node ? node.SkillAsset : null;
                    if (!gun || gun.effectType != CampaignSkillEffectType.WeaponUnlock || profile.Rank(gun.id) > 0 ||
                        !node.gameObject.activeSelf || !profile.MeetsSkillRequirements(gun)) continue;
                    if (!nextWeapon || gun.CostForRank(0) < nextWeapon.SkillAsset.CostForRank(0)) nextWeapon = node;
                }
            }
            if (!nextWeapon)
            {
                if (weaponShortcut) weaponShortcut.gameObject.SetActive(false);
                return;
            }
            if (!weaponShortcut)
            {
                var image = UIChrome.Layer(resetButton.transform.parent, "Next weapon", Color.white);
                image.raycastTarget = true;
                UIChrome.Place(image.rectTransform, Vector2.right, -536, 44, 364, 40);
                weaponShortcut = image.gameObject.AddComponent<Button>();
                weaponShortcut.targetGraphic = image;
                weaponCaption = new GameObject("Weapon caption", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                weaponCaption.rectTransform.SetParent(image.transform, false);
                UIChrome.Stretch(weaponCaption.rectTransform, 4);
                UIChrome.Type(weaponCaption, 21, true);
                weaponCaption.alignment = TextAlignmentOptions.Center;
                weaponCaption.enableAutoSizing = true;
                weaponCaption.fontSizeMin = 13;
                weaponCaption.fontSizeMax = 21;
                CampaignButtonFeedback.Attach(weaponShortcut);
                UIChrome.Action(weaponShortcut);
                weaponShortcut.onClick.AddListener(() =>
                {
                    if (!nextWeapon || RevealingFlash || Confirming) return;
                    SelectNode(nextWeapon);
                    if (nextWeapon && nextWeapon.NodeButton)
                        EventSystem.current?.SetSelectedGameObject(nextWeapon.NodeButton.gameObject);
                });
            }
            weaponShortcut.gameObject.SetActive(true);
            var weapon = nextWeapon.SkillAsset;
            weaponCaption.text = CampaignText.Format(CanPurchase(weapon) ? "skill.gun.ready" : "skill.gun.next", weapon.DisplayName);
        }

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

        private CampaignSkillDetail detailPanel;
        private int detailLanguage = -1;
        private TMP_FontAsset detailFace;
        private float detailSize;

        private void RefreshDetails()
        {
            var skill = selected ? selected.SkillAsset : null;
            if (!skill) return;
            detailLanguage = CampaignText.CurrentIndex;
            detailFace = detailsLabel.font;
            detailSize = detailsLabel.fontSizeMax;
            int rank = profile.Rank(skill.id);
            bool maxed = rank >= skill.maximumRank;
            bool affordable = CanPurchase(skill);
            buySelectedButton.interactable = true;
            refundSelectedButton.interactable = profile.HasRefundableRank(skill);
            string reason = maxed ? "" : GetRequirementMessage(skill);
            if (!maxed && !affordable && string.IsNullOrEmpty(reason))
                reason = CampaignText.Get("skill.tree.view.not.enough.resources");
            detailPanel ??= new CampaignSkillDetail(detailTitle, detailsLabel, detailCost, statusLabel,
                detailIcon, buySelectedButton, refundSelectedButton);
            detailPanel.Show(skill, profile, rank, affordable, refundSelectedButton.interactable,
                string.IsNullOrEmpty(status) ? reason : status, SpecialDescription(skill, rank));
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

        private string SpecialDescription(CampaignSkill skill, int rank)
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
            Vector2 current = skill.EffectAtRank(rank);
            if (skill.effectType == CampaignSkillEffectType.SoulDropChance)
            {
                var chances = new List<string>();
                foreach (var planet in catalog.planets)
                    if (planet != null && planet.AvailableInEdition)
                        chances.Add($"{planet.displayName}   {planet.SoulChance(current.x) * 100f:0.#}%");
                return string.Join("\n", chances);
            }
            return string.Empty;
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
            saveFailed = false;
            if (!CanPurchase(skill) || tryPurchase == null || !tryPurchase(skill))
            {
                status = saveFailed ? CampaignText.Get("save.error") : profile.Rank(skill.id) >= skill.maximumRank ? CampaignText.Get("skill.tree.view.this.skill.is.at.max.level") : GetRequirementMessage(skill);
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
            detailPanel?.Fit();
            if (controlsRevision != CampaignControls.Revision || detailLanguage != CampaignText.CurrentIndex ||
                (detailsLabel && (detailFace != detailsLabel.font || !Mathf.Approximately(detailSize, detailsLabel.fontSizeMax))))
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
            const float duration = .66f;
            const float end = 3.34f + duration;
            foreach (var edge in flashBranches)
            {
                if (!edge.gameObject.activeSelf) continue;
                var node = edge.Destination;
                Vector3 offset = node.transform.localPosition - edge.Source.transform.localPosition;
                bool vertical = Mathf.Abs(offset.y) > Mathf.Abs(offset.x);
                float start = vertical ? 1.34f : offset.x > 0 ? .07f : 2.47f;
                float arrival = vertical ? 1.60f : offset.x > 0 ? .44f : 3.34f;
                edge.DrawUntil(Mathf.InverseLerp(start, arrival, elapsed));
                node.ShowUnlock(Mathf.Clamp01((elapsed - arrival) / duration), false);
            }
            flashBranches[0].Source.ShowUnlock(Mathf.InverseLerp(.07f, .07f + duration, elapsed), true);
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
            saveFailed = false;
            if (blocker != null || tryRefund == null || !tryRefund(skill))
            {
                status = saveFailed ? CampaignText.Get("save.error") : blocker != null ? CampaignText.Format("skill.tree.view.refund.first", blocker.DisplayName) : CampaignText.Get("skill.tree.view.no.purchased.levels.to.refund");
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
            saveFailed = false;
            resetSkills?.Invoke();
            if (saveFailed)
            {
                status = CampaignText.Get("save.error");
                purchaseErrorFeedback?.PlayFeedbacks();
                Refresh();
                return;
            }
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
