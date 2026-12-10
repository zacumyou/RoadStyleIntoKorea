using System;using System.Collections.Generic;using Colossal.Mathematics;using Colossal.Serialization.Entities;using Game.Net;using Game.Prefabs;using Unity.Entities;using Unity.Mathematics;using UnityEngine;
using CarLane=Game.Net.CarLane;using ParkingLane=Game.Net.ParkingLane;using SecondaryLane=Game.Net.SecondaryLane;
namespace RoadStyleIntoKorea
{
    public struct CenterChoice:IComponentData,ISerializable
    {
        public int Left,Right;
        public void Serialize<T>(T w) where T:IWriter{w.Write(1);w.Write(Left);w.Write(Right);}
        public void Deserialize<T>(T r) where T:IReader{r.Read(out int v);r.Read(out Left);r.Read(out Right);if(v!=1){Left=Right=0;}Left=math.clamp(Left,0,5);Right=math.clamp(Right,0,5);}
    }
    public partial class StyleSystem
    {
        sealed class CenterPath{internal Bezier4x3 Curve,Original;internal bool Left,Shifted;internal float Offset;internal int Code;internal Entity Source;internal Geometry.Arc Arc;}
        bool CenterDivided(Entity edge)
        {
            if(!EntityManager.HasComponent<Composition>(edge))return false;
            var cp=EntityManager.GetComponentData<Composition>(edge).m_Edge;
            if(!EntityManager.HasBuffer<NetCompositionPiece>(cp))return false;
            foreach(var p in EntityManager.GetBuffer<NetCompositionPiece>(cp,true))
                if(CenterMedianPiece(p))return true;
            return false;
        }
        // RoadBuilder marks the section containing the composition origin as Median;
        // on asymmetric roads that may be empty asphalt beside the actual divider.
        bool CenterMedianPiece(NetCompositionPiece p)=>CenterLinePolicy.PhysicalMedian(PieceName(p.m_Piece),
            (p.m_SectionFlags&NetSectionFlags.Median)!=0,(p.m_PieceFlags&NetPieceFlags.BlockTraffic)!=0,
            (p.m_SectionFlags&(NetSectionFlags.Hidden|NetSectionFlags.HiddenSurface|NetSectionFlags.Underground|NetSectionFlags.Overhead))!=0,p.m_Size.x);
        bool SingleMedian(Entity edge,out float position){
            position=0;if(!EntityManager.HasComponent<Composition>(edge))return false;
            var cp=EntityManager.GetComponentData<Composition>(edge).m_Edge;if(!EntityManager.HasBuffer<NetCompositionPiece>(cp))return false;
            var sections=new HashSet<int>();float min=float.MaxValue,max=float.MinValue;
            foreach(var piece in EntityManager.GetBuffer<NetCompositionPiece>(cp,true)){
                if(!CenterMedianPiece(piece))continue;
                sections.Add(piece.m_SectionIndex);min=math.min(min,piece.m_Offset.x-piece.m_Size.x*.5f);max=math.max(max,piece.m_Offset.x+piece.m_Size.x*.5f);
            }
            position=(min+max)*.5f;return sections.Count==1;
        }
        Dictionary<Entity,float> MedianDrivePositions(Entity edge,List<Entity> lanes){
            var result=new Dictionary<Entity,float>();
            foreach(var lane in lanes){
                if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane)||EntityManager.HasComponent<ParkingLane>(lane)||(EntityManager.GetComponentData<CarLane>(lane).m_Flags&CarLaneFlags.SideConnection)!=0||!MotorLanePrefab(Prefab(lane)))continue;
                if(CompositionPosition(edge,Geometry.Position(CurveOf(lane),.5f),out float x))result[lane]=x;
            }
            return result;
        }
        bool FirstMedianDrive(Entity lane,float position,float median,Dictionary<Entity,float> positions,Dictionary<Entity,bool> halves){
            foreach(var other in positions){
                if(halves[other.Key]!=halves[lane])continue;
                if((position-median)*(other.Value-median)>0&&math.abs(other.Value-median)<math.abs(position-median)-.05f)return false;
            }
            return true;
        }
        List<CenterPath> CenterPaths(Entity edge,List<Entity> lanes,EdgeStyle style,bool? knownDivided=null)
        {
            var result=new List<CenterPath>();bool divided=knownDivided??CenterDivided(edge);
            if(!divided)
            {
                foreach(var lane in lanes)if(EntityManager.HasComponent<SecondaryLane>(lane)&&!EntityManager.HasComponent<CarLane>(lane)&&UTurnPolicy.CenterLine(assets.Name(Prefab(lane))))
                    result.Add(new CenterPath{Curve=CurveOf(lane),Source=lane});
                if(result.Count==0&&!HasOpposingTraffic(edge))return result;
                if(result.Count==0&&EntityManager.HasComponent<EdgeGeometry>(edge)&&EntityManager.HasComponent<Composition>(edge))
                {
                    var cp=EntityManager.GetComponentData<Composition>(edge).m_Edge;
                    if(EntityManager.HasComponent<NetCompositionData>(cp)&&EntityManager.HasBuffer<NetCompositionLane>(cp))
                    {
                        float min=float.MaxValue,max=float.MinValue,height=0;int count=0;
                        foreach(var lane in EntityManager.GetBuffer<NetCompositionLane>(cp,true))
                        {
                            if((lane.m_Flags&LaneFlags.Road)==0||(lane.m_Flags&(LaneFlags.Master|LaneFlags.Parking))!=0||!EntityManager.HasComponent<NetLaneData>(lane.m_Lane))continue;
                            float half=EntityManager.GetComponentData<NetLaneData>(lane.m_Lane).m_Width*.5f;
                            min=math.min(min,lane.m_Position.x-half);max=math.max(max,lane.m_Position.x+half);height+=lane.m_Position.y;count++;
                        }
                        float width=EntityManager.GetComponentData<NetCompositionData>(cp).m_Width;
                        if(count>0&&width>0){var g=EntityManager.GetComponentData<EdgeGeometry>(edge);float t=CenterLinePolicy.RoadCenter(min,max,width);
                            result.Add(new CenterPath{Curve=Between(g.m_Start.m_Left,g.m_Start.m_Right,t,height/count)});
                            result.Add(new CenterPath{Curve=Between(g.m_End.m_Left,g.m_End.m_Right,t,height/count)});}
                    }
                }
                return result;
            }
            var center=new Geometry.Arc(CurveOf(edge));
            bool singleMedian=SingleMedian(edge,out float medianPosition);
            var medianDrives=singleMedian?MedianDrivePositions(edge,lanes):null;
            // Native edge lanes are split at the road midpoint. End deformation
            // must not let a lane in one half eliminate the other half's paint.
            var medianHalves=new Dictionary<Entity,bool>();
            if(singleMedian)foreach(var drive in medianDrives)medianHalves[drive.Key]=center.Nearest(Geometry.Position(CurveOf(drive.Key),.5f))<.5f;
            foreach(var lane in lanes)
            {
                if(!EntityManager.HasComponent<CarLane>(lane)||EntityManager.HasComponent<MasterLane>(lane)||EntityManager.HasComponent<ParkingLane>(lane))continue;
                var flags=EntityManager.GetComponentData<CarLane>(lane).m_Flags;
                if((flags&CarLaneFlags.SideConnection)!=0||!MotorLanePrefab(Prefab(lane)))continue;
                if(singleMedian){if(!medianDrives.TryGetValue(lane,out float lateral)||!FirstMedianDrive(lane,lateral,medianPosition,medianDrives,medianHalves))continue;}
                else if((flags&CarLaneFlags.LeftLimit)==0)continue;
                var c=CurveOf(lane);var mid=Geometry.Position(c,.5f);float t=center.Nearest(mid);
                bool left=math.dot(mid-Geometry.Position(center.Curve,t),Geometry.Left(Geometry.Tangent(center.Curve,t)))>=0;
                var original=CenterLinePolicy.MedianSide(c,Width(lane),CenterLinePolicy.HalfWidth((int)style));
                float empty=InnerEmptyWidth(edge,c,Width(lane));
                // Center the paint itself in the inner empty strip, without
                // the normal driving-lane paint inset shifting its midpoint.
                var paint=empty>.001f?DrawnLinePolicy.OffsetFollowing(c,(Width(lane)+empty)*.5f):original;
                result.Add(new CenterPath{Curve=paint,Original=original,Shifted=empty>.001f,Left=left,Offset=math.dot(mid-Geometry.Position(center.Curve,t),Geometry.Left(Geometry.Tangent(center.Curve,t)))});
            }
            return result;
        }
        List<Bezier4x3> CenterVisible(Entity edge,CenterPath path,EdgeStyle style,List<Entity> lanes)
        {
            foreach(var plan in centerPaintPlans)if(plan.Owner==edge&&plan.Style==style&&plan.Clearance==S.PaintClearance&&Geometry.SameCurve(plan.Source,path.Curve))return plan.Parts;
            var result=new List<Bezier4x3>();var crossings=Crossings(edge,lanes);
            float half=CenterLinePolicy.HalfWidth((int)style);
            Bezier4x3? native=path.Source!=Entity.Null?(Bezier4x3?)path.Curve:null;
            var approaches=new List<Bezier4x3>(EdgeApproachPolicy.Clip(path.Curve,EdgeApproachLimits(edge,half,native)));
            if(approaches.Count==0)approaches.Add(path.Curve);
            List<RoadRibbon> ribbons=null;
            if(native.HasValue){
                ribbons=new List<RoadRibbon>(EdgeRoadRibbons(edge)){
                    new RoadRibbon(Geometry.Offset(path.Curve,.4f),Geometry.Offset(path.Curve,-.4f))
                };
            }
            foreach(var approach in approaches)
                foreach(var road in RoadOnlyEdge(edge,style,approach,ribbons,paintHalf:half,unionSurface:native.HasValue))
                    foreach(var clear in ClearPaint(road,crossings,S.PaintClearance,edge))result.Add(clear);
            if(centerPaintPlans.Count>=128)centerPaintPlans.Clear();
            centerPaintPlans.Add(new EdgePaintPlan{Owner=edge,Style=style,Clearance=S.PaintClearance,Source=path.Curve,Parts=result});
            return result;
        }
        readonly List<EdgePaintPlan> centerPaintPlans=new List<EdgePaintPlan>();
        void ClearLinePlans(){edgePaintPlans.Clear();centerPaintPlans.Clear();roadRibbonFrameCache.Clear();joinedRibbons.Clear();sidewalkFrameCache.Clear();walkProofFrame.Clear();}
        int CenterCode(Entity edge,CenterPath path,bool? knownDivided=null){
            if(EntityManager.HasBuffer<CenterPathChoice>(edge))foreach(var c in EntityManager.GetBuffer<CenterPathChoice>(edge,true))if(math.abs(c.Offset-path.Offset)<.1f)return c.Code;
            var choice=EntityManager.HasComponent<CenterChoice>(edge)?EntityManager.GetComponentData<CenterChoice>(edge):default;
            return !(knownDivided??CenterDivided(edge))||path.Left?choice.Left:choice.Right;
        }
        List<CenterPath> StyledCenterPaths(Entity edge,List<Entity> lanes,bool includeUnset=true){
            var result=new List<CenterPath>();
            var choice=EntityManager.HasComponent<CenterChoice>(edge)?EntityManager.GetComponentData<CenterChoice>(edge):default;
            var codes=new HashSet<int>{choice.Left,choice.Right};if(EntityManager.HasBuffer<CenterPathChoice>(edge))foreach(var c in EntityManager.GetBuffer<CenterPathChoice>(edge,true))codes.Add(c.Code);
            if(!includeUnset)codes.Remove(0);
            if(codes.Count==0)return result;
            bool divided=CenterDivided(edge);
            foreach(int code in codes)foreach(var p in CenterPaths(edge,lanes,code>1?(EdgeStyle)(code-1):EdgeStyle.YellowSolid,divided))if(CenterCode(edge,p,divided)==code){p.Code=code;result.Add(p);}
            return result;
        }
        void ApplyCenterLines(Entity edge,Record record,List<Entity> lanes)
        {using(TestTrace.Measure("CenterLines.ApplyCenterLines")){
            if(!EntityManager.HasComponent<CenterChoice>(edge))return;
            var paintedPaths=new List<Bezier4x3>();
            foreach(var path in StyledCenterPaths(edge,lanes,includeUnset:false)){
                int code=path.Code;var style=(EdgeStyle)(code-1);
                if(paintedPaths.Exists(c=>SameCenterPath(c,path.Curve))){HideCenterOriginals(path,lanes,record);continue;}paintedPaths.Add(path.Curve);
                int before=record.Paint.Count;
                if(style!=EdgeStyle.None||EntityManager.HasComponent<UTurnChoice>(edge))foreach(var c in CenterVisible(edge,path,style,lanes))PaintCenterZone(edge,record,style==EdgeStyle.None?Entity.Null:assets.Get(CenterLinePolicy.Asset((int)style)),c);
                if(style!=EdgeStyle.None&&before==record.Paint.Count&&NearbyCrossings(edge).Count==0)continue;
                HideCenterOriginals(path,lanes,record);
            }
        }}
        static bool SameCenterPath(Bezier4x3 a,Bezier4x3 b){
            if(math.distancesq(a.a,b.d)<.0001f)b=Geometry.Reverse(b);
            return math.distancesq(a.a,b.a)<.0001f&&math.distancesq(a.b,b.b)<.0001f&&math.distancesq(a.c,b.c)<.0001f&&math.distancesq(a.d,b.d)<.0001f;
        }
        void HideCenterOriginals(CenterPath path,List<Entity> lanes,Record record)
        {
            if(path.Source!=Entity.Null)Hide(path.Source,record);
            else {
            var reference=path.Shifted?path.Original:path.Curve;
            var arc=new Geometry.Arc(reference);
            foreach(var original in lanes)
            {
                var name=assets.Name(Prefab(original));if(!EntityManager.HasComponent<SecondaryLane>(original)||(!UTurnPolicy.CenterLine(name)&&name.IndexOf("Edge Line",StringComparison.OrdinalIgnoreCase)<0))continue;
                var p=Geometry.Position(CurveOf(original),.5f);
                if(math.distance(p,Geometry.Position(reference,arc.Nearest(p)))<.6f)Hide(original,record);
            }
            }
        }
        internal void CycleCenterBrush(){S.CenterBrush=(CenterStyle)CenterLinePolicy.Next((int)S.CenterBrush);InvalidateToolPreview();}
        bool centerPreviewIndividual;Entity centerPreviewEdge;int centerPreviewRevision=-1;CenterStyle centerPreviewBrush;
        readonly List<CenterPath> centerPreview=new List<CenterPath>();
        internal float DrawCenterPreview(Entity edge,float3 hit,Game.Rendering.OverlayRenderSystem.Buffer buffer)
        {
            if(centerPreviewEdge!=edge||centerPreviewRevision!=toolRevision||centerPreviewBrush!=S.CenterBrush)
            {
                centerPreviewEdge=edge;centerPreviewRevision=toolRevision;centerPreviewBrush=S.CenterBrush;centerPreview.Clear();
                var lanes=Lanes(edge);var paths=CenterPaths(edge,lanes,(EdgeStyle)S.CenterBrush);centerPreviewIndividual=MultipleCenterPaths(paths);foreach(var path in paths)foreach(var c in CenterVisible(edge,path,(EdgeStyle)S.CenterBrush,lanes))centerPreview.Add(new CenterPath{Curve=c,Left=path.Left,Offset=path.Offset,Arc=new Geometry.Arc(c)});
            }
            float selected=float.NaN;bool selectedLeft=false;float best=float.MaxValue;
            foreach(var p in centerPreview){float d=math.distancesq(Geometry.Position(p.Curve,p.Arc.Nearest(hit)),hit);if(d<best){best=d;selected=p.Offset;selectedLeft=p.Left;}}
            bool divided=CenterDivided(edge);bool individual=centerPreviewIndividual;foreach(var p in centerPreview)if(individual?math.abs(p.Offset-selected)<.1f:CenterLinePolicy.Select(divided,S.CenterSide==ToolSide.BothSides,selectedLeft,p.Left))buffer.DrawCurve(S.Enabled?EdgeStyleTool.BrushColor(S.CenterBrush==CenterStyle.WhiteDotted?EdgeStyle.WhiteSolid:(EdgeStyle)S.CenterBrush,.7f):new Color(1,.2f,.2f,.7f),p.Curve,math.max(.25f,CenterLinePolicy.HalfWidth((int)S.CenterBrush)*2));
            return selected;
        }
        static bool MultipleCenterPaths(List<CenterPath> paths){var offsets=new List<float>();foreach(var p in paths)if(!offsets.Exists(x=>math.abs(x-p.Offset)<.1f))offsets.Add(p.Offset);return offsets.Count>2;}
        internal void ChooseCenter(Entity edge,float offset,bool reset)
        {
            if(!math.isfinite(offset)||!S.Enabled||!IsRoad(edge)||!CachedAssetsReady())return;
            if(S.CenterBrush!=CenterStyle.None){var asset=assets.Get(CenterLinePolicy.Asset((int)S.CenterBrush));if(asset==Entity.Null||!EntityManager.HasComponent<NetLaneGeometryData>(asset)){Status="중앙선 에셋 누락 / Center line asset missing";return;}}
            var lanes=Lanes(edge);var paths=CenterPaths(edge,lanes,(EdgeStyle)S.CenterBrush);if(paths.Count==0){Status="중앙선 대상이 없습니다 / No center line target";return;}
            var choice=EntityManager.HasComponent<CenterChoice>(edge)?EntityManager.GetComponentData<CenterChoice>(edge):default;
            bool left=offset>=0;int value=reset?0:(int)S.CenterBrush+1;bool both=!CenterDivided(edge)||S.CenterSide==ToolSide.BothSides;
            if(reset)ToolResetHandled=true;
            if(CenterDivided(edge)&&MultipleCenterPaths(paths)){
                var choices=EntityManager.HasBuffer<CenterPathChoice>(edge)?EntityManager.GetBuffer<CenterPathChoice>(edge):EntityManager.AddBuffer<CenterPathChoice>(edge);
                int found=-1;for(int i=0;i<choices.Length;i++)if(math.abs(choices[i].Offset-offset)<.1f){found=i;break;}
                var item=new CenterPathChoice{Offset=offset,Code=value};if(found>=0)choices[found]=item;else choices.Add(item);
            }else{
                EntityManager.RemoveComponent<CenterPathChoice>(edge);
                if(both||left)choice.Left=value;if(both||!left)choice.Right=value;
            }
            if(!EntityManager.HasComponent<CenterChoice>(edge))EntityManager.AddComponent<CenterChoice>(edge);EntityManager.SetComponentData(edge,choice);
            if(EntityManager.HasBuffer<ManualDecalChoice>(edge))manualDirty.Add(edge);EnqueueCenterOnly(edge);var ends=EntityManager.GetComponentData<Edge>(edge);EnqueueCenterOnly(ends.m_Start);EnqueueCenterOnly(ends.m_End);InvalidateToolPreview();Status="중앙선 변경 대기 / Center line change queued";
        }
    }
}
