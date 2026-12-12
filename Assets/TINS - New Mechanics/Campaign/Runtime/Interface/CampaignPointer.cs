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
        private readonly Dictionary<Sprite,Texture2D> textures = new();
        private readonly List<RaycastResult> hits = new();
        private PointerEventData pointer;
        private EventSystem events;
        private Sprite last;
        private int pixel;
        private Vector2 origin;
        private bool canDrag;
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
            bool combat = CampaignMissionRuntime.Active != null && Time.timeScale > 0 && !CampaignJourneyPopup.IsOpen;
            if (CampaignMissionVignette.IsLoading) { Set(T.hourglassBusy,3,6); return; }
            if (combat) { Set(T.crosshairs,7,7); return; }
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
                canDrag = hit && hit.GetComponentInParent<IDragHandler>() != null;
                origin = pos;
                if (control && control.IsInteractable()) Click(pos);
            }
            if (mouse.leftButton.isPressed && canDrag && (origin-pos).sqrMagnitude > 16f) Set(T.moveAll,7,7);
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
            if (last == sprite) return;
            last = sprite;
            if (!textures.TryGetValue(sprite, out var texture))
            {
                var src = sprite.texture;
                int width = src.width * pixel, height = src.height * pixel;
                texture = new Texture2D(width,height,TextureFormat.RGBA32,false) { filterMode = FilterMode.Point };
                var original = src.GetPixels32();
                var data = new Color32[width*height];
                for (int i=0; i<data.Length; ++i)
                    data[i] = original[i/width/pixel * src.width + i%width/pixel];
                texture.SetPixels32(data);
                texture.Apply();
                textures[sprite] = texture;
            }
            Cursor.SetCursor(texture,new Vector2(x,y)*pixel,CursorMode.Auto);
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