using System.Collections.Generic;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class PavingPattern {
    // The same physical curb anchors strips of different widths and directions.
    internal static float3 CurbAnchor(float3 center,float3 forward,float width,bool reverse)
        =>center+Geometry.Left(forward)*(reverse?-.5f:.5f)*width;

    // Each cross-section owns its repeat phase. Adjacent owners get the same value
    // even when loaded independently or constructed in opposite directions.
    internal static void Map(List<float3> points,List<float2> uv,float3 start,float3 end,
        float length,float oldPhase,float width,bool reverse,float scale,bool world) {
        if(world){for(int i=0;i<points.Count;i++)uv[i]=points[i].xz*scale;return;}
        float direction=reverse?-1:1;
        double a=((double)start.x+start.z)*scale,b=((double)end.x+end.z)*scale;
        double expected=direction*length*scale;
        double advance=b-a+System.Math.Round(expected-(b-a));
        if(length>.001 && advance*direction<=0)advance+=direction;
        float first=(float)(a-System.Math.Floor(a)),delta=(float)advance;
        for(int i=0;i<uv.Count;i++){
            var metres=uv[i]*8;
            float distance=metres.y-oldPhase;
            float t=math.saturate(distance/math.max(.001f,length));
            float blend=math.abs(delta)<math.abs((float)expected)*.4f?t:math.smoothstep(0,1,t);
            uv[i]=new float2((reverse?width-metres.x:metres.x)*scale,
                first+distance*direction*scale+(delta-(float)expected)*blend);
        }
    }
 }
}