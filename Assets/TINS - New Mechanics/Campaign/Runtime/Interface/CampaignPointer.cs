using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;

namespace TINS.Campaign
{
    [DefaultExecutionOrder(950)]
    internal sealed class CampaignPointer : MonoBehaviour
    {
        private readonly Dictionary<(Texture2D source, bool snow), Texture2D> textures = new();
        private readonly List<RaycastResult> hits = new();
        private PointerEventData pointer;
        private EventSystem events;
        private Texture2D last;
        private bool lastSnow;
        private int pixel;
        private Vector2 origin;
        private bool canDrag, adjustingSlider;
        private RectTransform effects;

        private void LateUpdate()
        {
            var mouse = Mouse.current;
            if (mouse == null || !Cursor.visible || Cursor.lockState == CursorLockMode.Locked) return;
            if (pixel != T.Pixel)
            {
                Clear();
                pixel = T.Pixel;
            }
            if (events != EventSystem.current)
            {
                events = EventSystem.current;
                pointer = events ? new PointerEventData(events) : null;
            }
            var pos = mouse.position.ReadValue();
            if (CampaignMissionVignette.IsLoading) { Set(T.hourglassBusy,3,6); return; }
            var mission = CampaignMissionRuntime.Active;
            if (mission && (!mission.IsResolved || mission.AwaitingExtraction) &&
                Time.timeScale > 0 && !CampaignJourneyPopup.IsOpen)
            {
                // The original 320px cursor contains a 16-by-16 pixel design.
                if (T.missionReticle) SetTexture(T.missionReticle,16,16,8,8, mission.Planet?.id == "nivora");
                else Set(T.crosshairs,7,7);
                canDrag = false;
                return;
            }
            GameObject hit = null;
            if (events && pointer != null)
            {
                pointer.Reset();
                pointer.position = pos;
                events.RaycastAll(pointer,hits);
                if (hits.Count > 0) hit = hits[0].gameObject;
                hits.Clear();
            }
            var control = hit ? hit.GetComponentInParent<Selectable>() : null;
            if (mouse.leftButton.wasPressedThisFrame)
            {
                adjustingSlider = control is Slider;
                canDrag = hit && hit.GetComponentInParent<IDragHandler>() != null;
                origin = pos;
                if (control && control.IsInteractable()) Click(pos);
            }
            if (mouse.leftButton.isPressed && adjustingSlider) Set(T.handUp,3,0);
            else if (mouse.leftButton.isPressed && canDrag && (origin-pos).sqrMagnitude > 16f) Set(T.moveAll,7,7);
            else if (control && !control.IsInteractable()) Set(T.pointerUnavailable,0,0);
            else if (control && mouse.leftButton.isPressed) Set(T.grab,4,3);
            else if (control) Set(T.handUp,3,0);
            else Set(T.arrowLarge,0,0);
        }

        private void Click(Vector2 position)
        {
            if (!effects)
            {
                var c = new GameObject("Cliques",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
                c.transform.SetParent(transform,false);
                c.renderMode = RenderMode.ScreenSpaceOverlay;
                c.sortingOrder = 31000;
                effects = (RectTransform)c.transform;
            }
            var pulse = Layer(effects,"Eco",T.violet);
            Place(pulse.rectTransform,Vector2.zero,position.x,position.y,1,1);
            pulse.gameObject.AddComponent<UISpritePulse>().Play(pulse,T.clickFrames);
        }

        private void Set(Sprite sprite, float x, float y)
        {
            var src = sprite.texture;
            SetTexture(src,src.width,src.height,x,y);
        }

        private void SetTexture(Texture2D src, int w, int h, float x, float y, bool snow = false)
        {
            if (last == src && lastSnow == snow) return;
            lastSnow = snow;
            last = src;
            if (!textures.TryGetValue((src, snow), out var texture))
            {
                int width = w * pixel, height = h * pixel;
                texture = new Texture2D(width,height,TextureFormat.RGBA32,false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    anisoLevel = 0
                };
                var original = src.GetPixels32();
                var data = new Color32[width*height];
                for (int i=0; i<data.Length; ++i)
                {
                    int sx = (2 * (i % width / pixel) + 1) * src.width / (2 * w);
                    int sy = (2 * (i / width / pixel) + 1) * src.height / (2 * h);
                    Color32 color = original[sy * src.width + sx];
                    // Recolor only the white ring. Keep its dark outline, alpha and hotspot.
                    data[i] = snow && color.r > 160 && color.g > 160 && color.b > 160
                        ? new Color32(197, 118, 255, color.a) : color;
                }
                texture.SetPixels32(data);
                texture.Apply();
                textures[(src, snow)] = texture;
            }
            // Draw at the exact game pixel size, avoiding a second resize by the OS cursor theme.
            Cursor.SetCursor(texture,new Vector2(x,y)*pixel,CursorMode.ForceSoftware);
        }

        private void OnDisable() => Clear();

        private void Clear()
        {
            Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
            foreach (var texture in textures.Values) Destroy(texture);
            textures.Clear();
            last = null;
        }
    }
}
