using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 sealed class ShoulderStroke {
  internal readonly List<FillRegion> Parts=new List<FillRegion>();
  internal void Clear()=>Parts.Clear();
  // Inner and outer endpoints must both meet, on the same level.
  static (float3 inside,float3 outside,float2 inward) End(FillRegion r,int end){
   int n=r.Sides.Count/2-1;
   var c=r.Sides[end*(n-1)];
   return end==0?(c.a,r.Sides[2*n].d,math.normalizesafe((Geometry.Position(c,.1f)-c.a).xz)):
    (c.d,r.Sides[n+1].a,math.normalizesafe((Geometry.Position(c,.9f)-c.d).xz));
  }
  static bool Same(FillRegion a,FillRegion b){
   if(a.Edges[0].Owner!=b.Edges[0].Owner)return false;
   var x=End(a,0);var y=End(b,0);
   return math.distancesq(x.inside,y.inside)<.0025f&&math.distancesq(x.outside,y.outside)<.0025f&&
    math.distancesq(End(a,1).inside,End(b,1).inside)<.0025f;
  }
  internal static bool Meets(FillRegion a,int i,FillRegion b,int j){
   var x=End(a,i);var y=End(b,j);
   return math.distancesq(x.inside,y.inside)<.49f&&math.distancesq(x.outside,y.outside)<.49f&&
    math.dot(x.inward,y.inward)<-.35f&&math.dot((x.outside-x.inside).xz,(y.outside-y.inside).xz)>0;
  }
  internal bool Visit(FillRegion goal,List<FillRegion> saved,List<FillRegion> nearby,Func<Entity,Entity,bool> adjacent){
   if(goal?.ShoulderRails==null)return false;
   if(Parts.Count==0){Parts.Add(goal);return true;}
   var last=Parts[Parts.Count-1];
   if(Same(last,goal)||Parts.Count>=128||Parts.Exists(p=>Same(p,goal)))return false;
   bool CanMeet(FillRegion a,int i,FillRegion b,int j)=>Meets(a,i,b,j)&&adjacent(a.Edges[0].Owner,b.Edges[0].Owner);
   for(int i=0;i<2;i++)for(int j=0;j<2;j++)if(CanMeet(last,i,goal,j)){Parts.Add(goal);return true;}
   // A fast pointer may skip either or both halves of a junction.
   // Only bridge a unique continuation, never flood neighbouring branches.
   for(int side=0;side<2;side++){
    var from=last;int exit=side;
    FillRegion first=null;
    for(int depth=0;depth<2&&Parts.Count+depth+2<=128;depth++){
     FillRegion next=null;int entry=-1;
     bool Scan(List<FillRegion> candidates){
      foreach(var r in candidates){
       if(r.ShoulderRails==null)continue;
       for(int j=0;j<2;j++){
        if(!CanMeet(from,exit,r,j)||Same(r,goal)||Same(r,last)||Same(r,from))continue;
        if(next!=null){if(!Same(next,r))return false;continue;}
        next=r;entry=j;
       }
      }
      return true;
     }
     if(!Scan(saved)||!Scan(nearby)||next==null||Parts.Exists(p=>Same(p,next)))break;
     if(first==null)first=next;
     from=next;exit=1-entry;
     if(CanMeet(from,exit,goal,0)||CanMeet(from,exit,goal,1)){
      Parts.Add(first);if(depth>0)Parts.Add(next);Parts.Add(goal);return true;
     }
    }
   }
   return false;
  }
 }
}}
