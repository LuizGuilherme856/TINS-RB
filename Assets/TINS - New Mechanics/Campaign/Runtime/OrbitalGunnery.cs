using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using System.Collections;
using System.Linq;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    public sealed partial class CampaignBaseController
    {
        private void OpenCannon()
        {
            var options = catalog.planets.Where(p => p != null && SurfaceNode.UsesMap(p.id) &&
                profile.IsUnlocked(catalog, catalog.IndexOf(p.id))).OrderBy(p => profile.ClearedOrbit(p)).ToArray();
            int index = Mathf.Max(0, System.Array.FindIndex(options, p => p.id == requestedOrbit));
            var view = CampaignPanel.Open("Artilharia orbital", ReleaseRecords, true, 920, 625);
            if (!view)
                return;
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            var title = view.Label("", 135, 30, 55, T.light, strong: true);
            var help = view.Label("", 19, 20, 154);
            view.Choice("Voltar", -231, view.Close);
            if (options.Length == 0)
            {
                help.text = "Purifique a cidade para liberar a primeira aproximação.";
                return;
            }
            bool Easy(CampaignPlanet p) => p.id == "nivora" || !profile.planetProgress.Exists(x => x.orbitClear);
            void Show(int n)
            {
                index = (index + n + options.Length) % options.Length;
                var p = options[index];
                title.text = p.displayName + (profile.ClearedOrbit(p) ? "   •   Repetir" : "   •   Bloqueado");
                if (p.id == "nivora")
                {
                    help.text = "Defenda a Couraçada por duas ondas.\n" +
                        (CampaignControls.UsingPad ? "Analógico ou direcional para girar. Segure RT/R2 para disparar." :
                        "Mire com A/D, setas ou mouse. Segure espaço ou o botão esquerdo.") +
                        "\nSolte o disparo para girar mais rápido.";
                    if (!profile.ClearedOrbit(p) && profile.AttemptCount >= 2)
                        help.text += "\nEvitar golpes dos Corredores +20%   •   Precisão de 65% +10%";
                    return;
                }
                help.text = "Mire nas criaturas, nos pontos brilhantes e no olho.\n" +
                    (Easy(p) ? "Mouse + botão esquerdo ou analógico + RT" :
                    "Disparo contínuo • botão direito carrega • R resfria • espaço defende") + "\n" +
                    (profile.Station(1) ? "Canhão auxiliar ativo" : "Canhão manual");
                if (!profile.ClearedOrbit(p) && profile.AttemptCount >= 2)
                    help.text += "\nBloquear tentáculos +20%   •   Precisão de 65% +10%" +
                    (Easy(p) ? "" : (p.id == "varkora" ? "\nInterceptar tudo" : "\nSem superaquecer") + " +15%   •   Máximo +40%");
            }
            view.Choice("‹", 135, () => Show(-1), -334, 86);
            view.Choice("›", 135, () => Show(1), 334, 86);
            Show(0);
            var approach = view.Choice("Iniciar aproximação", -161, () =>
            {
                var p = options[index];
                if (p.id == "nivora" && !Resources.Load<KeplerDefenseData>("KeplerDefense"))
                {
                    help.text = "Não foi possível carregar a defesa da Couraçada.";
                    return;
                }
                view.Close();
                BeginApproach(p, Easy(p));
            }, primary: true);
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(approach.transform.parent.gameObject);
        }

        private void BeginApproach(CampaignPlanet p, bool easy)
        {
            SetPlayerPaused(true);
            playerInput?.SetPauseInputBlocked(true);
            if (p.id == "nivora")
            {
                OpenKepler(p, Resources.Load<KeplerDefenseData>("KeplerDefense"));
                return;
            }
            CampaignPlanetRotation planet = null;
            var battle = CampaignPanel.Open(p.displayName + "    /    Órbita", () => { planet?.Release(); ReleaseRecords(); }, true, 1260, 700);
            if (!battle)
            {
                ReleaseRecords();
                return;
            }
            planet = new CampaignPlanetRotation(p.id, 1);
            battle.StartCoroutine(Fight(battle, p, planet, easy));
        }

        private void OpenKepler(CampaignPlanet p, KeplerDefenseData data)
        {
            KeplerDefenseView defense = null;
            var screen = CampaignPanel.Open(p.displayName + "    /    Órbita", () =>
            {
                ReleaseRecords();
                if (defense && !defense.Battle.Finished)
                {
                    requestedOrbit = p.id;
                    OpenCannon();
                }
            }, true, 1280, 720);
            if (!screen) { ReleaseRecords(); return; }
            defense = KeplerDefenseView.Create(screen, data, catalog, p.displayName);
            screen.StartCoroutine(DefendKepler(screen, p, defense));
        }

        private IEnumerator DefendKepler(CampaignPanel screen, CampaignPlanet p, KeplerDefenseView defense)
        {
            var opening = !profile.ClearedOrbit(p) ? screen.gameObject.AddComponent<RouteOpening>() : null;
            yield return defense.Play();
            var battle = defense.Battle;
            yield return FinishApproach(screen, p, opening, battle.Hull > 0, battle.Accuracy, battle.ClawHits == 0,
                false, screen.Label("", 96, 36, 52, T.light, strong: true), screen.Label("", 30, 23, 54), defense);
        }

        private IEnumerator Fight(CampaignPanel screen, CampaignPlanet p, CampaignPlanetRotation globe, bool easy)
        {
            var card = screen.Card;
            Image Block(string name, float x, float y, float w, float h, Color c)
            {
                var part = Layer(card, name, c);
                part.raycastTarget = false;
                Place(part.rectTransform, Center, x, y, w, h);
                return part;
            }
            var black = new Color32(7, 10, 26, 255);
            var purple = new Color32(79, 37, 104, 255);
            Block("Espaço", 0, -13, 1190, 478, black);
            for (int i = 0; i < 82; i++)
                Block("Estrela", Mathf.Sin(i * 25.1f) * 555, Mathf.Cos(i * 15.2f) * 216 - 14, i % 3 + 1, i % 3 + 1, T.muted);
            var orb = Block("Planeta", 0, -4, 386, 386, Color.white);
            var ice = new Image[p.id == "nivora" ? 15 : 0];
            for (int j = 0; j < ice.Length; j++)
            {
                ice[j] = Block("Gelo", 0, 0, 7 + j % 4 * 4, 13 + j % 5 * 5, new Color32(138, 221, 254, 175));
                ice[j].rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            }
            var arm = new Image[18];
            for (int i = 0; i < arm.Length; i++)
                arm[i] = Block("Tentáculo", 0, 0, 65 - i * 2, 65 - i * 2, i % 3 == 0 ? T.danger : purple);
            var eye = Block("Alvo", 0, 0, 80, 55, T.danger);
            var iris = Block("Olho", 0, 0, 46, 37, T.gold);
            var pupil = Block("Pupila", 0, 0, 13, 29, black);
            var incoming = Block("Projétil", 0, 0, 28, 28, T.danger);
            foreach (var part in arm.Append(eye).Append(iris).Append(pupil).Append(incoming))
                part.sprite = RoundPixel();
            var gun = Block("Canhão", 0, -235, 53, 115, new Color32(77, 85, 121, 255));
            gun.rectTransform.pivot = new Vector2(.5f, 0);
            var muzzle = Block("Boca", 0, 0, 61, 22, new Color32(155, 168, 196, 255));
            muzzle.transform.SetParent(gun.transform, false);
            muzzle.rectTransform.anchoredPosition = Vector2.up * 49;
            var glow = Block("Energia", 0, 0, 9, 77, T.light);
            glow.transform.SetParent(gun.transform, false);
            glow.rectTransform.anchoredPosition = Vector2.up * 4;
            for (int side = -1; side <= 1; side += 2)
            {
                var wing = Block("Blindagem", side * 474, -209, 268, 58, new Color32(42, 50, 82, 255));
                wing.rectTransform.localRotation = Quaternion.Euler(0, 0, side * 14);
                for (int i = 0; i < 5; i++)
                    Block("Luz", side * (390 + i * 26), -206 + i * 7, 16, 5, T.light);
            }
            var beam = Block("Feixe", 0, 0, 1, 6, T.light);
            Block("Cabine", 0, -239, 1190, 28, new Color32(42, 50, 82, 255));
            Block("Base", 0, -229, 140, 45, T.muted);
            var horizontal = Block("Mira", 0, 0, 32, 3, T.light);
            var vertical = Block("Mira", 0, 0, 3, 32, T.light);
            var hud = screen.Label("", -288, 20, 65);
            var hint = screen.Label("", 235, 18, 34, T.gold);
            var opening = !profile.ClearedOrbit(p) ? screen.gameObject.AddComponent<RouteOpening>() : null;
            bool objectives = profile.AttemptCount >= 2 && !profile.ClearedOrbit(p);
            int hp = easy ? 10 : 6, stage = 0, hits = 0, goal = easy ? 8 : 11, missed = 0, shots = 0, landed = 0, leaks = 0;
            float timer = 0, cycle = 0, cool = 0, hot = 0, charge = 0, lockout = 0, pulse = 0, helper = 0, elapsed = 0;
            bool overload = false;
            Vector2 point = Vector2.zero;
            float maxTime = easy ? 6 : 4;
            bool auxiliary = profile.Station(1);
            bool engineer = profile.Station(3);
            bool volcanic = p.id == "varkora";
            bool ocean = p.id == "marevia";
            bool bullet = false;
            Vector2 threat = default;
            float nextProjectile = 6, recede = 0;
            int armor = 0;
            int strength = profile.planetProgress.Where(c => c.post == 1 && c.rescued).Select(c => profile.Trait(c, 0)).FirstOrDefault();
            var meter = Block("Integridade do alvo", 0, 194, 230, 5, T.light);
            var heart = Block("Olho central", 0, 0, 152, 93, T.danger);
            var heartIris = Block("Íris central", 0, 0, 50, 62, T.gold);
            var slit = Block("Pupila central", 0, 0, 16, 50, black);
            foreach (var part in new[] { heart, heartIris, slit })
            {
                part.enabled = false;
                part.sprite = RoundPixel();
                part.rectTransform.SetSiblingIndex(arm[0].rectTransform.GetSiblingIndex());
            }
            float flash = 0;
            while (hp > 0 && stage < 2)
            {
                yield return null;
                float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
                recede -= dt;
                elapsed += dt;
                timer += dt;
                bool exposed = recede <= 0;
                if (!exposed)
                    cycle = -dt;
                orb.rectTransform.sizeDelta = Vector2.one * Mathf.Min(410, 250 + elapsed * 1.7f);
                for (int j = 0; j < ice.Length; j++)
                    ice[j].rectTransform.anchoredPosition = new Vector2(Mathf.Repeat(j * 149 + elapsed * 23, 1040) - 520, Mathf.Repeat(j * 71 - elapsed * 35, 410) - 207);
                cycle += dt;
                cool -= dt;
                lockout -= dt;
                helper -= dt;
                pulse -= dt;
                orb.sprite = globe.Frame((int)(elapsed * 7) % CampaignPlanetRotation.FrameCount);
                var pad = Gamepad.current;
                var mouse = Mouse.current;
                if (CampaignControls.UsingPad && pad != null)
                    point += pad.rightStick.ReadValue() * dt * 600;
                else if (mouse != null)
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(card, mouse.position.ReadValue(), null, out point);
                point.x = Mathf.Clamp(point.x, -558, 558);
                point.y = Mathf.Clamp(point.y, -207, 194);
                horizontal.rectTransform.anchoredPosition = vertical.rectTransform.anchoredPosition = point;
                var start = new Vector2(0, -236);
                Vector2 aim = point - start;
                gun.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg - 90);
                Vector2 center = new Vector2(95 * Mathf.Sin(elapsed * 1.5f), 60 * Mathf.Cos(elapsed));
                heart.enabled = heartIris.enabled = slit.enabled = stage == 1;
                heart.rectTransform.anchoredPosition = heartIris.rectTransform.anchoredPosition = slit.rectTransform.anchoredPosition = center;
                flash -= dt;
                heart.color = flash > 0f ? Color.white : T.danger;
                Vector2 target =
                    new Vector2(386 * Mathf.Sin(timer * (easy ? .45f : .72f)), (ocean ? 157 : 120) * Mathf.Cos(timer * .9f));
                for (int j = 0; j < arm.Length; j++)
                {
                    float t = j / 17f;
                    arm[j].enabled = stage == 1 && t < 1 - Mathf.Clamp01(recede / .58f);
                    arm[j].rectTransform.anchoredPosition = Vector2.Lerp(new Vector2(target.x > 0 ? 520 : -520, -180), target, t) + Vector2.up * Mathf.Sin(t * 6) * 55;
                }
                eye.rectTransform.anchoredPosition = iris.rectTransform.anchoredPosition = pupil.rectTransform.anchoredPosition = target;
                eye.rectTransform.sizeDelta = new Vector2(88, 61);
                eye.enabled = iris.enabled = pupil.enabled = exposed;
                iris.color = flash > 0 ? Color.white : cycle > maxTime * .72f ? T.danger : T.gold;
                meter.rectTransform.sizeDelta = new Vector2(320 * (1 - Mathf.Clamp01((float)hits / goal)), 6);
                beam.enabled = cool > .22f;
                bool blast = !easy && pulse <= 0 && (Keyboard.current?.spaceKey.wasPressedThisFrame == true || pad?.buttonSouth.wasPressedThisFrame == true);
                if (blast)
                {
                    pulse = 12;
                    bullet = false;
                    cycle = 0;
                    CampaignAudio.Play(CampaignSound.Repulsion, .5f);
                }
                if ((!easy || stage == 1) && elapsed > nextProjectile && !bullet)
                {
                    nextProjectile = elapsed + (easy ? 7 : volcanic ? 3 : 5);
                    bullet = true;
                    threat = new Vector2(target.x + 140 * Mathf.Cos(timer), 148);
                }
                incoming.enabled = bullet;
                if (bullet)
                {
                    threat = Vector2.MoveTowards(threat, start, dt * 97);
                    incoming.rectTransform.anchoredPosition = threat;
                    if (threat.y < -207)
                    {
                        bullet = false;
                        leaks++;
                        if (!CampaignDev.ProtectHull) hp--;
                    }
                }
                hot = Mathf.Max(0, hot - dt * (engineer ? 32 : 19));
                if (!easy && lockout <= 0 && (Keyboard.current?.rKey.wasPressedThisFrame == true || pad?.buttonWest.wasPressedThisFrame == true))
                {
                    lockout = .65f;
                    hot = 0;
                }
                bool holding = !easy && (mouse?.rightButton.isPressed == true || pad?.leftTrigger.isPressed == true);
                if (holding)
                    charge += dt;
                bool charged = !holding && charge > .6f;
                if (!holding)
                    charge = 0;
                bool fire = charged || mouse?.leftButton.isPressed == true || pad?.rightTrigger.isPressed == true;
                if (fire && cool <= 0 && lockout <= 0)
                {
                    shots++;
                    cool = .3f;
                    beam.enabled = true;
                    beam.rectTransform.anchoredPosition = start + aim * .5f;
                    beam.rectTransform.sizeDelta = new Vector2(aim.magnitude, charged ? 14 : 4);
                    beam.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
                    CampaignAudio.Play(CampaignSound.FlashPush, .23f, interval: .14f);
                    hot += easy ? 0 : charged ? 22 : volcanic ? 12 : 10;
                    if (hot >= 100)
                    {
                        overload = true;
                        lockout = 2;
                        hot = 0;
                    }
                    if (bullet && Vector2.Distance(point, threat) < 36)
                    {
                        bullet = false;
                        landed++;
                    }
                    else if (exposed && Vector2.Distance(point, target) < (easy ? 67 : 48))
                    {
                        landed++;
                        flash = .095f;
                        if (stage == 0)
                        {
                            hits++;
                            timer += 2.6f;
                            recede = .48f;
                            cycle = 0;
                        }
                        else if (stage == 1)
                        {
                            armor += charged ? 5 : 1;
                            if (armor >= 5)
                            {
                                hits += 10;
                                armor = 0;
                                cycle = 0;
                                recede = .58f;
                                timer += 3;
                            }
                        }
                    }
                    else if (stage == 1 && Vector2.Distance(point, center) < 65f)
                    {
                        landed++;
                        flash = .095f;
                        hits += charged ? 8 : 2;
                        // Hitting the eye never resets the tentacle's attack timer.
                    }
                }
                if (auxiliary && helper <= 0 && exposed)
                {
                    helper = 3.4f - strength * .25f;
                    if (bullet)
                        bullet = false;
                    else if (stage == 1)
                        armor = Mathf.Min(4, armor + 1);
                    else
                        cycle = Mathf.Max(0, cycle - 1);
                    CampaignAudio.Play(CampaignSound.FlashPush, .14f);
                }
                if (cycle > maxTime)
                {
                    cycle = 0;
                    if (!CampaignDev.ProtectHull) hp--;
                    if (stage == 1)
                    {
                        missed++;
                        armor = 0;
                    }
                    CampaignAudio.Play(CampaignSound.FurnaceHit, .6f);
                }
                hud.text = "Casco " + hp + "   •   " + Mathf.Min(goal, hits) + "/" + goal +
                    (objectives ? $"   •   Mira {landed * 100 / Mathf.Max(1, shots)}%   •   Golpes {missed}" : "") +
                    (easy ? "   •   Segure para disparar" : lockout > 0 ? "    Resfriando" : $"   Calor {hot:0}%    Carga {Mathf.Min(100, charge * 165):0}%    Pulso {Mathf.Max(0, pulse):0}s");
                hint.text = stage == 0 ? "Intercepte as criaturas" : $"Destrua o olho  •  Tentáculo {armor}/5  •  Romper tira 10% do olho";
                if (hits >= goal)
                {
                    stage++;
                    hits = 0;
                    goal = 100;
                    cycle = 0;
                    recede = 1;
                    CampaignAudio.Play(CampaignSound.Repulsion, .6f);
                }
            }
            heart.enabled = heartIris.enabled = slit.enabled = false;
            foreach (var segment in arm) segment.enabled = false;
            eye.enabled = iris.enabled = pupil.enabled = incoming.enabled = false;
            beam.enabled = meter.enabled = horizontal.enabled = vertical.enabled = false;
            yield return FinishApproach(screen, p, opening, hp > 0, 100 * landed / Mathf.Max(1, shots),
                missed == 0, !easy && (volcanic ? leaks == 0 : !overload), hint, hud);
        }

        private IEnumerator FinishApproach(CampaignPanel screen, CampaignPlanet p, RouteOpening opening,
            bool won, int accuracy, bool protectedHull, bool extraGoal, TMPro.TMP_Text hint, TMPro.TMP_Text hud,
            KeplerDefenseView defense = null)
        {
            bool fresh = !profile.ClearedOrbit(p);
            int bonus = 0;
            if (won && fresh && profile.AttemptCount >= 2)
            {
                if (protectedHull)
                    bonus += 20;
                if (accuracy >= 65)
                    bonus += 10;
                if (extraGoal)
                    bonus += 15;
                bonus = Mathf.Min(40, bonus);
            }
            int amount = won && fresh ? Mathf.RoundToInt(50 * (1 + bonus * .01f)) : 0;
            if (won && fresh)
            {
                profile.souls += amount;
                if (!profile.ClearOrbit(p.id))
                {
                    profile.souls -= amount;
                    won = false;
                }
            }
            if (won && fresh)
            {
                hint.text = hud.text = "";
                yield return opening.Show(screen, p.displayName);
                if (!screen) yield break;
            }
            if (opening) Destroy(opening);
            if (defense) defense.gameObject.SetActive(false);
            hint.text = won ? "Rota aberta  •  " + p.displayName : "Aproximação interrompida";
            hud.text = won ? $"+{amount} almas   •   Bônus {bonus}%    •    Precisão {accuracy}%" : "Tente novamente na estação";
            if (won)
                screen.Choice("Ver missões", -70, () =>
                {
                    screen.Close();
                    requestedMode = FlightMode.Campaign;
                    RouteBoard(catalog.IndexOf(p.id));
                }, 0, 350, true);
            else
                screen.Choice("Tentar novamente", -70, () => { screen.Close(); requestedOrbit = p.id; OpenCannon(); }, 0, 350, true);
            screen.Choice("Voltar à nave", -136, screen.Close, 0, 350);
        }
    }
}
