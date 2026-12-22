using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Common;
using Game.Net;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
namespace RoadStyleIntoKorea {public partial class StyleSystem {
 struct LinePoint {internal float3 Position,Tangent;internal Entity Lane,PointOwner;internal float T,RedCapWidth;internal bool Free;}
 sealed class LineHit {internal Entity Owner;internal int Index;internal long Group;internal float Width;internal Bezier4x3 Curve;internal Geometry.Arc Arc;}
 readonly List<Geometry.Arc> freePointLanes=new List<Geometry.Arc>();
 readonly List<LineHit> lineHits=new List<LineHit>();
 readonly List<LinePoint> linePoints=new List<LinePoint>();
 readonly List<Entity> lineOwners=new List<Entity>();
 Entity lineContext,lineStartOwner,lineDragOwner;int lineRevision=-1,lineDragIndex=-1;
 LinePoint lineStart;bool lineStarted,lineMutationPending;Bezier4x3 lineDragOriginal,lineDragPreview;
 internal bool ColorGuideMode;internal int ColorGuideBrush;internal int SelectedLineStyle=>ColorGuideMode?DrawnLinePolicy.ColorStart+DrawnLinePolicy.ColorOrder[ColorGuideBrush]:DrawnLinePolicy.LineStyle(LineBrush);internal void CycleColorGuideBrush(){ColorGuideBrush=(ColorGuideBrush+1)%DrawnLinePolicy.ColorCount;}
 internal string LineAssetStatus=>assets.Get(DrawnLinePolicy.Assets[SelectedLineStyle])==Entity.Null?"line.missing":"";
 internal int LineBrush;internal void CycleLineBrush(){LineBrush=(LineBrush+1)%DrawnLinePolicy.LineCount;}
 internal void CancelLineDrag(){lineDragIndex=-1;strokeDrag=null;}
 internal void EndLineEdit(){CancelShoulderStroke();hoverFork=null;lineEditSession++;CancelLineDrag();CancelFillEdit();LineFillHint="";fillPreview.Clear();fillRevision=-1;redPavingMode=false;RedPavingHint="";routeRevision=-1;lineRoute.Clear();lineMutationPending=false;lineStarted=false;lineDragIndex=-1;lineContext=Entity.Null;freePointLanes.Clear();linePoints.Clear();lineOwners.Clear();lineHits.Clear();}
 bool LineOwner(Entity e)=>Live(e)&&(GuideRoad(e)||GuideNode(e));
 internal Entity LineTarget(Entity hit,Entity owner,bool colorGuide=false){
  bool Allowed(Entity e)=>colorGuide?LineOwner(e):Live(e)&&(IsRoad(e)||SafeNode(e));
  if(Allowed(hit))return hit;
  if(Live(hit)&&EntityManager.HasComponent<Owner>(hit)){var parent=EntityManager.GetComponentData<Owner>(hit).m_Owner;if(Allowed(parent))return parent;}
  return Allowed(owner)?owner:Entity.Null;
 }
 // Control points are relative to their owning road frame, including road width.
 // Node-owned curves translate with the junction. No references to transient lanes.
 void LineFrame(Entity owner,out float3 origin,out float3 forward,out float length,out float width){
  width=1;length=1;forward=new float3(0,0,1);
  if(EntityManager.HasComponent<Edge>(owner)){
   var c=CurveOf(owner);origin=c.a;forward=math.normalizesafe(new float3(c.d.x-c.a.x,0,c.d.z-c.a.z),forward);length=math.max(1,math.distance(c.a.xz,c.d.xz));
   width=StrokeWidth(owner);
  }else origin=EntityManager.GetComponentData<Node>(owner).m_Position;
 }
 float StrokeWidth(Entity owner){
  float width=1;
  if(EntityManager.HasComponent<Composition>(owner)){var cp=EntityManager.GetComponentData<Composition>(owner).m_Edge;if(EntityManager.HasComponent<Game.Prefabs.NetCompositionData>(cp))width=math.max(1,EntityManager.GetComponentData<Game.Prefabs.NetCompositionData>(cp).m_Width);}
  return width;
 }
 Bezier4x3 LineTransform(Entity owner,Bezier4x3 c,bool encode){
  LineFrame(owner,out var o,out var f,out float length,out float width);var left=Geometry.Left(f);
  System.Func<float3,float3> transform=encode?(System.Func<float3,float3>)(p=>{var d=p-o;return new float3(math.dot(d,f)/length,d.y,math.dot(d,left)/width);}):p=>o+f*(p.x*length)+new float3(0,p.y,0)+left*(p.z*width);
  return new Bezier4x3(transform(c.a),transform(c.b),transform(c.c),transform(c.d));
 }
 void AddLinePoint(float3 p,float3 tangent,Entity pointOwner=default){if(linePoints.Count>=256||!math.all(math.isfinite(p)))return;foreach(var old in linePoints)if(math.distancesq(old.Position,p)<.04f)return;linePoints.Add(new LinePoint{Position=p,Tangent=tangent,PointOwner=pointOwner});}
 void LineCurvePoints(Bezier4x3 c,Entity owner=default){AddLinePoint(c.a,Geometry.Tangent(c,0),owner);AddLinePoint(c.d,Geometry.Tangent(c,1),owner);}
 void CollectLineOwners(Entity target,List<Entity> owners,bool editing){
  owners.Add(target);
  if(editing&&lineStarted&&LineOwner(lineStartOwner)&&lineStartOwner!=target)owners.Add(lineStartOwner);
  if(LineRoad(target)){var edge=EntityManager.GetComponentData<Edge>(target);owners.Add(edge.m_Start);owners.Add(edge.m_End);}
  else foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(target,true))if(LineRoad(connection.m_Edge))owners.Add(connection.m_Edge);
  foreach(var node in new List<Entity>(owners))if(LineNode(node))foreach(var connection in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(owners.Count<24&&LineRoad(connection.m_Edge)&&!owners.Contains(connection.m_Edge))owners.Add(connection.m_Edge);
  for(int i=0;i<owners.Count&&owners.Count<24;i++)if(LineRoad(owners[i])){
   var road=owners[i];var edge=EntityManager.GetComponentData<Edge>(road);
   foreach(var node in new[]{edge.m_Start,edge.m_End})if(LineNode(node)){
    int count=0;Entity next=Entity.Null;foreach(var link in EntityManager.GetBuffer<ConnectedEdge>(node,true))if(LineRoad(link.m_Edge)){count++;if(link.m_Edge!=road)next=link.m_Edge;}
    if(count==2&&next!=Entity.Null&&(editing&&ColorGuideMode||Prefab(next)==Prefab(road))&&owners.Count<24&&!owners.Contains(next))owners.Add(next);
   }
  }
  if(editing&&redPavingMode){
   Entity seed=lineStarted?lineStartOwner:target;
   if(IsRoad(seed))for(int i=0;i<owners.Count&&owners.Count<48;i++)if(IsRoad(owners[i])&&Prefab(owners[i])==Prefab(seed)){
    var e=EntityManager.GetComponentData<Edge>(owners[i]);
    foreach(var node in new[]{e.m_Start,e.m_End})if(LineNode(node))foreach(var c in EntityManager.GetBuffer<ConnectedEdge>(node,true))
     if(owners.Count<48&&IsRoad(c.m_Edge)&&Prefab(c.m_Edge)==Prefab(seed)&&!owners.Contains(c.m_Edge))owners.Add(c.m_Edge);
   }
  }
  if(editing&&ColorGuideMode)foreach(var road in new List<Entity>(owners))if(LineRoad(road)){var e=EntityManager.GetComponentData<Edge>(road);foreach(var node in new[]{e.m_Start,e.m_End})if(LineNode(node)&&!owners.Contains(node))owners.Add(node);}
 }
 void CacheLinePoints(Entity target){using(TestTrace.Measure("DrawnLines.CacheLinePoints")){
  if(lineContext==target&&lineRevision==toolRevision)return;
  lineContext=target;lineRevision=toolRevision;lineOwners.Clear();freePointLanes.Clear();linePoints.Clear();lineHits.Clear();penLanes.Clear();penDots.Clear();
  CollectLineOwners(target,lineOwners,true);
  // Actual paint endpoints must precede estimated car-lane boundaries: the
  // proximity deduplication keeps the first point, including its owning road.
  if(!ColorGuideMode)foreach(var owner in lineOwners){
   if(!LineRoad(owner)&&!LineNode(owner))continue;
   if(records.TryGetValue(owner,out var painted))foreach(var lane in painted.Paint){
    if(!Live(lane)||!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane))continue;
    var name=assets.Name(Prefab(lane));
    if(name.Contains("Center")||name.Contains("Edge")||MarkingPolicy.IsLaneDivider(name))LineCurvePoints(CurveOf(lane),owner);
   }
   foreach(var lane in Lanes(owner)){
    if(!Live(lane)||!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<GeneratedPaint>(lane)||EntityManager.HasComponent<Game.Tools.Hidden>(lane))continue;
    var name=assets.Name(Prefab(lane));
    if(UTurnPolicy.CenterLine(name)||MarkingPolicy.IsLaneDivider(name)||name.IndexOf("Edge Line",System.StringComparison.OrdinalIgnoreCase)>=0)LineCurvePoints(CurveOf(lane),owner);
   }
   if(EntityManager.HasBuffer<DrawnLineChoice>(owner))foreach(var choice in EntityManager.GetBuffer<DrawnLineChoice>(owner,true))
    if(DrawnLinePolicy.IsLine(choice.Style))LineCurvePoints(LineTransform(owner,choice.Local,false),owner);
  }
  foreach(var owner in lineOwners){
   if(!LineOwner(owner))continue;
   if(!ColorGuideMode&&records.TryGetValue(owner,out var record))foreach(var e in record.Paint){
    if(!Live(e)||!EntityManager.HasComponent<Curve>(e)||EntityManager.HasComponent<Game.Tools.Hidden>(e))continue;
    if(!LineRoad(owner))continue;var name=assets.Name(Prefab(e));if(name.Contains("Edge")||name.Contains("Center")||name.Contains("Line")||name.Contains("Divider"))LineCurvePoints(CurveOf(e));
   }
   foreach(var lane in Lanes(owner)){
    if(!EntityManager.HasComponent<Curve>(lane)||EntityManager.HasComponent<MasterLane>(lane))continue;
    bool car=EntityManager.HasComponent<CarLane>(lane);
    if(car&&!ColorGuideMode&&owner==target)freePointLanes.Add(new Geometry.Arc(CurveOf(lane)));
    if(car&&(ColorGuideMode||LineRoad(owner))){
     var c=CurveOf(lane);float half=Width(lane)*.5f;
     if(ColorGuideMode){LineCurvePoints(c);if(redPavingMode||!PenJunction(owner)||RestrictedGuideOwner(owner))CachePenLane(owner,lane);else {CachePenDot(owner,c.a,Geometry.Tangent(c,0));CachePenDot(owner,c.d,Geometry.Tangent(c,1));}}else {LineCurvePoints(Geometry.Offset(c,half));LineCurvePoints(Geometry.Offset(c,-half));}
    }else if(!ColorGuideMode&&LineRoad(owner)&&!EntityManager.HasComponent<GeneratedPaint>(lane)&&!EntityManager.HasComponent<Game.Tools.Hidden>(lane)&&MarkingPolicy.IsLaneDivider(assets.Name(Prefab(lane))))LineCurvePoints(CurveOf(lane));
   }
   if(EntityManager.HasBuffer<DrawnLineChoice>(owner)){
    var choices=EntityManager.GetBuffer<DrawnLineChoice>(owner,true);
    for(int i=0;i<choices.Length;i++)if(choices[i].Style>=0&&!DrawnLinePolicy.IsFillBoundary(choices[i].Style)&&(redPavingMode?RedPavingPolicy.IsRed(choices[i].Style):!RedPavingPolicy.IsRed(choices[i].Style)&&DrawnLinePolicy.IsColor(choices[i].Style)==ColorGuideMode)){var c=LineTransform(owner,choices[i].Local,false);LineCurvePoints(c);lineHits.Add(new LineHit{Owner=owner,Index=i,Group=choices[i].Group,Width=choices[i].Width,Curve=c,Arc=new Geometry.Arc(c)});}
   }
  }
 }}
 internal void DrawLineTool(Entity target,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer,bool press,bool held,bool release,bool reset,bool colorGuide=false,bool straight=false){using(TestTrace.Measure("DrawnLines.DrawLineTool")){
  if(ColorGuideMode!=colorGuide){EndLineEdit();ColorGuideMode=colorGuide;}
  if(!S.Enabled||!CachedAssetsReady()){CancelLineDrag();return;}
  if(strokeDrag!=null){UpdateStrokeDrag(target,hit,buffer,held,release,reset,straight);return;}
  if(lineDragIndex>=0){
   if(reset||!LineOwner(lineDragOwner)){lineDragIndex=-1;return;}
   lineDragPreview=straight&&!colorGuide?Geometry.Line(lineDragOriginal.a,lineDragOriginal.d):DrawnLinePolicy.Bend(lineDragOriginal,hit);
   buffer.DrawCurve(new Color(.1f,.85f,1,.9f),lineDragPreview,.25f);DrawGuidePoint(buffer,Geometry.Position(lineDragPreview,.5f),Color.white);
   if(release||!held){var o=lineDragOwner;int index=lineDragIndex;var curve=lineDragPreview;lineDragIndex=-1;QueueDrawnLine(o,index,curve,SelectedLineStyle,false,true);}
   return;
  }
  if(!LineOwner(target))return;
  // Keep the actual raycast owner for a free endpoint across a node.
  CacheLinePoints(target);
  LineHit hoveredHit=null,endpointHit=null;LineHandle endpoint=LineHandle.Start;float endpointDistance=1.44f;
  Entity hoveredOwner=Entity.Null;int hovered=-1;float nearest=1.44f;Bezier4x3 hoveredCurve=default;
  foreach(var entry in lineHits){if(!entry.Arc.MayBeNear(hit,1.2f))continue;
   if(!colorGuide&&!lineStarted){
    float start=math.distancesq(entry.Curve.a,hit),end=math.distancesq(entry.Curve.d,hit);
    if(math.min(start,end)<endpointDistance){endpointDistance=math.min(start,end);endpointHit=entry;endpoint=start<=end?LineHandle.Start:LineHandle.End;}
   }
   float d=math.distancesq(Geometry.Position(entry.Curve,entry.Arc.Nearest(hit)),hit);if(d<nearest){nearest=d;hoveredHit=entry;hoveredOwner=entry.Owner;hovered=entry.Index;hoveredCurve=entry.Curve;}}
  if(endpointHit!=null&&!reset&&(hoveredHit==null||endpointDistance<=math.distancesq(Geometry.Position(hoveredCurve,.5f),hit))){
   var point=endpoint==LineHandle.Start?endpointHit.Curve.a:endpointHit.Curve.d;
   buffer.DrawCurve(new Color(1,.45f,.05f,.95f),endpointHit.Curve,.4f);DrawGuidePoint(buffer,point,Color.white);
   if(press&&StartStrokeDrag(endpointHit,endpoint,target,hit))UpdateStrokeDrag(target,hit,buffer,held,release||!held,false,straight);
   return;
  }
  if(!lineStarted&&hovered>=0){
   buffer.DrawCurve(new Color(1,.45f,.05f,.95f),hoveredCurve,.4f);var mid=Geometry.Position(hoveredCurve,.5f);DrawGuidePoint(buffer,mid,new Color(1,.65f,.1f,1));
   if(reset){QueueDrawnLine(hoveredOwner,hovered,default,0,true,false);return;}
   if(press&&math.distancesq(mid,hit)<2.25f){
    if(!colorGuide){if(StartStrokeDrag(hoveredHit,LineHandle.Middle,target,hit))UpdateStrokeDrag(target,hit,buffer,held,release||!held,false,straight);return;}
    lineDragOwner=hoveredOwner;lineDragIndex=hovered;lineDragOriginal=lineDragPreview=hoveredCurve;return;}
  }
  if(reset){lineStarted=false;return;}
  if(ColorGuideMode){ColorPenTool(target,hit,buffer,press);return;}
  linePoints.RemoveAll(p=>p.Free);
  int picked=-1;float best=1.44f;
  for(int i=0;i<linePoints.Count;i++){var p=linePoints[i];DrawGuidePoint(buffer,p.Position,new Color(.1f,.8f,1,.85f));float distance=math.distancesq(p.Position,hit);if(distance<best){best=distance;picked=i;}}
  if(picked<0&&math.all(math.isfinite(hit))){
   if(!Geometry.TryNearestLaneTangent(freePointLanes,hit,out var tangent))tangent=IsRoad(target)?Geometry.Tangent(CurveOf(target),.5f):new float3(0,0,1);
   picked=linePoints.Count;linePoints.Add(new LinePoint{Position=hit,Tangent=tangent,PointOwner=target,Free=true});
  }
  if(picked>=0)DrawGuidePoint(buffer,linePoints[picked].Position,Color.white);
  if(lineStarted){DrawGuidePoint(buffer,lineStart.Position,Color.white);if(picked>=0&&math.distancesq(lineStart.Position,linePoints[picked].Position)>.25f){var end=linePoints[picked];if(!straight&&!end.Free&&BuildLineRoute(lineStart,end)){foreach(var piece in lineRoute)buffer.DrawCurve(new Color(.1f,.85f,1,.85f),piece.Curve,.25f);}else {var c=straight||end.Free?Geometry.Line(lineStart.Position,end.Position):DrawnLinePolicy.Connect(lineStart.Position,end.Position,lineStart.Tangent,end.Tangent);buffer.DrawCurve(new Color(.1f,.85f,1,.85f),c,.25f);}}}
  if(!press||picked<0)return;
  if(!lineStarted){lineStart=linePoints[picked];lineStartOwner=target;lineStarted=true;return;}
  var last=linePoints[picked];if(math.distancesq(last.Position,lineStart.Position)<.25f)return;
  // Both endpoints came from the road raycast; free drawing must not depend
  // on reconstructed car-lane/sidewalk footprints, which can omit junction asphalt.
  if(!straight&&!last.Free&&BuildLineRoute(lineStart,last))QueueLineRoute(SelectedLineStyle);else QueueDrawnLine(lineStartOwner,-1,straight||last.Free?Geometry.Line(lineStart.Position,last.Position):DrawnLinePolicy.Connect(lineStart.Position,last.Position,lineStart.Tangent,last.Tangent),SelectedLineStyle,false,false);lineStarted=false;
 }}
 void QueueDrawnLine(Entity owner,int index,Bezier4x3 curve,int style,bool remove,bool preserveStyle,bool guardSurface=false){
  if(lineMutationPending)return;lineMutationPending=true;
  localStyleCommands.Enqueue(()=>{try{
   if(!LineOwner(owner))return;DirtyRelatedFills(owner);
   var choices=EntityManager.HasBuffer<DrawnLineChoice>(owner)?EntityManager.GetBuffer<DrawnLineChoice>(owner):EntityManager.AddBuffer<DrawnLineChoice>(owner);
   if(preserveStyle&&index>=0&&index<choices.Length){style=choices[index].Style;guardSurface=choices[index].GuardSurface;}
   if(!remove&&guardSurface&&!SafeFreeLine(owner,curve)){TestTrace.Event("FREE_LINE_REJECTED",$"owner={owner}");return;}
   if(!remove&&(style<0||style>=DrawnLinePolicy.Assets.Length||assets.Get(DrawnLinePolicy.Assets[style])==Entity.Null))return;
   if(index>=0){if(index>=choices.Length)return;if(remove){var group=choices[index].Group;if(group!=0){RemoveDrawnGroup(group);InvalidateToolPreview();lineRevision=-1;targetedActive=true;PlayStyleSound(StyleSound.Remove);return;}choices.RemoveAt(index);RefreshFillOwner(owner);}else choices[index]=new DrawnLineChoice{Style=preserveStyle?choices[index].Style:style,Group=choices[index].Group,FillGroup=choices[index].FillGroup,FillMode=choices[index].FillMode,FillSpacing=choices[index].FillSpacing,FillMirror=choices[index].FillMirror,FillAngle=choices[index].FillAngle,FillWidth=choices[index].FillWidth,FillDecal=choices[index].FillDecal,GuardSurface=guardSurface,Local=LineTransform(owner,curve,true)};}
   else {if(choices.Length>=128)return;var local=LineTransform(owner,curve,true);foreach(var existing in choices)if(existing.Style==style&&(Geometry.SameCurve(existing.Local,local)||Geometry.SameCurve(existing.Local,Geometry.Reverse(local))))return;choices.Add(new DrawnLineChoice{Style=style,GuardSurface=guardSurface,Group=System.BitConverter.ToInt64(System.Guid.NewGuid().ToByteArray(),0),Local=local});}
   manualDirty.Add(owner);InvalidateToolPreview();lineRevision=-1;targetedActive=true;PlayStyleSound(remove?StyleSound.Remove:StyleSound.Build);
  }finally{lineMutationPending=false;}});
 }
 void BuildDrawnLines(Entity owner){
  if(!LineOwner(owner)||!EntityManager.HasBuffer<DrawnLineChoice>(owner))return;
  PruneUnsafeFreeLines(owner);
  if(EntityManager.GetBuffer<DrawnLineChoice>(owner,true).Length>0)BeginDrawnWork(owner);
 }
 IEnumerable<int> BuildDrawnLineSteps(Entity owner){
  if(!LineOwner(owner)||!EntityManager.HasBuffer<DrawnLineChoice>(owner))yield break;
  if(!manualRecords.TryGetValue(owner,out var record))manualRecords[owner]=record=new Record();

  var choices=ChoiceBuffer<DrawnLineChoice>(owner);System.Array.Sort(choices,(a,b)=>DrawnLinePolicy.IsColor(a.Style).CompareTo(DrawnLinePolicy.IsColor(b.Style)));
  System.Func<float3,float?> roadHeight=null;

  List<Entity> nearbyCrossings=null;
  var visibleByIndex=new List<Bezier4x3>[choices.Length];
  for(int i=0;i<choices.Length;i++){
   var item=choices[i];if(!DrawnLinePolicy.IsLine(item.Style))continue;
   var authored=LineTransform(owner,item.Local,false);
   if(DrawnLinePolicy.IsPaintedFillEdge(item)){visibleByIndex[i]=new List<Bezier4x3>{authored};continue;}
   if(roadHeight==null){
    var corridor=new List<Bounds3>();
    foreach(var choice in choices)if(DrawnLinePolicy.IsLine(choice.Style)&&!DrawnLinePolicy.IsPaintedFillEdge(choice)){
     var path=LineTransform(owner,choice.Local,false);
     // Short control hulls bound curved/diagonal strokes without scanning the city.
     int n=math.clamp((int)math.ceil((math.distance(path.a,path.b)+math.distance(path.b,path.c)+math.distance(path.c,path.d))/24),1,64);
     for(int j=0;j<n;j++)corridor.Add(MathUtils.Bounds(Geometry.Cut(path,(float)j/n,(float)(j+1)/n)));
    }
    roadHeight=DrawnRoadHeight(owner,false,corridor);
   }
   visibleByIndex[i]=new List<Bezier4x3>();
   foreach(var step in DrawnDeckProfile.Collect(authored,roadHeight,visibleByIndex[i]))yield return step;
  }
  using(var hide=HideDrawnLineOriginals(owner,record,choices,visibleByIndex).GetEnumerator()){
   while(true){
    bool more;using(RuntimeCostTrace.Measure("DrawnHideOriginals"))using(TestTrace.Measure("DrawnLines.HideOriginals"))more=hide.MoveNext();
    if(!more)break;yield return 0;
   }
  }
  yield return 0;
  foreach(var fillStep in BuildPolygonFills(owner,record,choices))yield return fillStep;
  HashSet<Entity> colorOwners=null;List<ColorObstacle> obstacles=null;SidewalkFootprint redSurface=null,colorSurface=null;bool redSurfaceRead=false,colorSurfaceRead=false;List<SidewalkFootprint> detailSurfaces=null;
  for(int choiceIndex=0;choiceIndex<choices.Length;choiceIndex++){var choice=choices[choiceIndex];
   if(RedPavingPolicy.IsRed(choice.Style)){
    if(!redSurfaceRead){using(RuntimeCostTrace.Measure("DrawnRedSurface"))using(TestTrace.Measure("DrawnLines.RedSurface"))redSurface=RedRoadSurface(owner);redSurfaceRead=true;yield return 0;}
    foreach(var step in SafeRedPavingSteps(owner,record,choice,redSurface))yield return step;continue;
   }
   if(choice.Style<0||choice.Style>=DrawnLinePolicy.Assets.Length||DrawnLinePolicy.IsFillBoundary(choice.Style))continue;var asset=assets.Get(DrawnLinePolicy.Assets[choice.Style]);if(asset==Entity.Null)continue;
   var c=LineTransform(owner,choice.Local,false);if(math.distance(c.a,c.d)<.1f)continue;bool color=DrawnLinePolicy.IsColor(choice.Style);
   if(DrawnLinePolicy.IsSidewalkDetail(choice.Style)){
    int first=record.Paint.Count;int kind=choice.Style==29?9:10;
    if(detailSurfaces==null){detailSurfaces=new List<SidewalkFootprint>{BuildEdgeSidewalks(owner,true)};if(records.TryGetValue(owner,out var paving)&&paving.WalkSurface!=null)detailSurfaces.Add(paving.WalkSurface);}
    c=DrawnLinePolicy.FollowSurface(c,p=>DetailHeight(detailSurfaces,p,out float y)?(float?)y:null);
    foreach(var part in nodeSideRoadCuts.ContainsKey(owner)?Geometry.ClearSlices(c,p=>!InsideNodeOpening(owner,p)):new[]{c}){PaintDrawnLane(owner,record,asset,part);PaintSidewalkDetailSurface(owner,record,kind,part,detailSurfaces);}GroupPaintRemoval(record,first,c);yield return 0;continue;
   }
   bool fillEdge=DrawnLinePolicy.IsPaintedFillEdge(choice);
   if(fillEdge&&!redSurfaceRead){
    redSurface=RedRoadSurface(owner);
    redSurfaceRead=true;
    yield return 0;
   }
   float? OrdinaryDeckHeight(float3 point){
    // Only this edge's carriageway is in the footprint, even at stacked roads.
    if(redSurface!=null&&redSurface.TryHeight(point,out float height,float.MaxValue))return height;
    return point.y;
   }
   if(color&&colorOwners==null)colorOwners=ColorGuideOwners(owner,choices);
   if(color&&obstacles==null){using(RuntimeCostTrace.Measure("DrawnObstacles"))using(TestTrace.Measure("DrawnLines.Obstacles"))obstacles=ColorGuideObstacles(colorOwners);yield return 0;}
   if(color&&!colorSurfaceRead){using(RuntimeCostTrace.Measure("DrawnColorSurface"))using(TestTrace.Measure("DrawnLines.ColorSurface"))colorSurface=ColorGuideRoadSurface(colorOwners);colorSurfaceRead=true;yield return 0;}
   // Sample only the owning road deck, never terrain or a road underneath it.
   float? DeckHeight(float3 p){return colorSurface!=null&&colorSurface.TryHeight(p,out float y,8)?(float?)y:null;}
   float period=EntityManager.GetComponentData<Game.Prefabs.NetLaneGeometryData>(asset).m_Size.z;
   IEnumerable<Bezier4x3> curves=color?DrawnLinePolicy.RenderPieces(c,period):visibleByIndex[choiceIndex];
   int removalFirst=record.Paint.Count,sections=0;
   float supported=0,clearLength=0;bool trace=TestTrace.Active&&DrawnLinePolicy.IsLine(choice.Style);
   if(nearbyCrossings==null)nearbyCrossings=NearbyCrossings(owner);
   foreach(var section in curves){var fitted=color&&colorSurface!=null?DrawnLinePolicy.FollowSurface(section,DeckHeight):section;
    if(trace){sections++;supported+=Geometry.Arc.MeasureLength(fitted);}
    foreach(var clear in ClearPaint(fitted,nearbyCrossings,color?.25f:.05f)){
     if(trace)clearLength+=Geometry.Arc.MeasureLength(clear);
     if(color){foreach(var part in Geometry.ClearSlices(clear,p=>ColorGuideClear(p,obstacles))){PaintRoadHeightLane(owner,record,asset,part);yield return 0;}}else foreach(var piece in DrawnLinePolicy.RenderPieces(clear,period)){PaintRoadHeightLane(owner,record,asset,fillEdge?DrawnLinePolicy.FollowSurface(piece,OrdinaryDeckHeight):piece);yield return 0;}}
   }
   if(trace)TestTrace.Event("DRAWN_STROKE",$"owner={owner} group={choice.Group} style={choice.Style} authored={Geometry.Arc.MeasureLength(c):F2}m deck={supported:F2}m afterCrossings={clearLength:F2}m sections={sections} generated={record.Paint.Count-removalFirst} start={c.a} end={c.d}");
   GroupPaintRemoval(record,removalFirst,c);yield return 0;
  }
 }
 // Match native road lanes: without EdgeLane/NodeLane/Elevation, the renderer
 // uses CurveParams.y=1 instead of the road-lane value 0. Explicit elevation
 // retains the authored 3D curve without adding pathfinding or node offsets.
 void PaintDrawnLane(Entity owner,Record record,Entity asset,Bezier4x3 curve){
  float period=EntityManager.GetComponentData<Game.Prefabs.NetLaneGeometryData>(asset).m_Size.z;
  foreach(var piece in DrawnLinePolicy.RenderPieces(curve,period))PaintRoadHeightLane(owner,record,asset,piece);
 }
 void PaintRoadHeightLane(Entity owner,Record record,Entity asset,Bezier4x3 curve){
  PaintLane(owner,record,asset,curve); // The shared lane archetype now includes Elevation.
 }
}}

