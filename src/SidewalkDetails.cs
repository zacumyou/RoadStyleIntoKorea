using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public partial class StyleSystem {
  internal bool MenuSearchFocused;
  bool DetailRegionAllowed(Entity road,PavingRegion region){
   if(region==null)return false;if(region.Kind==1)return true;
   if(region.Kind!=2||!EntityManager.HasBuffer<PavingChoice>(road))return false;
   var choices=new List<PavingChoice>();foreach(var choice in EntityManager.GetBuffer<PavingChoice>(road,true))choices.Add(choice);
   return PavingSelection(road,region,choices)>0;
  }
  float DetailSurfaceHeight(Entity road,PavingRegion region)=>CurbHeight(region)+(region.Kind==2&&CurbSelected(road,region)?NativeCurbGeometry.Rise:0);
  static string SidewalkDetailAsset(int kind)=>kind==9?"CSKRTactileLinear30cmNetLane":"CSKRCycleRedW1p5mNetLane";
  static float SidewalkDetailWidth(int kind)=>DetailPlacementPolicy.Width(kind);
  bool ResolveDetailOffset(Entity road,PavingRegion region,ManualDecalChoice choice,out float offset){
   offset=choice.Offset;if(!DetailRegionAllowed(road,region))return false;
   var p=region.Piece;
   return PavingPolicy.DetailOffset(PavingPolicy.Bay(PieceName(p.m_Piece)),p.m_Offset.x-p.m_Size.x*.5f,p.m_Offset.x+p.m_Size.x*.5f,
    region.PaintMin,region.PaintMax,SidewalkDetailWidth(choice.Kind)*.5f,choice.Offset,out offset);
  }
  PavingRegion detailHeightRegion;float detailHeight;
  List<Bezier4x3> SidewalkDetailCurves(Entity road,PavingRegion region,float offset){
   if(detailHeightRegion!=region){detailHeightRegion=region;detailHeight=DetailSurfaceHeight(road,region)+.015f;}
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);float t=.5f+offset/region.RoadWidth;
   int side=SideRoadRegionSide(new Geometry.Arc(CurveOf(road)),region);
   var result=new List<Bezier4x3>();
   foreach(var section in new[]{shape.m_Start,shape.m_End}){
    var curve=Between(section.m_Left,section.m_Right,t,detailHeight);
    var arc=new Geometry.Arc(curve);float start=0;
    foreach(var gap in SideRoadIntervals(road,curve,side)){
     if(gap.x-start>.025f)result.Add(arc.Slice(start,gap.x));start=math.max(start,gap.y);
    }
    if(arc.Length-start>.025f)result.Add(arc.Slice(start,arc.Length));
   }
   return result;
  }
  internal sealed class DetailStroke {
   internal readonly HashSet<Entity> Seen=new HashSet<Entity>();
   internal Entity Last;internal float Side,Inset,Offset;internal int Kind;internal bool Snapped;
   internal void Clear(){Last=Entity.Null;Seen.Clear();}
  }
  bool FollowDetail(DetailStroke stroke,Entity road,PavingRegion region,float half,ref float offset){
   if(stroke.Seen.Count>=256||stroke.Seen.Contains(road)||!IsRoad(stroke.Last))return false;
   var a=EntityManager.GetComponentData<Edge>(stroke.Last);var b=EntityManager.GetComponentData<Edge>(road);
   bool start=a.m_Start==b.m_Start||a.m_End==b.m_Start;
   bool end=a.m_Start==b.m_End||a.m_End==b.m_End;
   if(start==end)return false;
   bool reverse=a.m_Start==b.m_Start||a.m_End==b.m_End;
   if(!DetailPlacementPolicy.Continue(reverse,stroke.Side,stroke.Inset,region.PaintMin,region.PaintMax,half,out float next))return false;
   offset=next;return true;
  }
  internal bool SidewalkDetailTool(Entity road,float3 hit,int kind,Game.Rendering.OverlayRenderSystem.Buffer draw,bool apply,bool reset,DetailStroke stroke=null){
   SignHover="detail.position";if(!S.Enabled)return false;var region=PickPaving(road,hit);if(!DetailRegionAllowed(road,region))return false;
   float width=SidewalkDetailWidth(kind),half=width*.5f;
   bool fits=region.PaintMax-region.PaintMin>=half*2-.0001f;
   float t=region.FirstArc.Nearest(hit);var arc=region.FirstArc;bool second=false;
   float other=region.SecondArc.Nearest(hit);if(math.distancesq(Geometry.Position(region.Second,other),hit)<math.distancesq(Geometry.Position(region.First,t),hit)){arc=region.SecondArc;t=other;second=true;}
   var shape=EntityManager.GetComponentData<EdgeGeometry>(road);var section=second?shape.m_End:shape.m_Start;
   var left=Geometry.Position(section.m_Left,t);var right=Geometry.Position(section.m_Right,t);
   float offset=ManualPlacementPolicy.SidewalkOffset(hit,left,right,region.RoadWidth);
   offset=fits?math.clamp(offset,region.PaintMin+half,region.PaintMax-half):(region.PaintMin+region.PaintMax)*.5f;
   bool dragging=stroke!=null&&!apply&&!reset&&stroke.Last!=Entity.Null&&stroke.Kind==kind;
   bool follow=dragging&&fits&&FollowDetail(stroke,road,region,half,ref offset);
   bool same=dragging&&stroke.Last==road&&stroke.Offset>=region.PaintMin&&stroke.Offset<=region.PaintMax;
   if(same)offset=stroke.Offset;
   bool beside=fits&&!same&&SnapBesideDetail(road,region,kind,ref offset);
   bool snapped=same?stroke.Snapped:beside||follow||fits&&SnapSidewalkDetail(road,region,kind,ref offset);
   if(snapped)SignHover="detail.snapped";
   var prefab=assets.Get(SidewalkDetailAsset(kind));bool ready=Live(prefab)&&EntityManager.HasComponent<NetLaneGeometryData>(prefab);
   var tint=DetailPlacementPolicy.Tint(fits&&ready,snapped);
   var color=new UnityEngine.Color(tint.x,tint.y,tint.z,tint.w);
   foreach(var curve in SidewalkDetailCurves(road,region,offset))draw.DrawCurve(color,curve,width);
   if(!reset&&(!fits||!ready)){SignHover=!fits?"detail.narrow":"detail.missing";Status=!fits?"보도 폭 부족 / Sidewalk too narrow":"에셋 없음 / Missing: "+SidewalkDetailAsset(kind);return true;}
   
   var choice=new ManualDecalChoice{Kind=kind,T=.5f,Offset=offset,Width=width};
   PreviewDetailJoins(road,region,choice,draw,color);
   if(!apply&&!reset&&!follow)return true;
   if(stroke!=null&&!reset){
    stroke.Seen.Add(road);stroke.Last=road;stroke.Kind=kind;stroke.Offset=offset;stroke.Snapped=snapped;
    stroke.Side=math.sign(region.PaintMin+region.PaintMax);
    if(!follow)stroke.Inset=stroke.Side>0?region.PaintMax-offset:offset-region.PaintMin;
   }
   localStyleCommands.Enqueue(()=>{
    if(!IsRoad(road))return;
    if(!EntityManager.HasBuffer<ManualDecalChoice>(road)){if(reset)return;EntityManager.AddBuffer<ManualDecalChoice>(road);}
    var choices=EntityManager.GetBuffer<ManualDecalChoice>(road);
    for(int i=choices.Length-1;i>=0;i--)if(DetailReplaced(choices[i],region,kind))choices.RemoveAt(i);
    if(!reset)choices.Add(choice);manualDirty.Add(road);InvalidateToolPreview();ObserveOwnerShape(road);
   });targetedActive=true;return true;
  }
  void PaintSidewalkDetail(Entity road,Record record,ManualDecalChoice choice){using(TestTrace.Measure("SidewalkDetails.PaintSidewalkDetail")){{
   var prefab=assets.Get(SidewalkDetailAsset(choice.Kind));if(!Live(prefab)||!EntityManager.HasComponent<NetLaneGeometryData>(prefab))return;
   foreach(var region in PavingRegions(road))if(ResolveDetailOffset(road,region,choice,out float offset)){
    foreach(var curve in SidewalkDetailCurves(road,region,offset)){PaintLane(road,record,prefab,curve);PaintSidewalkDetailSurface(road,record,choice.Kind,curve);}break;
   }
  }}}
 }
}
