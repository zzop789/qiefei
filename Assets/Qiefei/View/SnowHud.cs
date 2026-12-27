using UnityEngine;

namespace Qiefei
{
    public sealed partial class FlightHud
    {
        // 只在伙伴实际进入画面时显示一个气泡，遇到低空主角就让出位置。
        void DrawSnowPin()
        {
            if (Event.current.type != EventType.Repaint || Snow.Passed) return;
            float x = Snow.Pin.x*width;
            if (x < -40 || x > width+10) return;
            float ground = Snow.Pin.y*height;
            float clearance = worldFlags.RescueClearance(Nodes, Snow.Target, width / Mathf.Max(1, projection.Span));
            float tagY = ground - Mathf.Max(Mathf.Clamp(height * .15f, 96, 160), clearance);
            float planeY = ground - Snow.PivotHeight*height;
            float alpha = Snow.MarkerAlpha*Mathf.InverseLerp(width+10,width-28,x)*Mathf.Clamp01((x+24)/32);
            float dx = Mathf.Abs(x - PenguinScreenX/scale);
            alpha *= Mathf.Max(Mathf.InverseLerp(23,87,dx),Mathf.InverseLerp(20,65,Mathf.Abs(planeY-tagY)));
            float centre = Mathf.Clamp(x,41,width-41);
            Panel(Box(centre-35,tagY-14,70,28),Opacity(Ink,alpha),12);
            Label(Box(centre-35,tagY-14,70,28),"救救我",15,Opacity(Paper,alpha),true,true);
            Panel(Box(centre-3,tagY+17,6,6),Opacity(Ink,alpha),3);
        }
    }
}
