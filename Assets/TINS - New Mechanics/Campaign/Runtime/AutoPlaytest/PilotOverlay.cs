#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using UnityEngine;

namespace TINS.Campaign
{
    internal sealed class PilotOverlay
    {
        private Camera camera;
        private string legend;
        private float next;
        private static readonly string[] actions = Enum.GetNames(typeof(PilotAction));

        private Vector2 Point(Vector2 p)
        {
            var s = camera.WorldToScreenPoint(p);
            return new Vector2(s.x, Screen.height - s.y);
        }
        private void Line(Vector2 a,Vector2 b,Color color,float width=2)
        {
            var start = Point(a);
            var d = Point(b) - start;
            var matrix = GUI.matrix;
            GUI.color = color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,start);
            GUI.DrawTexture(new Rect(start.x,start.y,d.magnitude,width),Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }

        internal void Draw(AIPlayerController pilot,string skill)
        {
            if (Event.current.type != EventType.Repaint || pilot?.Current == null) return;
            if (!camera) camera = Camera.main;
            if (!camera) return;
            var o = pilot.Current;
            Vector2 here = pilot.Position;
            var old = GUI.color;
            for (int i=0; i<o.count;i++)
            {
                var e = o.threats[i];
                Line(e.position,e.position+e.velocity*.5f,Color.magenta);
                float radius = e.charging ? 1.6f : e.missile ? .32f : .9f;
                Vector2 p = e.position+Vector2.right*radius;
                for (int j=1;j<=12;j++)
                {
                    Vector2 q = e.position + new Vector2(Mathf.Cos(j*Mathf.PI/6),Mathf.Sin(j*Mathf.PI/6))*radius;
                    Line(p,q,new Color(1,.25f,.2f,.7f),1);
                    p=q;
                }
            }
            for(int i=0; i<pilot.Move.scores.Length; i++)
                Line(here,here+pilot.Move.Exit(i)*1.5f,pilot.Move.scores[i]>0 ? Color.green : Color.red,1);
            if(o.target) Line(here,o.focus,Color.yellow);
            Line(here,pilot.Brain.Goal,Color.white,1);
            Line(here,here+pilot.Move.Direction*2,Color.green,4);
            Line(here,here+pilot.Aiming.Aim*3,Color.cyan,3);
            GUI.color = old;
            if (legend==null || Time.unscaledTime>=next)
            {
                next=Time.unscaledTime+.18f;
                legend=$"{pilot.Brain.Action}  •  {pilot.Brain.Reason}\nReação {pilot.Human.Reaction*1000:F0} ms  •  Próxima compra: {skill}\n";
                for(int i=0;i<actions.Length;i++)
                    legend += $"{actions[i]} {pilot.Brain.utility[i]:F2}" + (i%3==2 ? "\n" : "   ");
                legend+="\nVerde: rota   Ciano: mira   Amarelo: alvo\nBranco: objetivo   Rosa: previsão de 0,5 s";
            }
            GUI.Box(new Rect(12,125,362,152),legend);
        }
    }
}
#endif
