using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static TINS.Campaign.UIChrome;
using static TINS.Campaign.CampaignText;

namespace TINS.Campaign
{
    // Geometry is specified in native art pixels, converted to the 720p design grid here.
    internal sealed class CampaignSkillDetail
    {
        private readonly RectTransform slot, root;
        private readonly Image frame, header, icon, arrow, warning, costRule, divider;
        private readonly TMP_Text title, level, state, description, effect, now, next, left, right, price, cost, status;
        private readonly CampaignDetailButton buy, refund;
        private readonly ScrollRect scroll;
        private float scrollStart;

        internal static Sprite Art(string path) => Resources.Load<Sprite>("SkillDetail/" + path);

        private static string Theme(string id) => id switch
        {
            "flash-duration" or
            "flash-area" or
            "flash-capacity" or
            "flash-recharge" or
            "flash-cone-push" or
            "elite-flash-recovery" or
            "mastery-light" => "flash",
            "gun-damage" or
            "gun-critical" or
            "super-critical" or
            "last-shot" or
            "double-tap" or
            "scatter-shot" or
            "explosive-reload" or
            "mastery-ballistics" => "balistica",
            "tower-health" or
            "furnace-repair" or
            "flash-repulsion" or
            "guardian-blades" or
            "blade-turret" or
            "mastery-bastion" => "fornalha",
            "speed" or
            "solar-vigor" or
            "extra-dash" or
            "monkey-decoy" or
            "mastery-motion" => "movimento",
            "soul-drop" or
            "light-growth" or
            "crystal-magnet" or
            "mastery-cat-courier" or
            "mastery-delivery-speed" or
            "mastery-souls" => "almas",
            "weapon-laser-pistol" or
            "weapon-fuzil" or
            "weapon-auto-pistol" or
            "weapon-simple-revolver" or
            "weapon-sawedoff-shotgun" or
            "weapon-ww1-veteran" => "arsenal",
            _ => "flash"
        };

        private static void At(RectTransform rect, float x, float y, float w, float h) =>
            Place(rect, Vector2.up, x * 2 + w, -y * 2 - h, w * 2, h * 2);

        internal static TMP_Text Label(Transform parent, string name, float size, bool bold)
        {
            var text = new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
            text.transform.SetParent(parent,false);
            Style(text,size,bold);
            return text;
        }

        private static void Style(TMP_Text text,float size,bool bold)
        {
            Type(text,size,bold);
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSizeMin = 8;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Truncate;
        }

        private TMP_Text Field(string name,float x,float y,float w,float h,float size,bool bold = false)
        {
            var label = Label(root,name,size,bold);
            At(label.rectTransform,x,y,w,h);
            return label;
        }

        private Image Part(string key,int x,int y)
        {
            var image = Layer(root,key,Color.white);
            image.sprite = Art("ui/"+key);
            At(image.rectTransform,x,y,image.sprite.rect.width,image.sprite.rect.height);
            return image;
        }

