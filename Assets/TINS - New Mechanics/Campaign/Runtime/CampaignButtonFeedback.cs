using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TINS.Campaign
{
    [DisallowMultipleComponent, RequireComponent(typeof(Button))]
    public sealed class CampaignButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISubmitHandler
    {
        private static AudioSource speaker;
        private static CampaignCatalog catalog;
        private Button button;
        private Vector3 restScale;
        private bool hovered;
        private Coroutine tween;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Listen()
        {
            SceneManager.sceneLoaded -= AttachScene;
            SceneManager.sceneLoaded += AttachScene;
        }

        private static void AttachScene(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != CampaignTravel.BaseScene && scene.name != CampaignTravel.MissionScene &&
                scene.name != CampaignMainMenu.TitleScene && scene.name != "Settings Menu") return;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<Button>(true)) Attach(item);
        }

        internal static void Attach(Button target)
        {
            // Skill nodes already implement hover, click and selection cues on their artwork.
            if (target == null || target.TryGetComponent<CampaignSkillTreeNodeView>(out _) ||
                target.TryGetComponent<CampaignButtonFeedback>(out _)) return;
            target.gameObject.AddComponent<CampaignButtonFeedback>();
        }

        private void OnEnable()
        {
            button = GetComponent<Button>();
            restScale = transform.localScale;
        }

        private void OnDisable()
        {
            if (tween != null) StopCoroutine(tween);
            tween = null;
            hovered = false;
            transform.localScale = restScale;
        }

        private static void Sound(bool click)
        {
            if (catalog == null) catalog = Resources.Load<CampaignCatalog>("CampaignCatalog");
            if (catalog == null) return;
            var clip = click ? catalog.buttonClick : catalog.buttonHover;
            if (clip == null) return;
            if (speaker == null)
            {
                var host = new GameObject("Áudio da interface");
                DontDestroyOnLoad(host);
                speaker = host.AddComponent<AudioSource>();
                speaker.playOnAwake = false;
                speaker.ignoreListenerPause = true;
                speaker.outputAudioMixerGroup = catalog.buttonMixer;
            }
            speaker.PlayOneShot(clip, click ? .42f : .23f);
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            if (!button.IsInteractable()) return;
            Sound(false);
            if (!TryGetComponent<UIActionSkin>(out _)) Animate(1.045f);
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovered = false;
            if (!TryGetComponent<UIActionSkin>(out _)) Animate(1f);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left || !button.IsInteractable()) return;
            if (tween != null) StopCoroutine(tween);
            tween = null;
            if (!TryGetComponent<UIActionSkin>(out _)) transform.localScale = restScale * .94f;
            if (!TryGetComponent<CampaignPlanetMarker>(out _)) Sound(true);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button == PointerEventData.InputButton.Left) Animate(hovered && button.IsInteractable() ? 1.045f : 1f);
        }

        public void OnSubmit(BaseEventData e)
        {
            if (!button.IsInteractable()) return;
            if (!TryGetComponent<CampaignPlanetMarker>(out _)) Sound(true);
            if (!isActiveAndEnabled) return;
            if (!TryGetComponent<UIActionSkin>(out _)) transform.localScale = restScale * .94f;
            Animate(1f);
        }

        private void Animate(float multiplier)
        {
            if (!isActiveAndEnabled || TryGetComponent<UIActionSkin>(out _)) return;
            if (tween != null) StopCoroutine(tween);
            tween = StartCoroutine(Ease(restScale * multiplier));
        }

        private IEnumerator Ease(Vector3 target)
        {
            var start = transform.localScale;
            for (float t = 0; t < .11f; t += Time.unscaledDeltaTime)
            {
                transform.localScale = Vector3.Lerp(start, target, Mathf.SmoothStep(0f, 1f, t / .11f));
                yield return null;
            }
            transform.localScale = target;
            tween = null;
        }
    }
}
