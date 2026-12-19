using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Rendering;
using Unity.Mathematics;
using UnityEngine;

namespace RoadStyleIntoKorea {
 internal sealed class ParallelDottedOverlay {
  readonly List<Geometry.Arc> arcs=new List<Geometry.Arc>();
  readonly List<Bezier4x3> single=new List<Bezier4x3>(1);

  internal static void DrawSnapEndpoint(OverlayRenderSystem.Buffer draw,List<float3> points,float3 hit,float scale){
   if(points.Count==0)return;
   var nearest=points[0];
   for(int i=1;i<points.Count;i++)if(math.distancesq(hit,points[i])<math.distancesq(hit,nearest))nearest=points[i];
   float diameter=math.clamp(15f*scale,.65f,2.2f);
   draw.DrawCircle(new Color(.55f,.94f,1,1),new Color(.05f,.50f,.85f,.24f),diameter*.13f,
    default,new float2(0,1),nearest+new float3(0,.09f,0),diameter);
  }

  internal void DrawOne(OverlayRenderSystem.Buffer draw,Bezier4x3 curve,Color color,float scale){
   single.Clear();single.Add(curve);Draw(draw,single,color,scale);
  }

  internal void Draw(OverlayRenderSystem.Buffer draw,List<Bezier4x3> curves,Color color,float scale){
   float length=0;
   for(int i=0;i<curves.Count;i++){
    if(i>=arcs.Count)arcs.Add(new Geometry.Arc(curves[i]));
    else if(!arcs[i].Curve.Equals(curves[i]))arcs[i]=new Geometry.Arc(curves[i]);
    length+=arcs[i].Length;
   }
   if(length<.01f)return;
   float diameter=math.clamp(scale*3f,.18f,.55f);
   int count=ParallelHoverGeometry.DotCount(length,math.max(.85f,diameter*3.2f));
   float spacing=length/count;
   float dash=math.min(spacing*.60f,diameter*3f);
   float phase=ParallelHoverGeometry.DotDistance(0,count,length,Time.unscaledTime);
   // Keep the pattern continuous across pieces. Clip each mark to its own
   // curve so disconnected members never get a line across the gap.
   float start=0;
   for(int piece=0;piece<curves.Count;piece++){
    var arc=arcs[piece];
    float end=start+arc.Length;
    if(length<=diameter){
     if(arc.Length>.001f)draw.DrawCurve(color,RenderReusePolicy.Raise(arc.Curve,.015f),diameter,new float2(0));
    }else{
     int first=(int)math.floor((start-phase)/spacing);
     for(int i=first;i<=count;i++){
      float head=phase+i*spacing;
      if(head>=end)break;
      float lo=math.max(0,head-start),hi=math.min(arc.Length,head+dash-start);
      if(hi-lo>.001f)draw.DrawCurve(color,RenderReusePolicy.Raise(arc.Slice(lo,hi),.015f),diameter,new float2(0));
     }
    }
    start=end;
   }
  }
 }
}