        public CampaignSkillDetail(TMP_Text heading,TMP_Text body,TMP_Text amount,TMP_Text message,
            Image emblem,Button purchase,Button giveBack)
        {
            slot = (RectTransform)heading.transform.parent;
            slot.GetComponent<Image>().enabled = false;
            foreach (Transform child in slot) child.gameObject.SetActive(false);
            frame = Layer(slot,"Skill detail B",Color.white);
            root = frame.rectTransform;
            frame.sprite = Art("ui/painel");
            frame.type = Image.Type.Sliced;
            Place(root,Center,0,0,304,536);

            void Adopt(Component target)
            {
                target.transform.SetParent(root,false);
                target.gameObject.SetActive(true);
            }
            header = Layer(root,"Header",Color.white);
            At(header.rectTransform,10,8,132,56);
            icon = emblem;
            Adopt(icon);
            icon.raycastTarget = false;
            At(icon.rectTransform,60,20,32,32);
            title = heading;
            Adopt(title);
            Style(title,31,true);
            title.richText = false;
            At(title.rectTransform,8,66,136,19);
            level = Field("Rank",9,84,62,13,18);
            level.alignment = TextAlignmentOptions.MidlineRight;
            level.color = T.secondary;
            state = Field("State",82,84,61,13,18);
            state.alignment = TextAlignmentOptions.MidlineLeft;
            Part("separador",74,89);

            var view = Layer(root,"Description window",Color.clear);
            view.raycastTarget = true;
            At(view.rectTransform,10,99,132,37);
            view.gameObject.AddComponent<RectMask2D>();
            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20;
            scroll.viewport = view.rectTransform;
            description = body;
            Adopt(body);
            body.rectTransform.SetParent(view.transform,false);
            Style(body,19,false);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.rectTransform.anchorMin = body.rectTransform.anchorMax = body.rectTransform.pivot = new Vector2(.5f,1);
            scroll.content = body.rectTransform;
            divider = Part("divisor",10,136);
            effect = Field("Effect",10,144,132,13,18,true);
            effect.color = T.secondary;
            now = Field("Current",10,158,63,12,18);
            next = Field("Next",79,158,63,12,18);
            now.color = next.color = T.secondary;
            left = Field("Current benefit",10,170,58,18,28,true);
            right = Field("Next benefit",83,170,59,18,28,true);
            right.color = T.light;
            arrow = Part("seta",70,174);
            Part("divisor-joia",10,189);
            cost = Field("Cost",11,198,39,15,21,true);
            cost.alignment = TextAlignmentOptions.MidlineLeft;
            price = amount;
            Adopt(price);
            Style(price,21,true);
            price.raycastTarget = true;
            price.alignment = TextAlignmentOptions.MidlineLeft;
            costRule = Part("separador-custo",104,201);
            status = message;
            Adopt(status);
            Style(status,17,true);
            status.color = T.gold;
            status.textWrappingMode = TextWrappingModes.Normal;
            warning = Part("aviso",27,217);
            CampaignDetailButton ActionButton(Button button,int x)
            {
                Adopt(button);
                At((RectTransform)button.transform,x,232,62,24);
                var skin = button.gameObject.AddComponent<CampaignDetailButton>();
                skin.Bind(button,button == purchase);
                return skin;
            }
            buy = ActionButton(purchase,12);
            refund = ActionButton(giveBack,78);
            Fit();
        }

        internal void Fit()
        {
            float scale = Mathf.Abs(slot.lossyScale.x);
            if (scale <= 0 || !frame.canvas) return;
            float fit = Mathf.Min(slot.rect.width / 152,slot.rect.height / 268) * scale;
            float pixel = Mathf.Min(Mathf.Round(UIPixelMetric.Unit(slot) * scale), Mathf.Max(1,Mathf.Floor(fit+.01f)));
            if (fit < 1) pixel = fit;
            root.localScale = Vector3.one * (pixel / (2 * scale));
            Vector3 center = slot.TransformPoint(slot.rect.center);
            root.position = new Vector3(Mathf.Round(center.x),Mathf.Round(center.y),center.z);
            frame.pixelsPerUnitMultiplier = frame.canvas.referencePixelsPerUnit / 32f;
            if (scroll.vertical && scroll.velocity.sqrMagnitude > .01f) scrollStart = Time.unscaledTime;
            float travel = scroll.content.rect.height - scroll.viewport.rect.height;
            if (travel > 0 && Time.unscaledTime > scrollStart + 3)
                scroll.verticalNormalizedPosition = 1 - Mathf.PingPong((Time.unscaledTime-scrollStart-3)*14,travel)/travel;
        }

