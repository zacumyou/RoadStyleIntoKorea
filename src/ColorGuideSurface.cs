using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea { public partial class StyleSystem {
 HashSet<Entity> ColorGuideOwners(Entity owner,DrawnLineChoice[] choices){
  var min=new float3(float.MaxValue);var max=new float3(float.MinValue);bool any=false;
  foreach(var choice in choices)if(DrawnLinePolicy.IsColor(choice.Style)){
   var c=LineTransform(owner,choice.Local,false);min=math.min(min,math.min(math.min(c.a,c.b),math.min(c.c,c.d)));max=math.max(max,math.max(math.max(c.a,c.b),math.max(c.c,c.d)));any=true;
  }
  if(!any)return new HashSet<Entity>{owner};min-=new float3(2,8,2);max+=new float3(2,8,2);
  var result=new HashSet<Entity>();var queue=new WorkQueue<Entity>();var seen=new HashSet<Entity>();queue.Enqueue(owner);
  // Follow actual connectivity within the authored curves' bounds, never scan
  // the city or sample unrelated overhead roads. Built once per owner rebuild.
  while(queue.Count>0&&seen.Count<128){
   var current=queue.Dequeue();if(!seen.Add(current))continue;
   if(IsRoad(current)){
    var c=CurveOf(current);var lo=math.min(math.min(c.a,c.b),math.min(c.c,c.d));var hi=math.max(math.max(c.a,c.b),math.max(c.c,c.d));
    if(math.any(hi<min)||math.any(lo>max))continue;
    result.Add(current);var e=EntityManager.GetComponentData<Edge>(current);queue.Enqueue(e.m_Start);queue.Enqueue(e.m_End);
   }else if(SafeNode(current)&&EntityManager.HasBuffer<ConnectedEdge>(current)){
    result.Add(current);foreach(var e in EntityManager.GetBuffer<ConnectedEdge>(current,true))if(IsRoad(e.m_Edge)&&!seen.Contains(e.m_Edge))queue.Enqueue(e.m_Edge);
   }
  }
  return result;
 }
 SidewalkFootprint ColorGuideRoadSurface(HashSet<Entity> owners){using(TestTrace.Measure("ColorGuideSurface.ColorGuideRoadSurface")){
  var result=new SidewalkFootprint();foreach(var road in owners)if(IsRoad(road))RedRoadSurface(road,result);return result;
 }}
}}
