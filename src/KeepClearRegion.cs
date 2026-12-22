using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 static FillRegion KeepRegion(Entity node,float3 origin,List<float2> poly,int revision){
  var result=new FillRegion{Boundary=poly,Origin=origin,JunctionRevision=revision};
  float3 Point(float2 p)=>origin+new float3(p.x,0,p.y);
  for(int i=0;i<poly.Count;i++){
   var c=Geometry.Line(Point(poly[i]),Point(poly[(i+1)%poly.Count]));
   result.Sides.Add(c);
   result.Edges.Add(new FillEdge{Owner=node,Index=-1,Style=1,ManualBoundary=true,KeepClear=true,Spacing=1.5f,Curve=c});
  }
  return result;
 }
}}