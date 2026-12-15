using System;
using TMPro;
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class CampaignShipJourney
    {
        private const string FirstStep = "ship-first-step";
        private const string BoardVisited = "ship-board-visited";
        private const string SkillStationVisited = "ship-skill-station-visited";
        private const string BoardAfterPurchase = "ship-board-after-flash";

        private readonly CampaignProfile profile;
        private readonly BaseStationInteractable board;
        private readonly BaseStationInteractable skillStation;
        private readonly PlayerInputHandler input;
        private readonly TMP_Text hudTemplate;
        private readonly TMP_SpriteAsset controlGlyphs;
        private TMP_Text moveGlyph, boardMarker;
        private BaseStationInteractable destination;
        private Vector2 walkStart;
        private bool arrived;

        public CampaignShipJourney(CampaignBaseController controller, BaseStationInteractable[] stations,
            PlayerInputHandler input, TMP_Text hudTemplate, TMP_SpriteAsset controlGlyphs)
        {
            profile = controller.Profile;
            this.input = input;
            this.hudTemplate = hudTemplate;
            this.controlGlyphs = controlGlyphs;
            board = Array.Find(stations, s => s.BelongsTo(controller) && s.StationType == BaseStationType.MissionBoard);
            skillStation = Array.Find(stations, s => s.BelongsTo(controller) && s.StationType == BaseStationType.SkillTree);
        }

        public bool HasPendingPurchaseHint => profile.HasFlash && profile.HasJourneyHint(SkillStationVisited) &&
            !profile.HasJourneyHint("flash-purchased") && !profile.HasJourneyHint(BoardAfterPurchase);

        public void Enter()
        {
            if (!profile.IntroVictoryClaimed)
            {
                bool firstVisit = !profile.HasJourneyHint(BoardVisited);
                if (!arrived && firstVisit && board != null && input != null)
                {
                    Vector2 center = board.transform.position;
                    Vector2 towardSpawn = (Vector2)input.transform.position - center;
                    if (towardSpawn.sqrMagnitude < .01f) towardSpawn = Vector2.down;
                    Vector2 landing = center + towardSpawn.normalized * (Mathf.Sqrt(board.InteractionRadiusSquared) + .85f);
                    input.transform.position = new Vector3(landing.x, landing.y, input.transform.position.z);
                    if (input.TryGetComponent(out Rigidbody2D body)) body.position = landing;
                }
                arrived = true;
                Highlight(board);
                if (firstVisit)
                {
                    if (input != null && !profile.HasJourneyHint(FirstStep))
                    {
                        walkStart = input.transform.position;
                        ShowMoveGlyph();
                    }
                    CampaignJourneyPopup.Show(profile, "nav-board");
                }
            }
            else if (!profile.HasFlash)
            {
                Highlight(skillStation);
                if (!profile.HasJourneyHint(SkillStationVisited))
                    CampaignJourneyPopup.Show(profile, "nav-skills", target: skillStation != null ? skillStation.transform : null);
            }
            else if (!profile.HasJourneyHint(BoardAfterPurchase) && (HasPendingPurchaseHint || profile.HasJourneyHint("flash-purchased")))
            {
                Highlight(board);
            }
        }

        public void SuggestUpgrades()
        {
            CampaignJourneyPopup.Show(profile, "velaria-upgrades", target: skillStation != null ? skillStation.transform : null);
        }

        public void VisitBoard()
        {
            if (!profile.IntroVictoryClaimed) Remember(BoardVisited);
            if (profile.HasFlash && !profile.HasJourneyHint(BoardAfterPurchase))
                Remember(BoardAfterPurchase);
            Hide();
        }

        public void VisitSkillStation()
        {
            if (profile.IntroVictoryClaimed && !profile.HasFlash) Remember(SkillStationVisited);
            Hide();
        }

        private void Remember(string key)
        {
            if (profile.HasJourneyHint(key)) return;
            profile.MarkJourneyHint(key);
            profile.Save();
        }

        private void Highlight(BaseStationInteractable target)
        {
            if (destination == target) return;
            destination?.SetJourneyTarget(false);
            destination = target;
            destination?.SetJourneyTarget(true);
            if (destination && destination == board && hudTemplate && !boardMarker)
            {
                boardMarker = UnityEngine.Object.Instantiate(hudTemplate, hudTemplate.canvas.rootCanvas.transform, false);
                boardMarker.name = "Setor de expedições";
                boardMarker.text = "EXPEDIÇÕES\n▼";
                boardMarker.raycastTarget = false;
                boardMarker.enabled = true;
                boardMarker.alignment = TextAlignmentOptions.Center;
                UIChrome.Type(boardMarker, 22, true, UIChrome.T.gold);
                UIChrome.Shadow(boardMarker);
                UIChrome.Place(boardMarker.rectTransform, new Vector2(.5f, .5f), 0, 0, 210, 60);
            }
            if (boardMarker) boardMarker.gameObject.SetActive(destination == board);
            UpdateMarker();
        }

        private void UpdateMarker()
        {
            if (!boardMarker || destination != board || !Camera.main) return;
            var root = (RectTransform)boardMarker.transform.parent;
            Vector2 screen = Camera.main.WorldToScreenPoint(board.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            local.y += 101f + 4f * Mathf.Sin(Time.unscaledTime * 4);
            boardMarker.rectTransform.anchoredPosition = new Vector2(
                Mathf.Clamp(local.x, root.rect.xMin + 105f, root.rect.xMax - 105f),
                Mathf.Clamp(local.y, root.rect.yMin + 35f, root.rect.yMax - 35f));
        }

        public void Hide()
        {
            Highlight(null);
            if (moveGlyph != null) moveGlyph.gameObject.SetActive(false);
        }

        private Transform keys;

        private void ShowMoveGlyph()
        {
            if (hudTemplate == null || input == null) return;
            if (moveGlyph == null)
            {
                moveGlyph = UnityEngine.Object.Instantiate(hudTemplate, hudTemplate.canvas.rootCanvas.transform, false);
                moveGlyph.name = "Primeiro passo";
                moveGlyph.raycastTarget = false;
                moveGlyph.spriteAsset = controlGlyphs;
                moveGlyph.alignment = TextAlignmentOptions.Center;
                moveGlyph.richText = true;
                moveGlyph.enableAutoSizing = false;
                moveGlyph.fontSize = 20;
                RectTransform rect = moveGlyph.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
                rect.pivot = new Vector2(.5f, 0f);
                rect.sizeDelta = new Vector2(180f, 76f);
                rect.anchoredPosition = new Vector2(0f, 22f);
                keys = new GameObject("Movimento",typeof(RectTransform)).transform;
                keys.SetParent(rect,false);
                CampaignPrompt.Key(keys,"W",0,20);
                CampaignPrompt.Key(keys,"A",-42,-18);
                CampaignPrompt.Key(keys,"S",0,-18);
                CampaignPrompt.Key(keys,"D",42,-18);
            }
            moveGlyph.gameObject.SetActive(true);
            moveGlyph.enabled = true;
            UpdateMoveGlyph();
        }

        public void UpdateMoveGlyph()
        {
            UpdateMarker();
            if (moveGlyph == null || !moveGlyph.isActiveAndEnabled || input == null) return;
            bool keyboard = input.CurrentPromptDevice == InputPromptDeviceType.KeyboardMouse;
            keys.gameObject.SetActive(keyboard);
            moveGlyph.text = keyboard ? string.Empty : "<size=160%><sprite name=\"LEFT_ANALOG\"></size>";
        }

        public void CheckFirstStep()
        {
            if (moveGlyph == null || !moveGlyph.isActiveAndEnabled || input == null ||
                ((Vector2)input.transform.position - walkStart).sqrMagnitude < .01f) return;
            moveGlyph.gameObject.SetActive(false);
            Remember(FirstStep);
        }
    }
}
