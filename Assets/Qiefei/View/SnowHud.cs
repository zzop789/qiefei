using UnityEngine;

namespace Qiefei
{
    public sealed partial class FlightHud
    {
        // Flow: 小地图负责远处的距离。只有真实停点进入视野时，才在雪痕尖端立同一面旗。
        void DrawSnowPin()
        {
            if (Event.current.type != EventType.Repaint) return;
            float x = Snow.Pin.x * width;
            if (x < -40 || x > width + 10) return;
            float ground = Snow.Pin.y * height;
            float tagY = ground - Mathf.Clamp(height*.193f,113,185);
            float alpha = Snow.MarkerAlpha * Mathf.InverseLerp(width + 10,width - 28,x) * Mathf.Clamp01((x+24)/32);
            float dx = Mathf.Abs(x - PenguinScreenX / scale);
            float planeY = ground - Snow.PivotHeight * height;
            // 接近低空企鹅时让路，不把旗帜从它对应的世界位置挪开。
            float clearance = Mathf.Max(Mathf.InverseLerp(23,87,dx),
                Mathf.InverseLerp(20,65,Mathf.Abs(planeY-tagY)));
            float pole = Mathf.Max(Mathf.InverseLerp(20,65,dx), Mathf.InverseLerp(88,140,ground-planeY));
            if (!Snow.Passed)
            {
                float centre = Mathf.Clamp(x,52,width-52);
                float a = alpha * clearance;
                for (float y=tagY+17; y<ground-80; y+=10)
                    Fill(Box(x-1,y,2,5),Opacity(Ink,.58f*a));
                Panel(Box(centre-44,tagY-15,88,30),Opacity(Ink,a),7);
                Label(Box(centre-44,tagY-14,88,28),"上局雪痕",15,Opacity(Paper,a),true,true);
            }
            painter.Icon(Box(x-7,ground-87,62,94),160,360,100,152,Opacity(Color.white,alpha*pole));
        }
    }
}
