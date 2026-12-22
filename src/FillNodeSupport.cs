using Game.Net;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 // Automatic boundaries are snapshots. When an arm is demolished the node
 // can survive, so a live owner alone is insufficient. Keep choices for undo.
 bool SupportedNodeFill(FillRegion region){
  var first=region.Edges[0];
  if((!first.KeepClear&&!first.Shoulder)||!LineNode(first.Owner))return true;
  int roads=0;bool located=false,matched=false;
  foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(first.Owner,true)){
   var road=link.m_Edge;
   if(!IsRoad(road))continue;
   roads++;
   if(!first.Shoulder||matched||!EntityManager.HasComponent<EdgeGeometry>(road))continue;
   var edge=EntityManager.GetComponentData<Edge>(road);
   var g=EntityManager.GetComponentData<EdgeGeometry>(road);
   bool start=edge.m_Start==first.Owner;
   var a=start?g.m_Start.m_Left.a:g.m_End.m_Left.d;
   var b=start?g.m_Start.m_Right.a:g.m_End.m_Right.d;
   var span=b.xz-a.xz;float len=math.lengthsq(span);
   if(len<.25f)continue;
   located=true;
   // The first cap of a node shoulder is at the road mouth.
   var p=(region.Sides[0].a+region.Sides[region.Sides.Count-1].a)*.5f;
   var near=math.lerp(a,b,math.saturate(math.dot(p.xz-a.xz,span)/len));
   matched=math.distancesq(p.xz,near.xz)<1f&&math.abs(near.y-p.y)<1.5f;
  }
  return first.KeepClear?roads>=3&&roads<=6:roads>=2&&(!located||matched);
 }
}}
