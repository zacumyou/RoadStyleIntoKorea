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
   int piece=0;float start=0,time=Time.unscaledTime;
   for(int i=0;i<count;i++){
    float distance=ParallelHoverGeometry.DotDistance(i,count,length,time);
    while(piece+1<curves.Count&&distance>=start+arcs[piece].Length){start+=arcs[piece++].Length;}
    draw.DrawCircle(color,arcs[piece].At(distance-start)+new float3(0,.015f,0),diameter);
   }
  }
 }
}
