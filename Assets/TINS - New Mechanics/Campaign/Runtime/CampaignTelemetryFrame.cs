using UnityEngine;
using UnityEngine.UI;

namespace TINS.Campaign
{
    // One mesh behind the result labels. Coordinates use the same 1600 x 900 canvas as the panel.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class CampaignTelemetryFrame : MaskableGraphic
    {
        private int completed, goal;
        private bool twoRows;
        private static readonly Color32 Lilac = new(177, 119, 248, 255);
        private static readonly Color32 Shadow = new(61, 39, 102, 255);
        private static readonly Color32 Ink = new(12, 11, 27, 255);
        internal static readonly Color32 Mint = new(153, 250, 224, 255);

        internal void Bind(CampaignExpeditionResult result)
        {
            raycastTarget = false;
            completed = result.completed;
            goal = Mathf.Max(1, result.goal);
            twoRows = result.resources > 0;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Panel(12, 29, new Color32(39, 29, 70, 255));
            Panel(19, 25, new Color32(94, 62, 147, 255));
            Panel(22, 24, new Color32(23, 17, 42, 255));
            Panel(28, 21, Lilac);
            Panel(33, 19, new Color32(72, 46, 113, 255));
            Panel(36, 17, Ink);

            // Header, footer and clipped rails.
            foreach (int side in new[] { -1, 1 })
            {
                foreach (int top in new[] { -1, 1 })
                {
                    float y = top * 574;
                    Line(723*side,y,749*side,y,4,Lilac);
                    Line(749*side,y,777*side,top*546,4,Lilac);
                    Line(777*side,top*546,777*side,top*508,4,Lilac);
                    Line(455*side,top*579,625*side,top*579,4,Shadow);
                    Line(625*side,top*579,639*side,top*565,4,Lilac);
                }
                foreach (float y in new[] { 464f, -383f })
                {
                    Line(760*side,y+7,630*side,y+7,6,Shadow);
                    Line(630*side,y+7,622*side,y,5,Shadow);
                }
            }
            Line(-765,464,765,464,3,Lilac);
            Line(-765,-383,765,-383,3,Lilac);
            Line(-244,455,-226,437,3,Lilac);
            Line(-226,437,-226,-356,3,Lilac);
            Line(-226,-356,-244,-374,3,Lilac);
            for (int i=0;i<3;i++)
                Slash(167+55*i,516,41,46,34,new Color32(88,56,146,(byte)(255-48*i)));
            for (int i=0;i<2;i++) Slash(-706+28*i,-477,17,34,25,Shadow);
            if (twoRows)
            {
                Line(-180,68,715,68,2,Lilac);
                Reward(244);
                Reward(-136);
            }
            else Reward(44);

            // Radial marks follow the animated map sprite without changing its material.
            Vector2 center = new(-490,184);
            for (int i=1;i<=68;i++)
            {
                float x = -736 + Mathf.Repeat(i*173.31f,484);
                float y = -74 + Mathf.Repeat(i*i*17.177f,498);
                float r = (new Vector2(x,y)-center).sqrMagnitude;
                if (r > 219*219 || r < 197*197)
                    Line(x,y,x+3,y,3,new Color32(190,179,255,(byte)(65+i%4*43)));
            }
            for (int i=0;i<180;i++)
            {
                if (i%45 < 2 || i%45 > 42) continue;
                bool accent = i is >= 70 and <= 79 or >= 160 and <= 169;
                Vector2 a = center + Unit(i*2)*224, b = center + Unit(i*2+2)*224;
                Line(a.x,a.y,b.x,b.y,accent ? 8 : 1.8f,accent ? Lilac : new Color32(114,83,169,255));
            }
            for (int i=0;i<24;i++)
            {
                bool major = i%6 == 0;
                var axis = Unit(i*15);
                var a = center + axis*(major ? 214 : 219);
                var b = center + axis*(major ? 236 : 224);
                Line(a.x,a.y,b.x,b.y,major ? 4 : 2,major ? Lilac : Shadow);
            }
            float stride = 356f/goal;
            for (int i=0;i<goal;i++)
            {
                float x = center.x+(i-(goal-1)*.5f)*stride;
                bool lit = i<completed;
                Slash(x,-282,stride-7,29,23,lit ? Mint : new Color32(125,111,184,255));
                Slash(x,-282,stride-13,24,19,lit ? new Color32(117,231,203,255) : new Color32(44,38,76,255));
            }

            void Reward(float y)
            {
                Line(28,y-67,28,y+67,2.5f,Lilac);
                Line(385,y-64,385,y-22,2.5f,Lilac);
            }
            void Panel(float inset, float cut, Color32 tint)
            {
                float x=800-inset, y=594-inset;
                Quad(new(-x+cut,y),new(x-cut,y),new(x,y-cut),new(-x,y-cut),tint);
                Quad(new(-x,y-cut),new(x,y-cut),new(x,-y+cut),new(-x,-y+cut),tint);
                Quad(new(-x,-y+cut),new(x,-y+cut),new(x-cut,-y),new(-x+cut,-y),tint);
            }
            void Slash(float x,float y,float width,float height,float skew,Color32 tint)
            {
                Vector2 p = new(x-width*.5f-skew*.5f,y-height*.5f);
                Vector2 up = new(skew,height), across = new(width,0);
                Quad(p,p+up,p+up+across,p+across,tint);
            }
            void Line(float x, float y, float x2, float y2, float width, Color32 tint)
            {
                Vector2 a=new(x,y), b=new(x2,y2);
                var n = Vector2.Perpendicular(b-a).normalized * (width*.5f);
                Quad(a-n,a+n,b+n,b-n,tint);
            }
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
            {
                int k=vh.currentVertCount;
                vh.AddVert(a,tint,Vector2.zero);
                vh.AddVert(b,tint,Vector2.zero);
                vh.AddVert(c,tint,Vector2.zero);
                vh.AddVert(d,tint,Vector2.zero);
                vh.AddTriangle(k,k+1,k+2);
                vh.AddTriangle(k,k+2,k+3);
            }
        }

        private static Vector2 Unit(float degrees) =>
            new(Mathf.Cos(degrees*Mathf.Deg2Rad), Mathf.Sin(degrees*Mathf.Deg2Rad));
    }
}
