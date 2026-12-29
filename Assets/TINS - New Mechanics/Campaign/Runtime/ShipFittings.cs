using System.Collections.Generic;
using UnityEngine;

namespace TINS.Campaign
{
    // Hand-authored draft sprites on a 16 px grid. Production checklist in Docs/Arte-pendente.md.
    internal sealed class ShipFittings : MonoBehaviour
    {
        private readonly List<Sprite> parts = new();
        private static readonly string[] Console ={
            "...##########...", "..#7777777777#..","..#7111111112#..","..#7144444412#..",
            "..#7141111412#..","..#7144441412#..","..#7111111112#..","..#2222222222#..",
            "...#22222222#...","..#7777777777#..",".#711141411112#.",".#212222222212#.",
            ".#211111111112#.",".#244444444412#.",".#222222222222#.","..############.."};
        private static readonly string[] Flask ={
            "....44444....",".....414.....",".....414.....","....41114....","...4111114...",
            "..444444444..",".44441444444.",".44444441444.","..444444444.."};
        private static readonly string[] Paw ={
            "....44.44....","....44.44....",".44.......44.",".44..444..44.","....44444....",
            "...4444444...","..444444444..","..444444444..","...44...44..."};
        private static readonly string[] Pages ={
            "..444444444..","..411111114..","..414444414..","..411111114..","..414444414..",
            "..411111114..","..414441114..","..411111114..","..444444444.."};
        private static readonly string[] Nest ={
            "...##########...","..#6666666666#..",".#655555555556#.","#65555555555556#",
            "#65533333333556#","#66555555555566#","#56666666666665#",".#555555555555#.","..############.."};
        private static readonly string[] Flora ={
            ".....4....","....844...","44..884.44",".84.84.484",".88484888.","..888888..",
            "...8888...","..######..","..#6665#..","..#4555#..","...####..."};
        private static readonly string[] Ball = { ".###.", "#646#", "#655#", "#656#", ".###." };
        private static readonly string[] Beacon = { ".########.", "#74444442#", ".########." };
        internal static void Install(CampaignBaseController owner, Vector2 board)
        {
            var kit = new GameObject("Cabin additions").AddComponent<ShipFittings>();
            kit.transform.position = board + Vector2.down * 3.4f;
            var cyan = new Color32(84, 241, 212, 255);
            var pink = new Color32(255, 162, 183, 255);
            var gold = new Color32(255, 210, 95, 255);
            void Terminal(BaseStationType type, float x, float y, Color32 tint)
            {
                var icon = kit.Create(type.ToString(), Console, new Vector2(x, y), tint, 9);
                var rows = type == BaseStationType.Lab ? Flask : type == BaseStationType.Cannon ? Crosshair : type == BaseStationType.Archive ? Pages : Paw;
                var symbol = kit.Create("Sign", rows, new Vector2(x, y + 1.62f), tint, 11);
                symbol.transform.SetParent(icon.transform, true);
                icon.gameObject.AddComponent<BaseStationInteractable>().Setup(owner, type, icon);
            }
            Terminal(BaseStationType.Lab, -8.15f, -1.45f, cyan);
            Terminal(BaseStationType.Archive, 8.1f, -1.8f, gold);
            Terminal(BaseStationType.Shelter, -4.5f, -2.1f, pink);
            Terminal(BaseStationType.Cannon, 4.35f, 2.35f, gold);
            Terminal(BaseStationType.Cabin, -4.35f, 2.35f, cyan);
            kit.Decorate(owner.Profile);
            if (owner.Profile.planetProgress.Exists(p => p != null && p.rescued))
            {
                kit.Create("Bed", Nest, new Vector2(3.6f, -.24f), pink, 12);
                kit.Create("Bed", Nest, new Vector2(4.78f, -.24f), gold, 12);
                kit.Create("Ball", Ball, new Vector2(3.05f, -1.18f), cyan, 10);
            }
            int count = 0;
            foreach (var planet in owner.Catalog.planets)
            {
                if (!owner.Profile.IsPurified(planet)) continue;
                float x = (count % 2 == 0 ? -1 : 1) * (4.1f + (count / 2) * 1.2f);
                kit.Create("Botany", Flora, new Vector2(x, 3.5f), cyan, 11);
                kit.Create("Restored light", Beacon, new Vector2(x, 4.25f), gold, 13);
                if (planet.resourceCacheSprite)
                {
                    var sample = kit.Create("Sample " + planet.id, Ball, new Vector2(x, 4.75f), cyan, 10);
                    sample.sprite = planet.resourceCacheSprite;
                    sample.transform.localScale = Vector3.one * (.66f / Mathf.Max(.01f, sample.sprite.bounds.size.x));
                }
                count++;
            }
        }

        private static readonly string[] Crosshair={
            "....4....","..44444..",".4..4..4.",".4.....4.","444.4.444",".4.....4.",".4..4..4.","..44444..","....4...."};
        internal static Vector2 Post(int i)=>i switch {
            1=>new(4.35f,1.6f),2=>new(7.9f,-2.6f),3=>new(-8,-2.3f),4=>new(-4.35f,1.6f),_=>new(-4.55f,-2.95f)};
        private int installed;
        internal void Decorate(CampaignProfile profile)
        {
            for(int i=0;i<7;i++)
            {
                if(!profile.Owns(i)||(installed&(1<<i))!=0)continue;
                installed|=1<<i;
                Create(Voyage.Gifts[i],FurnitureArt(i),new Vector2(-3.2f+i*1.08f,-3.75f),i==6?Color.yellow:Color.cyan,12);
            }
        }
        private static string[] FurnitureArt(int i) => i switch
        {
            1=>new[]{"..55..","..55..","..44..","..55..","..44..","..55..","######"},
            2=>Ball,3=>new[]{"44444444","#555555#",".######."},
            4=>new[]{"555555555","5#######5","555555555","557777755","555555555","#########"},
            5=>new[]{"4444444","..55...","..55555","..55...","5555...","..55...","4444444"},
            _=>Nest
        };
        private readonly Dictionary<int, Sprite> previews = new();
        internal Sprite Preview(int i)
        {
            if (!previews.TryGetValue(i, out var sprite))
                previews[i] = sprite = PixelArt(Voyage.Gifts[i], FurnitureArt(i), i == 6 ? Color.yellow : Color.cyan, 12);
            return sprite;
        }

        private SpriteRenderer Create(string label, string[] rows, Vector2 local, Color32 accent, float ppu)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.transform.localPosition = local;
            renderer.sprite = PixelArt(label, rows, accent, ppu);
            renderer.sortingLayerName = "Player";
            renderer.sortingOrder = 0;
            return renderer;
        }

        private Sprite PixelArt(string label, string[] rows, Color32 accent, float ppu)
        {
            Color32[] palette ={new(0,0,0,0),new(23,24,48,255),new(52,56,78,255),new(87,42,85,255),accent,
                new(121,54,84,255),new(207,101,128,255),new(151,160,191,255),new(47,146,129,255),new(11,10,29,255)};
            int w = rows[0].Length, h = rows.Length;
            var image = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, name = label };
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++)
            {
                char ch = rows[j][i];
                image.SetPixel(i, h - 1 - j, palette[ch == '.' ? 0 : ch == '#' ? 9 : ch - '0']);
            }
            image.Apply(false, true);
            var sprite = Sprite.Create(image, new Rect(0, 0, w, h), Vector2.one * .5f, ppu);
            parts.Add(sprite);
            return sprite;
        }
        private void OnDestroy()
        {
            foreach (var part in parts)
                if (part) { Destroy(part.texture); Destroy(part); }
        }
    }
}
