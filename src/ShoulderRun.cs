using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Each group keeps independent edit/delete semantics. Only its texture coordinates are shared.
 sealed class ShoulderRun {
  internal readonly Dictionary<long,double> Start=new Dictionary<long,double>();
  internal readonly HashSet<Entity> Owners=new HashSet<Entity>();
  internal double Scale=1;
  internal static ShoulderRun Build(FillRegion seed,Func<FillRegion,IEnumerable<FillRegion>> neighbors,float spacing,bool mirror,float angle){
   var run=new ShoulderRun();
   long Id(FillRegion r)=>r.Edges[0].Fill;
   int End(FillRegion r,bool forward)=>ReverseShoulder(r)==forward?0:1;
   FillRegion Next(FillRegion r,bool forward){
    FillRegion found=null;
    foreach(var other in neighbors(r)){
     if(Id(other)==Id(r)||!ShoulderStroke.Meets(r,End(r,forward),other,End(other,!forward)))continue;
     if(found!=null&&Id(other)!=Id(found))return null;
     found=other;
    }
    return found;
   }
   FillRegion Unique(FillRegion r,bool forward){
    var b=Next(r,forward);
    if(b==null)return null;
    var a=Next(b,!forward);
    return a!=null&&Id(a)==Id(r)?b:null;
   }
   var first=seed;var least=seed;bool closed=false;
   var seen=new HashSet<long>{Id(seed)};
   while(true){
    var prev=Unique(first,false);
    if(prev==null)break;
    if(!seen.Add(Id(prev))){first=least;closed=true;break;}
    first=prev;if(Id(first)<Id(least))least=first;
   }
   double length=0;
   for(var r=first;r!=null&&!run.Start.ContainsKey(Id(r));r=Unique(r,true)){
    run.Start.Add(Id(r),length);run.Owners.Add(r.Edges[0].Owner);length+=ShoulderStations(r);
   }
   if(closed&&length>0){
    double cycles=length*Math.Abs(PolygonFillGeometry.HatchDirection(mirror,angle).y)/spacing;
    if(cycles>=1)run.Scale=Math.Round(cycles)/cycles;
   }
   return run;
  }
 }
}}