        internal void Show(CampaignSkill skill,CampaignProfile profile,int rank,bool allowed,bool refundable,
            string notice,string special)
        {
            bool max = rank >= skill.maximumRank;
            bool flash = skill.id == CampaignProfile.FlashSkillId;
            bool weapon = skill.effectType == CampaignSkillEffectType.WeaponUnlock;
            bool stats = weapon || skill.effectType == CampaignSkillEffectType.SoulDropChance;
            header.sprite = Art("cabecalhos/"+Theme(skill.id));
            icon.sprite = Art("icones/"+skill.id) ?? skill.TreeIcon;
            icon.enabled = icon.sprite;
            title.text = skill.DisplayName;
            level.text = Format("skill.tree.view.level.caps",rank,skill.maximumRank);
            state.text = Get(max ? "skill.tree.view.max.level" : rank > 0 ? "skill.detail.active" :
                allowed ? "ship.available" : "ship.locked");
            state.color = max ? T.gold : rank > 0 || allowed ? T.light : T.secondary;
            string summary = flash ? Get("skill.detail.flash") : skill.Description;
            if (weapon && skill.GetUnlockedWeapon())
                summary = new CampaignWeaponStats(skill.GetUnlockedWeapon()).WeaponClass(skill);
            bool compare = !stats && !max && skill.maximumRank > 1 && rank+1 >= skill.effectStartsAtRank;
            string Value(int n)
            {
                Vector2 v = skill.EffectAtRank(n);
                if (flash) return $"+{v.x*100:0.#}%";
                if (skill.effectType == CampaignSkillEffectType.GunCritical) return $"{v.x:0.#}%";
                return CampaignSkillTreeView.FormatEffectValue(skill,v.x,v.y);
            }
            string current = Value(rank);
            compare &= current.Length > 0;
            bool oneValue = !stats && !compare && current.Length > 0 && max;
            bool simple = !oneValue && !compare && !stats;
            if (flash && rank == 0) summary += "\n" + special;
            if (stats) summary += "\n" + special;
            description.text = summary;
            float height = simple || stats ? 178 : 74;
            scroll.viewport.sizeDelta = new Vector2(264,height);
            scroll.viewport.anchoredPosition = new Vector2(152,-198-height*.5f);
            float needed = description.GetPreferredValues(summary,264,Mathf.Infinity).y;
            scroll.vertical = needed > height * (CampaignAccess.Larger ? 1f : 1.52f);
            scroll.content.sizeDelta = new Vector2(264,scroll.vertical ? Mathf.Ceil(needed)+2 : height);
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
            scrollStart = Time.unscaledTime;
            divider.enabled = !simple && !stats;
            effect.text = !divider.enabled ? "" : flash ? Format("skill.detail.duration",skill.EffectPerRank.x*100) : Get("skill.detail.effect");
            arrow.enabled = compare;
            now.text = compare ? Get("skill.tree.view.current").Trim() : "";
            next.text = compare ? Get("skill.tree.view.next").Trim() : "";
            left.text = compare || oneValue ? current : "";
            At(left.rectTransform,10,compare ? 170 : 158,compare ? 58 : 132,compare ? 18 : 29);
            right.text = compare ? Value(rank+1) : "";
            left.textWrappingMode = right.textWrappingMode = TextWrappingModes.Normal;

            bool pad = CampaignControls.UsingPad;
            cost.text = max ? "" : Get("base.controller.cost");
            int material = max ? 0 : skill.ResourceCostForRank(rank);
            costRule.enabled = material > 0;
            At(price.rectTransform,pad ? 48 : 60,198,pad ? 96 : 82,16);
            price.text = max ? "" : CampaignCatalog.Price("almas",skill.CostForRank(rank),profile.souls);
            if (material > 0)
                price.text += (pad ? "<pos=102>" : "<pos=104>") + CampaignCatalog.Price(skill.ResourceIdForRank(rank),material,profile.Resource(skill.ResourceIdForRank(rank)));
            At(costRule.rectTransform,pad ? 94 : 104,201,1,9);
            status.text = notice;
            warning.enabled = !allowed && !max && !string.IsNullOrEmpty(notice);
            At(status.rectTransform,warning.enabled ? 22 : 10,214,warning.enabled ? 120 : 132,15);
            // Keep the warning inside its reserved margin even when the new font fills the whole row.
            float warningX = Mathf.Max(15, 73 - status.preferredWidth / 4);
            warning.rectTransform.anchoredPosition = new Vector2(2 * Mathf.Round(warningX), -442);
            string action = max ? Get("skill.tree.view.max.level") : (pad ? CampaignControls.SubmitIcon+" " : "") + Get("skill.tree.view.buy");
            buy.Show(action,max ? "maximo" : allowed ? null : "bloqueado");
            string back = (pad && refundable ? CampaignControls.Display("<Gamepad>/buttonWest",CampaignControls.DeviceType)+" " : "") + Get("skill.detail.refund");
            refund.Show(back, refundable ? null : "inativo",refundable ? CampaignCatalog.ResourceIcon("almas") +
                "<color=#72EDD5>+"+profile.RefundValue(skill)+"</color>  "+Format("skill.detail.fee",CampaignProfile.RefundFeePercent) : "");
        }
    }
}
