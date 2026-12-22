using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Net;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 internal bool FillShoulderMode;
 internal void SetFillShoulder(bool value){
  if(FillInputLocked||FillEditing)return;
  SetFillManual(false);FillShoulderMode=value;
  if(value){LineFillMode=2;LineFillAngle=0;LineFillMirror=false;LineFillHint="";}
 }
 readonly List<FillRegion> shoulderPreview=new List<FillRegion>();
 void FindShoulders(Entity road){
  shoulderPreview.Clear();
  if(!LineRoad(road)||InvisibleStyleEdge(road)||!EntityManager.HasComponent<EdgeGeometry>(road))return;
  var g=EntityManager.GetComponentData<EdgeGeometry>(road);
  foreach(var r in PavingRegions(road)){
   if(r.Kind!=2||!r.Automatic||r.Min<0&&r.Max>0)continue;
   var name=PieceName(r.Piece.m_Piece);
   if(name.IndexOf("Shoulder",System.StringComparison.OrdinalIgnoreCase)<0)continue;
   bool right=r.Min>=0;
   float min=math.max(r.PaintMin,-r.RoadWidth*.5f),max=math.min(r.PaintMax,r.RoadWidth*.5f);
   if(max-min<.35f)continue;
   float inner=right?min:max,outer=right?max-.08f:min+.08f;
   var halves=new List<(Bezier4x3,Bezier4x3)>();
   void Add(Segment s){
    Bezier4x3 At(float x)=>Between(s.m_Left,s.m_Right,.5f+x/r.RoadWidth,r.Height);
    halves.Add((At(inner),At(outer)));
   }
   Add(g.m_Start);Add(g.m_End);
   shoulderPreview.AddRange(ShoulderStrips(road,halves,toolRevision));
  }
  PrepareFillPicking(shoulderPreview);
 }
}}
