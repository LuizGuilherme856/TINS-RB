using System;
using UnityEngine;

namespace TINS.Campaign
{
    // Both sheets are anchored at the same point on the ground. Artwork uses top-left coordinates.
    internal sealed class FurnaceRepulsion : IDisposable
    {
        private const string Folder = "FurnaceRepulsion/";
        private const float PixelsPerUnit = 16f;

        [Serializable] private class Layer
        {
            public int[] quadro, centro, centro_onda_desde_topo_esquerdo;
        }

        [Serializable] private class Sequence
        {
            public string[] niveis;
            public int[] raios_px, duracao_ms;
            public int frames, colunas, impacto_frame_base_1;
            public Layer torre, onda;
        }

        private static Sequence sequence;
        private static Sequence Data => sequence ??= JsonUtility.FromJson<Sequence>(
            Resources.Load<TextAsset>(Folder + "animacao").text);

        internal static float Radius(int rank) => rank <= 0 ? 0f :
            Data.raios_px[Mathf.Min(rank, Data.raios_px.Length) - 1] / PixelsPerUnit;

        internal readonly int Rank;
        internal readonly Sprite Idle;
        internal readonly Sprite[] Body, Wave;
        internal int[] Durations => Data.duracao_ms;
        internal int ImpactFrame => Data.impacto_frame_base_1 - 1;

        internal FurnaceRepulsion(int rank)
        {
            Rank = Mathf.Clamp(rank, 1, Data.niveis.Length);
            string prefix = Folder + Data.niveis[Rank - 1] + "-";
            var tower = Data.torre;
            var wave = Data.onda;
            Idle = Slice(prefix + "torre", tower, tower.centro_onda_desde_topo_esquerdo, 1)[0];
            Body = Slice(prefix + "torre-64x53", tower, tower.centro_onda_desde_topo_esquerdo, Data.frames);
            Wave = Slice(prefix + "onda-208x144", wave, wave.centro, Data.frames);
        }

        private static Sprite[] Slice(string path, Layer layer, int[] origin, int count)
        {
            var texture = Resources.Load<Texture2D>(path);
            int w = layer.quadro[0], h = layer.quadro[1];
            var pivot = new Vector2(origin[0] / (float)w, 1f - origin[1] / (float)h);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(i % Data.colunas * w, texture.height - (1 + i / Data.colunas) * h, w, h);
                frames[i] = Sprite.Create(texture, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                frames[i].name = $"{path} {i + 1}";
            }
            return frames;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(Idle);
            foreach (var sprite in Body) UnityEngine.Object.Destroy(sprite);
            foreach (var sprite in Wave) UnityEngine.Object.Destroy(sprite);
        }
    }
}
