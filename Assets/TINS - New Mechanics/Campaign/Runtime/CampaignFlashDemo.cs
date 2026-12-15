using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // Unscaled time keeps the preview running while the tutorial pauses the mission.
    internal sealed class CampaignFlashDemo : MaskableGraphic
    {
        public override Texture mainTexture => Texture2D.whiteTexture;
        private float started;
        protected override void OnEnable()
        {
            useLegacyMeshGeneration = false;
            base.OnEnable();
            started = Time.unscaledTime;
        }

        private void Update() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float t = (Time.unscaledTime - started) % 3.2f;
            bool stunned = t >= .85f && t < 2.6f;
            Color32 ink = new(24, 18, 46, 255), light = new(99, 247, 231, 255), gold = new(255, 212, 114, 255);
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
            {
                int i = mesh.currentVertCount;
                mesh.AddVert(a,tint,Vector2.zero);
                mesh.AddVert(b,tint,Vector2.zero);
                mesh.AddVert(c,tint,Vector2.zero);
                mesh.AddVert(d,tint,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }
            void Box(float x, float y, float w, float h, Color32 tint) =>
                Quad(new(x-w/2,y-h/2),new(x-w/2,y+h/2),new(x+w/2,y+h/2),new(x+w/2,y-h/2),tint);

            Box(0,0,326,106,new Color32(104,83,143,255));
            Box(0,0,322,102,ink);
            if (stunned)
            {
                float r = Mathf.Clamp01((t-.85f)*8f);
                Quad(new(-94,-3),new(-94,3),new(-94+220*r,46*r),new(-94+220*r,-46*r),
                    new Color32(128,254,245,(byte)Mathf.Lerp(230,0,(t-.85f)/.8f)));
            }
            Box(-110,3,26,26,light);
            Box(-110,-17,16,14,light);
            Box(-101,6,12,6,ink);
            for (int i=0; i<3; i++)
                Box(-122+12*i,30,8,10,i==2 && stunned ? new Color32(60,56,86,255) : gold);
            for (int i=0; i<2; i++)
            {
                float x = 80+i*54 - 52*Mathf.Min(.85f,t) - 40*Mathf.Max(0,t-2.6f);
                float y = (i==0 ? -13 : 12) + (stunned ? 0 : 3*Mathf.Sin(14*t));
                Color32 tint = stunned ? gold : new Color32(226,108,158,255);
                Box(x,y,25,22,tint);
                Box(x-6,y+3,11,5,ink);
                Box(x-8,y-13,6,6,tint);
                Box(x+8,y-13,6,6,tint);
                if (!stunned) continue;
                for (int j=0; j<3; j++)
                {
                    float a = t*5f+j*2.0944f;
                    Box(x+14*Mathf.Cos(a),y+21+4*Mathf.Sin(a),5,5,gold);
                }
            }
        }
    }
}
