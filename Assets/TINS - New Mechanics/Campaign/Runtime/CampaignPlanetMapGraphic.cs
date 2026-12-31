using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    internal enum CampaignDestinationState { Locked, Available, Purified }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CampaignPlanetMapGraphic : MaskableGraphic
    {
        [SerializeField] private RectTransform sun;
        [SerializeField] private TMPro.TMP_Text sunStatus;
        [SerializeField] private CampaignPlanetMarker[] markers;
        [SerializeField] private Color blocked = new Color32(130, 139, 170, 255);
        [SerializeField] private Color available = new Color32(242, 192, 120, 255);
        [SerializeField] private Color purified = new Color32(119, 221, 191, 255);
        [SerializeField] private Color orbit = new Color32(55, 73, 105, 125);

        private IReadOnlyList<CampaignPlanetMarker> orderedMarkers;
        private readonly List<CampaignPlanetGrid.Route> routes = new();
        private CampaignPlanetMarker signalFrom, signalTo;
        private float signalTravel, signalPulse;
        private bool routeClearanceChanged;

        internal void ShowRouteSignal(CampaignPlanetMarker from, CampaignPlanetMarker to, float travel, float pulse)
        {
            // Reserve the arrival ring's clearance for the full trip, before the node unlocks.
            if (signalTo != to) routeClearanceChanged = true;
            signalFrom = from;
            signalTo = to;
            signalTravel = Mathf.Clamp01(travel);
            signalPulse = Mathf.Clamp01(pulse);
            SetVerticesDirty();
        }

        private bool sunLit;
        private RawImage nodoa;
        private const int NodoaColumns = 12, NodoaRows = 8;
        private const float NodoaScale = 112f / 57f;
        private float animationTime;
        private float screenPixel = 1f;
        private readonly CampaignNodoaLinks links = new();
        private Texture2D nodoaIdle, nodoaReaction;
        private CampaignNodoaSelectionGraphic selectionOverlay;
        private int rotationFrame;
        private CampaignPlanetMapViewport viewport;
        internal bool NodoaRecoilPlaying => links.Playing;

        internal void SyncNodoa(CampaignCatalog catalog, CampaignProfile profile)
        {
            links.Sync(sun, catalog, profile, profile.logbook.sunFreed,
                profile.HasNodoaRecoil, profile.FinishNodoaRecoil);
        }

        internal void SetRotationFrame(int frame) => rotationFrame = frame;

        internal Color Tint(CampaignDestinationState state) => state switch
        {
            CampaignDestinationState.Purified => purified,
            CampaignDestinationState.Available => available,
            _ => blocked
        };

        internal void Bind(CampaignCatalog catalog, IReadOnlyList<CampaignPlanetMarker> campaignOrder)
        {
            orderedMarkers = campaignOrder;
            viewport = GetComponentInParent<CampaignPlanetMapViewport>(true);
            links.Bind(sun, campaignOrder);
            if (!selectionOverlay)
            {
                selectionOverlay = new GameObject("Anéis e progresso", typeof(RectTransform), typeof(CanvasRenderer),
                    typeof(CampaignNodoaSelectionGraphic)).GetComponent<CampaignNodoaSelectionGraphic>();
                selectionOverlay.rectTransform.SetParent(rectTransform.parent, false);
                UIChrome.Stretch(selectionOverlay.rectTransform);
                selectionOverlay.raycastTarget = false;
                selectionOverlay.Bind(this);
            }
            sites.Clear();
            step = 0;
            routes.Clear();
            for (int i = 0; i < campaignOrder.Count; i++)
            {
                CampaignPlanetMarker destination = campaignOrder[i];
                if (destination == null || catalog.planets[i]?.prerequisitePlanetIds == null) continue;
                foreach (string requiredId in catalog.planets[i].prerequisitePlanetIds)
                {
                    int sourceIndex = catalog.IndexOf(requiredId);
                    if (sourceIndex >= 0 && campaignOrder[sourceIndex] != null)
                        routes.Add(new CampaignPlanetGrid.Route(campaignOrder[sourceIndex], destination));
                }
            }
            SetVerticesDirty();
        }

        private Button finale;
        internal Button SunButton => finale;

        internal void ShowSun(bool lit,bool ready,System.Action travel)
        {
            sunLit = lit;
            if(sun && ready && !finale)
            {
                var hit=UIChrome.Layer(sun,"Sun destination",new Color(0,0,0,0));
                UIChrome.Stretch(hit.rectTransform);
                hit.raycastTarget=true;
                finale=hit.gameObject.AddComponent<Button>();
                finale.targetGraphic=hit;
                var palette=finale.colors;
                palette.normalColor=Color.clear;
                palette.highlightedColor=palette.selectedColor=new Color(1,.78f,.2f,.24f);
                finale.colors=palette;
                hit.color=Color.white;
                finale.onClick.AddListener(()=>travel());
                CampaignButtonFeedback.Attach(finale);
            }
            if(finale)finale.gameObject.SetActive(ready);
            if (sun != null && sun.TryGetComponent(out Image art)) art.enabled = !lit;
            if (!lit && sun && !nodoa) CreateNodoa();
            if (nodoa)
            {
                nodoa.enabled = !lit;
                if (!lit) UpdateNodoa();
            }
            if (sunStatus != null)
            {
                sunStatus.text = lit ? CampaignText.Get("planet.map.graphic.sun.restored") : CampaignText.Get("planet.map.graphic.extinguished.sun");
                if(ready)sunStatus.text=CampaignText.Get("final.launch");
                sunStatus.color = lit || ready ? new Color32(255, 212, 115, 255) : blocked;
                if (sun)
                {
                    float height = sun.rect.height * (nodoa && !lit ? NodoaScale : 1f);
                    sunStatus.rectTransform.anchoredPosition = sun.anchoredPosition + Vector2.down * (height * .5f + 12f);
                }
            }
            SetVerticesDirty();
        }

        private void CreateNodoa()
        {
            // Nodoa-Idle.aseprite without the "Sol apagado" layer. Keep the existing sun and orbit.
            var sheet = Resources.Load<Texture2D>("PlanetMap/Nodoa-112");
            if (!sheet) return;
            nodoaIdle = sheet;
            nodoa = new GameObject("Nódoa", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            nodoa.texture = sheet;
            nodoa.raycastTarget = false;
            var rect = nodoa.rectTransform;
            rect.SetParent(sun, false);
            rect.anchorMin = Vector2.one * (.5f - NodoaScale * .5f);
            rect.anchorMax = Vector2.one * (.5f + NodoaScale * .5f);
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
        }

        private void UpdateNodoa()
        {
            int reaction = links.ReactionFrame;
            if (reaction >= 0 && !nodoaReaction)
                nodoaReaction = Resources.Load<Texture2D>("PlanetMap/Elo/Olhos");
            bool reacting = reaction >= 0 && nodoaReaction;
            int frame = reacting ? reaction : links.CoreFrame;
            int columns = reacting ? 8 : NodoaColumns, rows = reacting ? 8 : NodoaRows;
            nodoa.texture = reacting ? nodoaReaction : nodoaIdle;
            nodoa.uvRect = new Rect((frame % columns) / (float)columns,
                (rows - 1 - frame / columns) / (float)rows, 1f / columns, 1f / rows);
        }

        private void LateUpdate()
        {
            if (!CampaignJourneyPopup.IsOpen && !CampaignPanel.Blocking &&
                !CampaignInterface.Switching && !CampaignMissionVignette.IsLoading &&
                (!viewport || !viewport.IsManipulating))
                links.Tick(Time.unscaledDeltaTime);
            links.Render(rotationFrame);
            float time = Mathf.Floor(Time.unscaledTime * 24f) / 24f;
            if (time == animationTime) return;
            animationTime = time;
            if (nodoa && !sunLit) UpdateNodoa();
            if (selectionOverlay) selectionOverlay.SetVerticesDirty();
            // The animated tentacles have their own renderers. Leave the static chart on the GPU.
            bool redraw = PrepareGrid() || !selectionOverlay || sunLit || signalTo || (viewport && viewport.IsManipulating);
            foreach (var route in routes) redraw |= route.To.State == CampaignDestinationState.Available;
            if (redraw) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            PrepareGrid();
            if (canvas != null)
            {
                Canvas root = canvas.rootCanvas;
                float relativeScale = root.transform.InverseTransformVector(rectTransform.TransformVector(Vector3.right)).magnitude;
                screenPixel = 1f / Mathf.Max(.01f, root.scaleFactor * relativeScale);
            }
            if (sun != null)
            {
                Vector2 center = CenterOf(sun);
                Color orbitTint = sunLit ? new Color32(246, 165, 87, 145) : orbit;
                Ellipse(mesh, center, sun.rect.size * .5f + Vector2.one * 5f, 1, orbitTint);
                Color orbitColor = sunLit ? Alpha(orbitTint, .55f) : new Color32(29, 39, 58, 255);
                foreach (var cell in visibleOrbits) Cell(mesh, origin, cell, orbitColor);
                if (sunLit) DrawSolarSurface(mesh, center);
            }

            foreach (var route in routes) DrawRoute(mesh, route);
            foreach (var pair in sites)
                if (!pair.Value.Double && pair.Key.State == CampaignDestinationState.Locked)
                    DrawMarker(mesh, pair.Key, pair.Value);
            if (!selectionOverlay) PopulateSelections(mesh);
        }

        private sealed class Site
        {
            internal Vector2 Center;
            internal Vector2 Offset;
            internal float Pitch;
            internal int Side;
            internal bool Focus;
            internal bool Double;
            internal CampaignDestinationState State;
            internal int Radius => Side / 2 + (Double ? 8 : 4);
        }

        private readonly Dictionary<CampaignPlanetMarker, Site> sites = new();
        private readonly List<float> pitches = new();
        private readonly List<Vector2Int> visibleOrbits = new();
        private float step;
        private Vector2 origin;

        private bool PrepareGrid()
        {
            var destinations = orderedMarkers ?? markers;
            if (destinations == null) return false;
            bool pointer = false;
            for (int i = 0; i < destinations.Count; i++)
                pointer |= destinations[i] && destinations[i].IsHovered;

            Vector2 center = sun ? CenterOf(sun) : Vector2.zero;
            bool changed = step <= 0 || (origin - center).sqrMagnitude > .000001f;
            bool updateRoutes = routeClearanceChanged;
            routeClearanceChanged = false;
            for (int i = 0; i < destinations.Count; i++)
            {
                var marker = destinations[i];
                if (!marker || !marker.PlanetArt) continue;
                if (!sites.TryGetValue(marker, out var site)) sites.Add(marker, site = new Site());
                bool focus = marker.IsHovered || (!pointer && marker.IsFocused);
                updateRoutes |= site.Focus != focus || site.State != marker.State;
                site.Focus = focus;
                site.State = marker.State;
                bool outer = site.Focus || marker.State == CampaignDestinationState.Available;
                updateRoutes |= site.Double != outer;
                site.Double = outer;

                var art = marker.PlanetArt;
                int side = art.sprite ? Mathf.RoundToInt(art.sprite.rect.width) : CampaignPlanetGrid.Reference(marker.PlanetId).side;
                Vector2 position = CenterOf(art.rectTransform);
                float pitch = RestDiameter(marker) / Mathf.Max(side, 1);
                if (site.Side == side && Mathf.Abs(site.Pitch - pitch) < .0001f &&
                    (site.Center - position).sqrMagnitude < .000001f) continue;
                site.Center = position;
                site.Side = side;
                site.Pitch = pitch;
                changed = true;
            }

            if (changed)
            {
                origin = center;
                pitches.Clear();
                foreach (var site in sites.Values)
                    if (site.Pitch > 0) pitches.Add(site.Pitch);
                if (pitches.Count == 0) return false;
                pitches.Sort();
                step = (pitches[(pitches.Count - 1) / 2] + pitches[pitches.Count / 2]) * .5f;
                foreach (var site in sites.Values)
                    site.Offset = new Vector2(site.Center.x - origin.x, origin.y - site.Center.y) / step;

                visibleOrbits.Clear();
                foreach (var cell in CampaignPlanetGrid.Orbits)
                    if (!InsidePlanet(cell)) visibleOrbits.Add(cell);
            }
            if (!changed && !updateRoutes) return false;
            foreach (var route in routes)
            {
                var a = sites[route.From];
                var b = sites[route.To];
                route.Update(a.Offset, b.Offset, a.Radius, route.To == signalTo ? b.Side / 2 + 8 : b.Radius);
            }
            return true;
        }

        private bool InsidePlanet(Vector2 cell)
        {
            cell += Vector2.one * .5f;
            foreach (var site in sites.Values)
            {
                float radius = site.Side * .5f + 4;
                if ((site.Offset - cell).sqrMagnitude <= radius * radius) return true;
            }
            return false;
        }

        private void Cell(VertexHelper mesh, Vector2 anchor, Vector2Int cell, Color tint)
        {
            Vector2 offset = new Vector2(cell.x + .5f, -cell.y - .5f) * step;
            Quad(mesh, anchor + offset, Vector2.one * step, tint);
        }

        private void Ring(VertexHelper mesh, Vector2 anchor, int diameter, Color tint)
        {
            foreach (var cell in CampaignPlanetGrid.Ring(diameter)) Cell(mesh, anchor, cell, tint);
        }

        internal void PopulateSelections(VertexHelper mesh)
        {
            if (step <= 0) PrepareGrid();
            foreach (var pair in sites)
            {
                var marker = pair.Key;
                var site = pair.Value;
                if (site.Double || marker.State == CampaignDestinationState.Purified)
                    DrawMarker(mesh, marker, site);
                DrawMeter(mesh, marker);
            }
        }

        private void DrawSolarSurface(VertexHelper mesh, Vector2 center)
        {
            const int cells = 23;
            const int middle = cells / 2;
            float size = Mathf.Min(sun.rect.width, sun.rect.height) / cells;
            float shift = Mathf.Floor(animationTime * 2f);
            for (int y = -middle; y <= middle; y++)
            {
                for (int x = -middle; x <= middle; x++)
                {
                    int distance = x * x + y * y;
                    if (distance > 121) continue;
                    float band = Mathf.Sin((x - y + shift) * .33f) + Mathf.Cos((x + y * 2f) * .36f);
                    Color32 shade = distance >= 104 ? new Color32(242, 133, 55, 255)
                        : band > .38f ? new Color32(255, 239, 164, 255)
                        : band < -.32f ? new Color32(242, 166, 61, 255)
                        : new Color32(255, 206, 99, 255);
                    Quad(mesh, center + new Vector2(x, y) * size, Vector2.one * size, shade);
                }
            }
        }

        private void DrawRoute(VertexHelper mesh, CampaignPlanetGrid.Route route)
        {
            var to = route.To;
            bool unlocking = route.From == signalFrom && to == signalTo;
            if (!unlocking && to.State == CampaignDestinationState.Locked)
            {
                Color dots = sites[to].Focus ? blocked : new Color32(91, 98, 121, 255);
                foreach (var point in route.Points) Cell(mesh, origin, point, dots);
                return;
            }

            var line = route.Line;
            if (line.Count == 0) return;
            bool moving = unlocking || to.State == CampaignDestinationState.Available;
            float travel = unlocking ? signalTravel : Mathf.Repeat(animationTime * .45f, 1);
            int head = Mathf.RoundToInt(travel * (line.Count - 1));
            int tail = head - Mathf.RoundToInt((unlocking ? .16f : .15f) * line.Count);
            Color tint = unlocking ? available : Tint(to.State);
            for (int i = 0; i < line.Count; i++)
            {
                if (moving && i == head) continue;
                Color shade = unlocking && i > head ? Alpha(blocked, .65f)
                    : moving && i >= tail && i < head ? Color.white
                    : unlocking ? tint : Alpha(tint, .74f);
                Cell(mesh, origin, line[i], shade);
            }
            if (!moving) return;
            var pointHead = line[head];
            Vector2 position = origin + new Vector2(pointHead.x + .5f, -pointHead.y - .5f) * step;
            Quad(mesh, position, Vector2.one * (unlocking ? 5 : 3) * step, tint);
            Cell(mesh, origin, pointHead, Color.white);
        }

        private void DrawMarker(VertexHelper mesh, CampaignPlanetMarker marker, Site site)
        {
            Vector2 center = site.Center;
            int diameter = site.Side + 8;
            bool restored = marker.State == CampaignDestinationState.Purified;
            Color inner = restored ? Tint(marker.State) : site.Double
                ? new Color32(241, 191, 120, 255) : new Color32(79, 85, 105, 255);
            Ring(mesh, center, diameter, inner);
            if (site.Double)
            {
                Color outer = restored ? Alpha(inner, .65f) : new Color32(159, 129, 90, 255);
                Ring(mesh, center, diameter + 8, outer);
            }
            if (site.Focus)
            {
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                    {
                        Vector2Int corner = new(x < 0 ? -diameter / 2 : diameter / 2 - 1,
                            y < 0 ? -diameter / 2 : diameter / 2 - 1);
                        Cell(mesh, center, corner, inner);
                        for (int i = 1; i < 4; i++)
                        {
                            Cell(mesh, center, corner - Vector2Int.right * (i * x), inner);
                            Cell(mesh, center, corner - Vector2Int.up * (i * y), inner);
                        }
                    }
            }
            if (marker == signalTo && signalTravel >= 1f && signalPulse < 1f)
            {
                int wave = diameter + 12 + 2 * Mathf.RoundToInt(12 * signalPulse);
                Ring(mesh, center, wave, Alpha(available, 1f - signalPulse));
            }
        }

        private void DrawMeter(VertexHelper mesh, CampaignPlanetMarker marker)
        {
            Color tint = Tint(marker.State);
            Vector2 meter = ProgressPosition(marker);
            if (marker.Goal <= 0 || !CampaignEdition.Includes(marker.PlanetId)) return;
            int segments = Mathf.Min(marker.Goal, 10);
            int filled = Mathf.FloorToInt((float)marker.Completed / marker.Goal * segments);
            float pitch = Mathf.Min(11f, 66f / segments);
            float left = meter.x - pitch * (segments - 1) * .5f;
            for (int i = 0; i < segments; i++)
            {
                Color pip = i < filled ? tint : Alpha(tint, .23f);
                Quad(mesh, new Vector2(left + pitch * i, meter.y), new Vector2(pitch * .72f, 3), pip);
            }
        }

        protected override void OnDestroy()
        {
            links.Dispose();
            base.OnDestroy();
        }

        private Vector2 ProgressPosition(CampaignPlanetMarker marker) =>
            CenterOf((RectTransform)marker.transform) + Vector2.up * marker.MeterOffset;

        internal Vector3 ProgressWorldPosition(CampaignPlanetMarker marker) => rectTransform.TransformPoint(ProgressPosition(marker));

        private Vector2 CenterOf(RectTransform target)
            => rectTransform.InverseTransformPoint(target.TransformPoint(target.rect.center));

        private float RestDiameter(CampaignPlanetMarker marker)
        {
            // Measure the square frame before hover feedback and the unlock pulse scale it.
            var art = marker.PlanetArt.rectTransform;
            var size = Vector3.Scale(art.rect.size, marker.RestScale);
            Vector2 local = rectTransform.InverseTransformVector(art.parent.TransformVector(size));
            return Mathf.Min(Mathf.Abs(local.x), Mathf.Abs(local.y));
        }

        private static Color Alpha(Color tint, float multiplier)
        {
            tint.a *= multiplier;
            return tint;
        }

        private void Ellipse(VertexHelper mesh, Vector2 center, Vector2 radius, float thickness, Color tint, float tilt = 0)
        {
            // Increase curve resolution with the on-screen size. Shared cross sections keep the ring closed.
            float screenRadius = Mathf.Max(radius.x, radius.y) / screenPixel;
            int segments = Mathf.Clamp(Mathf.CeilToInt(Mathf.PI * Mathf.Sqrt(screenRadius / .4f)), 40, 256);
            float tiltRadians = tilt * Mathf.Deg2Rad;
            float cosTilt = Mathf.Cos(tiltRadians);
            float sinTilt = Mathf.Sin(tiltRadians);
            int first = mesh.currentVertCount;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (2f * Mathf.PI / segments);
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                Vector2 point = Rotate(new Vector2(radius.x * x, radius.y * y), cosTilt, sinTilt);
                Vector2 normal = Rotate(new Vector2(radius.y * x, radius.x * y).normalized, cosTilt, sinTilt);
                int section = AddStrokeSection(mesh, center + point, normal, thickness, tint);
                if (i > 0) JoinStrokeSections(mesh, section - 4, section);
            }
            JoinStrokeSections(mesh, mesh.currentVertCount - 4, first);
        }

        private static Vector2 Rotate(Vector2 vector, float cos, float sin)
            => new(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);

        private static void Quad(VertexHelper mesh, Vector2 center, Vector2 size, Color tint)
        {
            Vector2 half = size * .5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(center - half, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(-half.x, half.y), tint, Vector2.zero);
            mesh.AddVert(center + half, tint, Vector2.zero);
            mesh.AddVert(center + new Vector2(half.x, -half.y), tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index, index + 2, index + 3);
        }

        private int AddStrokeSection(VertexHelper mesh, Vector2 point, Vector2 normal, float width, Color tint)
        {
            // Fade across one screen pixel while leaving the stroke width in map units.
            float outer = (width + screenPixel) * .5f;
            float inner = Mathf.Max(0f, (width - screenPixel) * .5f);
            Color clear = Alpha(tint, 0f);
            Color center = Alpha(tint, Mathf.Min(1f, width / screenPixel));
            int start = mesh.currentVertCount;
            mesh.AddVert(point - normal * outer, clear, Vector2.zero);
            mesh.AddVert(point - normal * inner, center, Vector2.zero);
            mesh.AddVert(point + normal * inner, center, Vector2.zero);
            mesh.AddVert(point + normal * outer, clear, Vector2.zero);
            return start;
        }

        private static void JoinStrokeSections(VertexHelper mesh, int from, int to)
        {
            for (int i = 0; i < 3; i++)
            {
                mesh.AddTriangle(from + i, from + i + 1, to + i + 1);
                mesh.AddTriangle(from + i, to + i + 1, to + i);
            }
        }
    }
}
