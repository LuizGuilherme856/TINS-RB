using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    // This station runs on the paused ship's overlay canvas, outside the URP camera stack.
    internal sealed class KeplerDefenseView : MonoBehaviour
    {
        private static readonly Vector2 Deck = new(0, -120);
        private static readonly Color Mint = new Color32(97, 255, 229, 255);
        private static readonly Color Gold = new Color32(255, 194, 92, 255);
        private static readonly Color Ink = new Color32(8, 10, 30, 255);
        private static readonly Color Pink = new Color32(255, 62, 139, 255);

        private sealed class Target
        {
            internal RawImage sprite;
            internal Image warning, back, life;
        }

        private readonly List<Target> targets = new();
        private readonly List<RawImage> bullets = new();
        private readonly Image[] segments = new Image[12];
        private readonly Image[] waves = new Image[2];
        private readonly Image[] sparks = new Image[12];
        private readonly RectTransform[] streaks = new RectTransform[11];
        private RectTransform stage;
        private RawImage cannon, tentacles, debris, debrisNext, halo, core, muzzle, hit;
        private Material additive, bloom, beamLight;
        private AudioSource firing, motor, effects;
        private TMP_Text status, health, wave, padAim, padFire, padBack;
        private GameObject keyboardHints, padHints;
        private CanvasGroup waveCard;
        private Texture2D shade;
        private float clock, shock, lastAngle;
        private int lastHP = -1, revision = -1;
        private float? pointer;
        private KeplerDefenseData art;
        internal KeplerDefense Battle { get; private set; }

        internal static KeplerDefenseView Create(CampaignPanel panel, KeplerDefenseData data, CampaignCatalog catalog, string planet)
        {
            var root = new GameObject("Defesa da Couraçada", typeof(RectTransform), typeof(RectMask2D));
            root.transform.SetParent(panel.Card, false);
            Stretch((RectTransform)root.transform);
            panel.GetComponent<Image>().color = Color.black;
            var view = root.AddComponent<KeplerDefenseView>();
            view.art = data;
            view.Battle = new KeplerDefense(data);
            view.Battle.Effect += view.OnCue;
            view.Build(panel, catalog, planet);
            return view;
        }

        private RawImage Sprite(Texture texture, string name, Material material = null)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(stage, false);
            image.texture = texture;
            image.material = material;
            image.raycastTarget = false;
            Place(image.rectTransform, Center, 0, 0, texture.width, texture.height);
            return image;
        }

        private AudioSource Voice(CampaignCatalog catalog, AudioClip loop = null)
        {
            var sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0;
            sound.ignoreListenerPause = true;
            sound.outputAudioMixerGroup = catalog.missionMixer;
            sound.clip = loop;
            sound.loop = loop != null;
            return sound;
        }

        private void Build(CampaignPanel panel, CampaignCatalog catalog, string planet)
        {
            Layer(transform, "Espaço", Ink);
            stage = new GameObject("Órbita", typeof(RectTransform)).GetComponent<RectTransform>();
            stage.SetParent(transform, false);
            Place(stage, Center, 0, 0, 640, 360);
            stage.localScale = Vector3.one * 2;
            additive = new Material(art.additive);
            bloom = new Material(art.additive);
            bloom.SetFloat("_Gain", art.bloom);
            // The cyan beam was drawn in sRGB. Compensate for the ship's linear canvas
            // separately for the bright centre and the softer, adjustable halo.
            bloom.SetVector("_Radiance", new Vector4(1, 1.08f, 1.67f, 1));
            beamLight = new Material(art.additive);
            beamLight.SetVector("_Radiance", new Vector4(2.2f, 3.1f, 4.15f, 1));
            firing = Voice(catalog, art.sustain);
            motor = Voice(catalog, art.swivel);
            effects = Voice(catalog);
            foreach (var sky in art.sky) Sprite(sky, sky.name);
            tentacles = Sprite(art.blockade, "Bloqueio");
            debris = Sprite(art.debris, "Fragmentos");
            debrisNext = Sprite(art.debris, "Fragmentos distantes");
            Layer(stage, "Penumbra", new Color(.035f,.043f,.13f,.11f));
            Sprite(art.ship, "Couraçada");
            var pilot = Sprite(art.pilot, "Isaac");
            pilot.uvRect = new Rect(9f/470, 8f/47, 29f/470, 29f/47);
            Place(pilot.rectTransform, Center, -2.5f, -109.5f, 29, 29);

            int count = Mathf.Max(art.firstWave.Length, art.secondWave.Length);
            for (int i = 0; i < count; i++)
            {
                var target = new Target
                {
                    sprite = Sprite(art.runner, "Inimigo"),
                    warning = Layer(stage, "Entrada", Pink),
                    back = Layer(stage, "Vida", Ink)
                };
                target.life = Layer(target.back.transform, "Restante", Pink);
                Place(target.life.rectTransform, new Vector2(0, .5f), 1, 0, 26, 2);
                target.life.rectTransform.pivot = new Vector2(0, .5f);
                Place(target.back.rectTransform, Center, 0, 0, 28, 4);
                Place(target.warning.rectTransform, Center, 0, 0, 6, 6);
                target.warning.transform.localRotation = Quaternion.Euler(0,0,45);
                targets.Add(target);
            }
            for (int i = 0; i < count; i++) bullets.Add(Sprite(art.projectile, "Esfera"));
            halo = Sprite(art.halo, "Bloom do laser", bloom);
            core = Sprite(art.core, "Laser", beamLight);
            for (int i = 0; i < streaks.Length; i++)
            {
                var streak = Layer(core.transform, "Pulso", new Color32(63,255,234,105));
                streak.material = beamLight;
                streaks[i] = streak.rectTransform;
                Place(streaks[i], new Vector2(0, .5f), 0, i % 2 == 0 ? 3 : -3, 1, 1);
                streaks[i].pivot = new Vector2(0, .5f);
            }
            cannon = Sprite(art.cannon, "Canhão");
            cannon.rectTransform.pivot = new Vector2(.5f, 1f / 3);
            muzzle = Sprite(art.emission, "Emissão", bloom);
            hit = Sprite(art.impact, "Contato", additive);
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i] = Layer(stage, "Faísca", i % 3 == 0 ? Gold : Mint);
                sparks[i].material = additive;
                Place(sparks[i].rectTransform, Center, 0, 0, 3, 1);
            }
            BuildHud(panel, planet);
            Render(0);
        }

        private void BuildHud(CampaignPanel panel, string planet)
        {
            TMP_Text Text(string text, float x, float y, float size, float width, Color color, bool title = false)
            {
                var label = panel.Label(text, y, size, size + 12, color, x, width, title, !title);
                label.transform.SetParent(transform, false);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                return label;
            }
            shade = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 32; i++) shade.SetPixel(0, i, new Color(.02f, .028f, .09f, .96f * i/31));
            shade.Apply(false, true);
            var top = Sprite(shade, "Topo");
            var bottom = Sprite(shade, "Rodapé");
            Place(top.rectTransform, Center, 0, 147, 640, 66);
            Place(bottom.rectTransform, Center, 0, -157, 640, 46);
            bottom.uvRect = new Rect(0,1,1,-1);
            // Small silhouette of the dome and its deck, aligned to the hull meter.
            var dome = Layer(transform, "Escudo do casco", Mint);
            dome.sprite = RoundPixel();
            Place(dome.rectTransform, Center, -602, 322, 18, 18);
            var keel = Layer(transform, "Convés", Mint);
            Place(keel.rectTransform, Center, -602, 317, 32, 9);
            Place(Layer(transform, "Vigia", Ink).rectTransform, Center, -602, 322, 10, 6);
            Text("CASCO", -541, 327, 19, 98, Color.white);
            health = Text("", -403, 327, 20, 134, Mint);
            Text(planet, 0, 325, 28, 375, Color.white, true);
            wave = Text("", 535, 326, 20, 182, Color.white);
            for (int i=0;i<segments.Length;i++)
            {
                var empty = Layer(transform, "Casco", new Color32(40,48,80,255));
                Place(empty.rectTransform, Center, -563 + i*20, 308, 18, 7);
                segments[i] = Layer(empty.transform, "Integridade", Mint);
            }
            for (int i=0;i<waves.Length;i++)
            {
                waves[i] = Layer(transform, "Onda", Gold);
                Place(waves[i].rectTransform, Center, 497 + i*76, 307, 71, 5);
            }
            keyboardHints = Layer(transform, "Teclado", Color.clear).gameObject;
            padHints = Layer(transform, "Controle", Color.clear).gameObject;
            void Key(string key, int x, int width)
            {
                var rim = Layer(keyboardHints.transform, key, new Color32(135,141,166,255));
                Place(rim.rectTransform, Center, x, -321, width, 30);
                Stretch(Layer(rim.transform, "Tecla", new Color32(20,22,43,255)).rectTransform, 1.5f);
                Text(key, x, -321, 17, width-3, Color.white).transform.SetParent(keyboardHints.transform, false);
            }
            Key("A", -588, 32);
            Key("D", -549, 32);
            Key("Espaço", -410, 78);
            Key("Esc", 504, 50);
            padAim = Text("", -570, -321, 30, 60, Color.white);
            padFire = Text("", -410, -321, 30, 60, Color.white);
            padBack = Text("", 504, -321, 30, 60, Color.white);
            foreach (var tip in new[] { padAim, padFire, padBack }) tip.transform.SetParent(padHints.transform, false);
            Text("Girar", -495, -321, 19, 70, Color.white);
            Text("Disparar", -319, -321, 19, 96, Color.white);
            Text("Console", 577, -321, 19, 85, Color.white);
            status = Text("", 0, -330, 17, 252, Mint);
            for (int s = -1; s <= 1; s += 2)
                Place(Layer(transform, "Linha", new Color32(89,89,120,255)).rectTransform, Center, 106*s, -330, 44, 1);
            var strip = Layer(transform, "Segunda onda", new Color(.02f,.036f,.1f,.82f));
            Place(strip.rectTransform, Center, 0, 34, 560, 118);
            for (int s = -1; s <= 1; s += 2)
                Place(Layer(strip.transform, "Linha", Mint).rectTransform, Center, 0, 59*s, 456, 2);
            waveCard = strip.gameObject.AddComponent<CanvasGroup>();
            var caption = Text("ONDA 02", 0, 50, 44, 400, Mint, true);
            caption.transform.SetParent(strip.transform, false);
            caption.rectTransform.anchoredPosition = Vector2.up*18;
            var subtitle = Text("Contato aéreo", 0, 0, 24, 400, Color.white);
            subtitle.transform.SetParent(strip.transform, false);
            subtitle.rectTransform.anchoredPosition = Vector2.down*27;
        }

        internal IEnumerator Play()
        {
            yield return null;
            while (!Battle.Finished)
            {
                float dt = Mathf.Min(.15f, Time.unscaledDeltaTime);
                ReadInput(dt);
                Render(dt);
                yield return null;
            }
            for (float elapsed = 0; elapsed < 1.05f; elapsed += Time.unscaledDeltaTime)
            {
                Render(Time.unscaledDeltaTime);
                if (Battle.Hull > 0)
                {
                    float k = Mathf.SmoothStep(0, 1, elapsed);
                    tentacles.rectTransform.anchoredPosition = new Vector2(199*k*k, 272*k);
                }
                yield return null;
            }
        }

        private void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var pad = Gamepad.current;
            float axis = 0;
            if (pad != null)
            {
                axis = pad.dpad.x.ReadValue();
                if (axis == 0) axis = Mathf.Abs(pad.leftStick.x.ReadValue()) > Mathf.Abs(pad.rightStick.x.ReadValue())
                    ? pad.leftStick.x.ReadValue() : pad.rightStick.x.ReadValue();
                axis = Mathf.Sign(axis) * Mathf.InverseLerp(.15f, 1, Mathf.Abs(axis));
            }
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) axis = -1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) axis = 1;
            }
            if (axis != 0 || CampaignControls.UsingPad) pointer = null;
            else if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > .01f || mouse.leftButton.wasPressedThisFrame))
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, mouse.position.ReadValue(), null, out var point))
                {
                    var aim = point - Deck;
                    if (Mathf.Abs(aim.x) >= 50 || aim.y > 35 || aim.y <= 0 ||
                        aim.x*aim.x / 2500 + aim.y*aim.y / 1225 >= 1)
                        pointer = KeplerDefense.AimAt(aim);
                }
            }
            bool trigger = mouse?.leftButton.isPressed == true || kb?.spaceKey.isPressed == true ||
                pad?.rightTrigger.isPressed == true;
            Battle.Advance(dt, axis, pointer, trigger);
        }

        private void Render(float dt)
        {
            clock += dt;
            shock = Mathf.Max(0, shock - dt);
            stage.anchoredPosition = new Vector2(Mathf.Sin(178*clock),Mathf.Cos(107*clock)) * (shock*16*CampaignAccess.Shake);
            float slide = Mathf.Floor(Mathf.Repeat(clock * 1.25f, 640));
            debris.rectTransform.anchoredPosition = Vector2.left*slide;
            debrisNext.rectTransform.anchoredPosition = Vector2.right*(640-slide);
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                var enemy = i < Battle.Enemies.Count ? Battle.Enemies[i] : null;
                float age = enemy == null ? -10 : Battle.TimeInWave - enemy.Spawn.second;
                bool visible = age >= 0 && enemy.HP > 0;
                target.sprite.enabled = visible;
                target.back.gameObject.SetActive(visible && enemy.HP < enemy.Life);
                target.warning.enabled = age < 0 && age > -.55f;
                if (target.warning.enabled)
                {
                    target.warning.rectTransform.anchoredPosition = Deck + new Vector2(306*enemy.Side, enemy.Flying ? enemy.Spawn.altitude : 19);
                    target.warning.color = new Color(1,.22f,.45f,.68f+.3f*Mathf.Sin(clock*30));
                }
                if (!visible) continue;
                bool air = enemy.Flying;
                var unit = target.sprite;
                unit.texture = air ? art.flyer : art.runner;
                int frame = enemy.Charge > 0 ? Mathf.Min(7,(int)(enemy.Charge*8)) : (int)(age / (air ? .071f : .046f)) % 8;
                unit.uvRect = new Rect(frame*.125f, enemy.Charge > 0 ? 0 : .5f, .125f, .5f);
                unit.rectTransform.sizeDelta = air ? new Vector2(96,96) : new Vector2(64,48);
                unit.rectTransform.localScale = new Vector3(-enemy.Side, 1, 1);
                var pos = Deck + enemy.Position;
                unit.rectTransform.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y)+(air ? 0 : 5));
                target.back.rectTransform.anchoredPosition = pos + Vector2.up*(air ? 39 : 24);
                target.life.rectTransform.sizeDelta = new Vector2(26 * enemy.HP/enemy.Life,2);
            }
            while (bullets.Count < Battle.Bolts.Count) bullets.Add(Sprite(art.projectile, "Esfera"));
            for (int i=0;i<bullets.Count;i++)
            {
                var shot = bullets[i];
                shot.enabled = i < Battle.Bolts.Count;
                if (!shot.enabled) continue;
                var bolt = Battle.Bolts[i];
                shot.rectTransform.anchoredPosition = Deck + bolt.Position;
                var dir = bolt.Target - bolt.Position;
                shot.rectTransform.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            }

            bool moving = Mathf.Abs(lastAngle - Battle.Angle) > .025f;
            lastAngle = Battle.Angle;
            Loop(firing, Battle.Firing);
            Loop(motor, moving && !Battle.Finished);
            RenderBeam();
            RenderHud(moving);
        }

        private static void Loop(AudioSource source, bool on)
        {
            if (on && !source.isPlaying) source.Play();
            else if (!on && source.isPlaying) source.Stop();
        }

        private void RenderBeam()
        {
            var basePoint = Deck + Battle.Origin;
            cannon.rectTransform.anchoredPosition = basePoint;
            cannon.rectTransform.localRotation = Quaternion.Euler(0,0,-Battle.Angle);
            cannon.texture = Battle.Firing ? art.activeCannon : art.cannon;
            var dir = Battle.Direction;
            // Ray tests start on the rail. For point-blank hits the flash reaches behind the barrel.
            float start = Mathf.Min(18, Battle.Length);
            var tip = basePoint + dir * start;
            var end = basePoint + dir * Battle.Length;
            halo.enabled = Battle.Firing && Battle.Length > start;
            core.gameObject.SetActive(halo.enabled);
            muzzle.enabled = Battle.Firing;
            hit.enabled = Battle.Firing && Battle.Contact;
            foreach (var spark in sparks) spark.enabled = hit.enabled;
            if (!Battle.Firing) return;
            bloom.SetFloat("_Gain", art.bloom);
            var rotation = Quaternion.Euler(0,0,90-Battle.Angle);
            core.rectTransform.localRotation = halo.rectTransform.localRotation = rotation;
            core.rectTransform.anchoredPosition = halo.rectTransform.anchoredPosition = (tip+end)*.5f;
            float length = Battle.Length - start;
            core.rectTransform.sizeDelta = halo.rectTransform.sizeDelta = new Vector2(length, 32);
            for (int i = 0; i < streaks.Length; i++)
            {
                float x = Mathf.Repeat(clock * 2 + i * .618034f, 1) * length;
                streaks[i].anchoredPosition = new Vector2(x, i % 2 == 0 ? 3 : -3);
                streaks[i].sizeDelta = new Vector2(Mathf.Min(length - x, 3 + i * 13 % 21), 1);
            }
            muzzle.rectTransform.anchoredPosition = basePoint+dir*19;
            if (!hit.enabled) return;
            hit.rectTransform.anchoredPosition = end;
            hit.rectTransform.localScale = Vector3.one*(.97f+.09f*Mathf.Sin(clock*57)*CampaignAccess.Flash);
            for (int i=0; i<sparks.Length; i++)
            {
                float u = Mathf.Repeat(clock*6+i*.38f,1);
                float angle = 270 - Battle.Angle + Mathf.Sin(i*13.72f)*108;
                var q = Quaternion.Euler(0,0,angle);
                sparks[i].rectTransform.anchoredPosition = end + (Vector2)(q * Vector3.right)*(6+u*17);
                sparks[i].rectTransform.localRotation = q;
                sparks[i].rectTransform.localScale = Vector3.one*(1-u*.75f);
            }
        }

        private void RenderHud(bool moving)
        {
            if (revision != CampaignControls.Revision)
            {
                revision = CampaignControls.Revision;
                string Icon(string id) => CampaignControls.Display("<Gamepad>/" + id, CampaignControls.DeviceType);
                keyboardHints.SetActive(!CampaignControls.UsingPad);
                padHints.SetActive(CampaignControls.UsingPad);
                if (CampaignControls.UsingPad)
                {
                    padAim.text = Icon("leftStick");
                    padFire.text = Icon("rightTrigger");
                    padBack.text = Icon("buttonEast");
                }
            }
            if (lastHP != Battle.Hull)
            {
                lastHP = Battle.Hull;
                health.text = $"{lastHP} / {art.hull}";
                for (int i=0; i<segments.Length; i++)
                    segments[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)lastHP * segments.Length/art.hull - i), 1);
            }
            health.color = shock > 0 ? Gold : Mint;
            foreach (var segment in segments) segment.color = health.color;
            wave.text = Battle.Wave == 1 ? "ONDA   01 / 02" : "ONDA   02 / 02";
            waves[0].color = Battle.Wave == 1 ? Gold : Mint;
            waves[1].color = Battle.Wave == 1 ? new Color32(65,69,102,255) : Gold;
            float left = -Battle.TimeInWave;
            waveCard.alpha = Mathf.Clamp01(Mathf.Min(left,art.intermission-left)*3);
            status.text = Battle.Firing ? "DISPARANDO" : moving ? "GIRO LIVRE" : "EM ESPERA";
            status.color = Battle.Firing ? Mint : moving ? Gold : new Color32(172,193,222,255);
        }

        private void OnCue(KeplerDefense.Cue cue, Vector2 at, int value)
        {
            switch (cue)
            {
                case KeplerDefense.Cue.Wave:
                    effects.PlayOneShot(art.warning);
                    break;
                case KeplerDefense.Cue.Launch:
                    effects.PlayOneShot(art.bolt);
                    break;
                case KeplerDefense.Cue.Damage:
                    effects.PlayOneShot(art.hit);
                    shock = .25f;
                    StartCoroutine(Burst(at, Gold, value));
                    break;
                case KeplerDefense.Cue.Kill:
                    effects.PlayOneShot(art.burst);
                    StartCoroutine(Burst(at, Pink, 0));
                    break;
            }
        }

        private IEnumerator Burst(Vector2 at, Color color, int damage)
        {
            var light = Sprite(art.impact, "Explosão", additive);
            light.color = color;
            light.rectTransform.anchoredPosition = Deck + at;
            TMP_Text amount = null;
            if (damage > 0)
            {
                amount = new GameObject("Dano", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
                amount.transform.SetParent(stage, false);
                amount.raycastTarget = false;
                Place(amount.rectTransform, Center, 0, 0, 45, 18);
                Type(amount, 12, true, Gold);
                amount.alignment = TextAlignmentOptions.Center;
                amount.text = "-" + damage;
                Shadow(amount);
            }
            var pieces = new Image[18];
            for (int i=0; i<pieces.Length; i++)
            {
                pieces[i] = Layer(light.transform, "Fragmento", i%3 == 0 ? Color.white : color);
                Place(pieces[i].rectTransform, Center, 0,0, i%2+2, 1);
                pieces[i].rectTransform.localRotation = Quaternion.Euler(0,0,i*137.5f);
                pieces[i].material = additive;
            }
            for (float time = 0; time < .65f; time += Time.unscaledDeltaTime)
            {
                float u = time/.65f, fade = 1-u;
                light.color = new Color(color.r,color.g,color.b,Mathf.Max(0, 1-u*3)*CampaignAccess.Flash);
                for (int i=0; i<pieces.Length; i++)
                {
                    var rect = pieces[i].rectTransform;
                    rect.anchoredPosition = (Vector2)(rect.localRotation * Vector3.right) *
                        ((i*31%29+11)*(1-fade*fade)) + Vector2.down*(u*u*18);
                    rect.localScale = Vector3.one * fade;
                }
                if (amount)
                {
                    amount.alpha = Mathf.Min(1,fade*3);
                    amount.rectTransform.anchoredPosition = Deck + at + Vector2.up*(18+u*28);
                }
                yield return null;
            }
            if (amount) Destroy(amount.gameObject);
            Destroy(light.gameObject);
        }

        private void OnDestroy()
        {
            if (Battle != null) Battle.Effect -= OnCue;
            if (additive) Destroy(additive);
            if (beamLight) Destroy(beamLight);
            if (bloom) Destroy(bloom);
            if (shade) Destroy(shade);
        }
    }
}
