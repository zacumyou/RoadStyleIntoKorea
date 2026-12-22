using System.Collections.Generic;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
using Colossal.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal bool FillKeepMode;
 internal void SetFillKeep(){
  if(FillEditing||FillInputLocked)return;
  SetFillManual(false);FillKeepMode=true;LineFillHint="";
 }
 readonly List<FillRegion> keepPreview=new List<FillRegion>();
 void FindKeepClear(List<FillEdge> edges){
  keepPreview.Clear();
  foreach(var node in fillOwners){
   if(!SafeNode(node)||RoundaboutNode(node)||edges.Exists(e=>e.Owner==node&&e.KeepClear&&e.Fill!=0))continue;
   // Pedestrian paths may share a road node but do not form an approach.
   var links=new List<Entity>();
   foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))
    if(IsRoad(link.m_Edge))links.Add(link.m_Edge);
   if(links.Count<3||links.Count>6)continue;
   var ribbons=EdgeRoadRibbons(node);
   if(ribbons.Count!=links.Count*2)continue;
   var origin=EntityManager.GetComponentData<Node>(node).m_Position;
   var arms=new List<(float2 Axis,float Half)>();
   var mouths=new float2[links.Count];
   var drive=links.Count==3?new List<(Bezier4x3,float)>[3]:null;
   var seams=new List<(Bezier4x3,Bezier4x3)>();
   var mask=new JunctionFillGeometry(origin);
   for(int i=0;i<links.Count;i++){
    var road=links[i];
    if(!IsRoad(road)||InvisibleStyleEdge(road))break;
    var left=ribbons[2*i];var right=ribbons[2*i+1];
    if(math.abs(left.Left.a.y-origin.y)>4||math.abs(right.Right.a.y-origin.y)>4)break;
    var span=right.Right.a.xz-left.Left.a.xz;
    var axis=math.normalizesafe(new float2(-span.y,span.x));
    mouths[i]=(left.Left.a.xz+right.Right.a.xz)*.5f-origin.xz;
    if(math.dot(axis,mouths[i])<0)axis=-axis;
    arms.Add((axis,math.length(span)*.5f));
    if(drive!=null){
     drive[i]=new List<(Bezier4x3,float)>();
     foreach(var lane in RoadBoundaryLanes(road))drive[i].Add((CurveOf(lane),Width(lane)));
    }
    seams.Add((left.Right,right.Left));
    mask.Ribbon(left.Left,left.Right);mask.Ribbon(right.Left,right.Right);
   }
   if(arms.Count!=links.Count)continue;
   // At a T the closed inner seams can sit entirely on the side street side of the node.
   mask.AddCore(seams,requireCenter:arms.Count!=3);mask.MergeDeck();
   var walks=new List<(Bezier4x3,float)>();
   foreach(var lane in Lanes(node)){
    if(!EntityManager.HasComponent<PedestrianLane>(lane))continue;
    var path=CurveOf(lane);
    if(math.abs(Geometry.Position(path,.5f).y-origin.y)<3)walks.Add((path,Width(lane)));
   }
   foreach(var lane in NearbyCrossings(node)){
    var path=CrosswalkCurve(lane);
    if(math.abs(Geometry.Position(path,.5f).y-origin.y)<3)walks.Add((path,CrossingWidth(lane)));
   }
   var poly=PolygonFillGeometry.KeepOutline(arms,mask.FitsDeck,mouths,drive,origin.xz,walks);
   if(poly==null){TestTrace.Event("KEEP_CLEAR_SKIP",$"node={node} roads={arms.Count} no safe outline");continue;}
   keepPreview.Add(KeepRegion(node,origin,poly,toolRevision));
  }
  PrepareFillPicking(keepPreview);
 }
}}
