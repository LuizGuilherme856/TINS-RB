using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // One instance per map. The profile owns the durable queue of victories.
    internal sealed class CampaignNodoaLinks
    {
        private const float Fps = 12f;
        private const int IdleFrames = 96, RecoilFrames = 57, EffectFrames = 64;
        private sealed class Link
        {
            internal readonly string Id, Name;
            internal readonly Rect Idle, Recoil, Surface, Sparks;
            internal CampaignPlanetMarker Marker;
            internal RawImage View, Wave, Particles;
            internal Image Globe;
            internal Texture2D IdleSheet, RecoilSheet, SurfaceSheet, SparksSheet;
            internal CampaignPlanetRotation PreviousRotation;
            internal bool Waiting, Done;
            internal Link(string id, string name, Rect idle, Rect recoil, Rect surface, Rect sparks)
            {
                Id = id;
                Name = name;
                Idle = idle;
                Recoil = recoil;
                Surface = surface;
                Sparks = sparks;
            }
        }

        private readonly Link[] links =
        {
            new("velaria", "Dumont", new Rect(4,85,441,139), new Rect(4,36,442,188), new Rect(3,159,88,88), new Rect(0,139,498,124)),
            new("nivora", "Kepler", new Rect(181,177,263,74), new Rect(188,166,258,98), new Rect(182,181,68,68), new Rect(168,139,330,127)),
            new("asterim", "Lutz", new Rect(351,203,98,137), new Rect(350,202,102,136), new Rect(336,279,60,60), new Rect(320,139,178,217)),
            new("marevia", "Kartsch", new Rect(426,21,131,179), new Rect(406,24,152,178), new Rect(477,19,112,112), new Rect(396,9,204,250)),
            new("dorsalia", "Planck", new Rect(450,167,374,97), new Rect(448,174,374,118), new Rect(747,149,76,76), new Rect(396,135,442,124)),
            new("varkora", "Lattes", new Rect(446,201,195,165), new Rect(444,200,198,168), new Rect(548,294,96,96), new Rect(396,139,261,261)),
        };

        private CampaignProfile owner;
        private Action<string> acknowledge;
        private RectTransform sun, surfaces;
        private Link active;
        private float idlePhase, anticipation, seconds, corePhase;
        private bool hidden;
        internal bool Playing => active != null || Array.Exists(links, link => link.Waiting && !link.Done);
        internal int CoreFrame => active != null
            ? Mathf.FloorToInt(Mathf.Repeat(anticipation != 0 ? anticipation : seconds * Fps, IdleFrames))
            : Mathf.FloorToInt(corePhase);
        internal int ReactionFrame => active != null && anticipation == 0 && seconds * Fps >= 42 && seconds * Fps < EffectFrames
            ? Mathf.FloorToInt(seconds * Fps) : -1;

        internal void Bind(RectTransform sunRect, IReadOnlyList<CampaignPlanetMarker> markers)
        {
            sun = sunRect;
            if (!sun || markers == null) return;
            if (!surfaces)
            {
                surfaces = new GameObject("Superfícies da Nódoa", typeof(RectTransform)).GetComponent<RectTransform>();
                surfaces.SetParent(sun.parent, false);
                surfaces.anchorMin = surfaces.anchorMax = Vector2.one * .5f;
                surfaces.sizeDelta = Vector2.zero;
                surfaces.SetSiblingIndex(sun.GetSiblingIndex());
            }
            foreach (var link in links)
            {
                link.Marker = null;
                foreach (var marker in markers)
                    if (marker && marker.PlanetId == link.Id) { link.Marker = marker; break; }
                if (!link.Marker || link.Globe) continue;
                // Keep the original marker and its hit target, hover feedback and texts in place.
                link.Globe = new GameObject("Superfície " + link.Name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                link.Globe.rectTransform.SetParent(surfaces, false);
                link.Globe.rectTransform.anchorMin = link.Globe.rectTransform.anchorMax = Vector2.one * .5f;
                link.Globe.raycastTarget = false;
                link.Wave = CreateImage(link.Globe.rectTransform, "Onda " + link.Name);
                link.View = CreateImage(sun, "Elo " + link.Name);
                link.View.rectTransform.SetAsFirstSibling();
                link.Particles = CreateImage(sun, "Centelhas " + link.Name);
                link.Particles.rectTransform.SetAsFirstSibling();
            }
        }

        public void Sync(RectTransform sunRect, CampaignCatalog catalog, CampaignProfile profile,
            bool sunFreed, Func<string, bool> pending, Action<string> onFinished)
        {
            if (owner != profile || hidden != sunFreed)
            {
                foreach (var link in links)
                {
                    link.Done = link.Waiting = false;
                    ReleasePrevious(link);
                }
                active = null;
                seconds = anticipation = 0;
            }
            owner = profile;
            acknowledge = onFinished;
            hidden = sunFreed || !sunRect || catalog == null || profile == null;
            foreach (var link in links)
            {
                if (!link.Marker || !link.View) continue;
                var planet = catalog?.GetPlanet(link.Id);
                bool purified = planet != null && profile != null && (profile.IsPurified(planet) ||
                    (planet.id == "nivora" && profile.ClearedOrbit(planet)));
                link.Waiting = !hidden && purified && pending(link.Id) && !link.Done;
                if (link.Waiting && link.PreviousRotation == null)
                    link.PreviousRotation = new CampaignPlanetRotation(link.Id, profile.NodoaPreviousStage(link.Id));
                if (!link.Waiting) ReleasePrevious(link);
                link.View.enabled = !hidden && planet != null && (!purified || link.Waiting);
                if (!link.Waiting) link.Wave.enabled = link.Particles.enabled = false;
            }
            if (active != null && !active.Waiting) active = null;
            if (active == null) StartNext();
            Render(0);
        }

        private void StartNext()
        {
            foreach (var link in links)
                if (link.Waiting && !link.Done && (active == null ||
                    owner.NodoaRecoilOrder(link.Id) < owner.NodoaRecoilOrder(active.Id)))
                    active = link;
            if (active == null) return;
            seconds = 0f;
            // Approach the matching authored idle frame by the shortest path around its loop.
            anticipation = idlePhase <= IdleFrames / 2f ? idlePhase : idlePhase - IdleFrames;
        }

        internal void Tick(float delta)
        {
            delta = Mathf.Max(0f, delta);
            idlePhase = Mathf.Repeat(idlePhase + delta * Fps, IdleFrames);
            if (hidden || active == null)
            {
                corePhase = Mathf.Repeat(corePhase + delta * Fps, IdleFrames);
                return;
            }
            if (anticipation != 0f) anticipation = Mathf.MoveTowards(anticipation, 0f, delta * Fps * 4f);
            else seconds += delta;
            if (seconds * Fps < EffectFrames) return;
            Link finished = active;
            corePhase = Mathf.Repeat(seconds * Fps, IdleFrames);
            finished.View.enabled = finished.Wave.enabled = finished.Particles.enabled = false;
            finished.Done = true;
            finished.Waiting = false;
            ReleasePrevious(finished);
            active = null;
            acknowledge?.Invoke(finished.Id);
            StartNext();
        }

        internal void Render(int rotationFrame)
        {
            foreach (var link in links)
            {
                if (!link.Marker || !link.Globe) continue;
                Image original = link.Marker.PlanetArt;
                var src = original.rectTransform;
                var dst = link.Globe.rectTransform;
                dst.anchoredPosition = surfaces.InverseTransformPoint(src.TransformPoint(src.rect.center));
                dst.sizeDelta = src.rect.size;
                Vector3 scale = surfaces.InverseTransformVector(src.TransformVector(Vector3.one));
                dst.localScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);
                link.Globe.color = original.color;
                link.Globe.sprite = original.sprite;
                original.canvasRenderer.SetAlpha(0f);

                bool releasing = active == link && anticipation == 0f;
                int frame = releasing ? Mathf.FloorToInt(seconds * Fps) : 0;
                // Waiting planets retain their actual previous stage until their own wave.
                if (link.Waiting && (!releasing || frame < 29))
                    link.Globe.sprite = link.PreviousRotation?.Frame(rotationFrame) ?? original.sprite;

                if (link.View.enabled)
                {
                    if (releasing && frame >= RecoilFrames) link.View.enabled = false;
                    else
                    {
                        var sheet = releasing
                            ? Load(link, "Recuo", link.Recoil, 8, ref link.RecoilSheet)
                            : Load(link, "Idle", link.Idle, 12, ref link.IdleSheet);
                        int idle = active == link ? Mathf.FloorToInt(Mathf.Repeat(anticipation, IdleFrames)) : (int)idlePhase;
                        Draw(link.View, sheet, releasing ? link.Recoil : link.Idle, releasing ? frame : idle,
                            releasing ? 8 : 12, link);
                    }
                }
                link.Wave.enabled = releasing && frame >= 9 && frame < 36;
                link.Particles.enabled = releasing && frame >= 9 && frame < EffectFrames;
                if (link.Wave.enabled)
                {
                    var sheet = Load(link, "Superficie", link.Surface, 8, ref link.SurfaceSheet);
                    link.Wave.texture = sheet;
                    link.Wave.rectTransform.anchorMin = Vector2.zero;
                    link.Wave.rectTransform.anchorMax = Vector2.one;
                    link.Wave.rectTransform.sizeDelta = link.Wave.rectTransform.anchoredPosition = Vector2.zero;
                    link.Wave.uvRect = FrameRect(frame, 8);
                    link.Wave.color = new Color(1, 1, 1, 1f - Mathf.InverseLerp(29, 36, frame));
                    if (!sheet) link.Wave.enabled = false;
                }
                if (link.Particles.enabled)
                {
                    var sheet = Load(link, "Centelhas", link.Sparks, 8, ref link.SparksSheet);
                    Draw(link.Particles, sheet, link.Sparks, frame, 8, link);
                    link.Particles.rectTransform.SetAsLastSibling();
                }
            }
        }

        private static RawImage CreateImage(RectTransform parent, string name)
        {
            var view = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            view.rectTransform.SetParent(parent, false);
            view.raycastTarget = false;
            view.enabled = false;
            return view;
        }

        private static Texture2D Load(Link link, string folder, Rect rect, int rows, ref Texture2D cached)
        {
            if (cached) return cached;
            cached = Resources.Load<Texture2D>("PlanetMap/Elo/" + folder + "/" + link.Name);
            if (!cached || cached.width != (int)rect.width * 8 || cached.height != (int)rect.height * rows)
            {
                Debug.LogError("Folha ausente ou com tamanho incorreto: " + folder + "/" + link.Name);
                return null;
            }
            return cached;
        }

        private void Draw(RawImage view, Texture2D sheet, Rect region, int frame, int rows, Link link)
        {
            if (!sheet) { view.enabled = false; return; }
            view.texture = sheet;
            view.uvRect = FrameRect(frame, rows);

            // Fit the authored Sun-to-planet vector to the actual marker center.
            Vector2 reference = new Vector2(link.Surface.center.x - 448f, 200f - link.Surface.center.y);
            var art = link.Marker.PlanetArt.rectTransform;
            Vector2 target = sun.InverseTransformPoint(art.TransformPoint(art.rect.center));
            float scale = target.magnitude / reference.magnitude;
            float angle = Vector2.SignedAngle(reference, target);
            Quaternion rotation = Quaternion.Euler(0, 0, angle);
            Vector2 center = new Vector2(region.center.x - 448f, 200f - region.center.y);
            var rect = view.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.one * .5f;
            rect.anchoredPosition = rotation * (center * scale);
            rect.sizeDelta = region.size * scale;
            rect.localRotation = rotation;
            view.enabled = true;
        }

        private static Rect FrameRect(int frame, int rows) => new(frame % 8 / 8f,
            (rows - 1 - frame / 8) / (float)rows, 1f / 8f, 1f / rows);

        private static void ReleasePrevious(Link link)
        {
            link.PreviousRotation?.Release();
            link.PreviousRotation = null;
        }

        internal void Dispose()
        {
            foreach (var link in links)
            {
                ReleasePrevious(link);
                if (link.Marker && link.Marker.PlanetArt) link.Marker.PlanetArt.canvasRenderer.SetAlpha(1f);
            }
        }
    }
}
