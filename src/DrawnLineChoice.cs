using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Unity.Entities;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 public struct DrawnLineChoice:IBufferElementData,ISerializable {
  public int Style; public int FillDecal;
  public long Group; public long FillGroup; public int FillMode; public float FillSpacing; public bool FillMirror; public float FillAngle,FillWidth;
  public float Width,Phase;public bool GuardSurface;
  public Bezier4x3 Local;
  public void Serialize<T>(T w) where T:IWriter {float stroke=PolygonFillGeometry.NormalizeWidth(FillWidth);bool custom=FillGroup!=0&&stroke!=PolygonFillGeometry.Width;w.Write(custom?9:8);w.Write(Style);w.Write(Local.a);w.Write(Local.b);w.Write(Local.c);w.Write(Local.d);w.Write(Group);w.Write(Width);w.Write(Phase);w.Write(GuardSurface);w.Write(FillGroup);w.Write(FillMode);w.Write(FillSpacing);w.Write(FillMirror);w.Write(FillAngle);w.Write(FillDecal);if(custom)w.Write(stroke);}
  public void Deserialize<T>(T r) where T:IReader {
   r.Read(out int v);r.Read(out Style);r.Read(out Local.a);r.Read(out Local.b);r.Read(out Local.c);r.Read(out Local.d);
   Group=0;Width=Phase=0;
   if(v>=2&&v<=9)r.Read(out Group);
   if(v>=3&&v<=9){r.Read(out Width);r.Read(out Phase);}
   GuardSurface=false;if(v>=4&&v<=9)r.Read(out GuardSurface);
   FillGroup=0;FillMode=0;if(v>=5&&v<=9){r.Read(out FillGroup);r.Read(out FillMode);if(FillMode<0||FillMode>3){FillGroup=0;FillMode=0;}}
   FillSpacing=PolygonFillGeometry.Spacing;FillMirror=false;if(v>=6&&v<=9){r.Read(out FillSpacing);r.Read(out FillMirror);if(!math.isfinite(FillSpacing)||FillSpacing<.5f||FillSpacing>6)FillSpacing=PolygonFillGeometry.Spacing;}
   FillAngle=0;if(v>=7&&v<=9){r.Read(out FillAngle);FillAngle=PolygonFillGeometry.NormalizeAngle(FillAngle);}
   FillDecal=0;if(v>=8&&v<=9){r.Read(out FillDecal);if(FillDecal<0||FillDecal>3)FillDecal=0;}
   FillWidth=PolygonFillGeometry.Width;if(v==9){r.Read(out FillWidth);FillWidth=PolygonFillGeometry.NormalizeWidth(FillWidth);}
   bool invalidPaving=RedPavingPolicy.IsRed(Style)&&(!math.isfinite(Width)||Width<=0||Width>32||!math.isfinite(Phase)||math.abs(Phase)>1000000);
   if(v<1||v>9||Style<0||Style>=DrawnLinePolicy.Assets.Length||invalidPaving||!math.all(math.isfinite(Local.a))||!math.all(math.isfinite(Local.b))||!math.all(math.isfinite(Local.c))||!math.all(math.isfinite(Local.d)))Style=-1;
  }
 }
 internal static class DrawnLinePolicy {
  internal static readonly int[] ColorOrder={0,1,2,6,3,4,5,7};
  internal const int LineCount=19, ColorStart=16, ColorCount=8, UrbanDivider=26;
  // Brush 16 follows the U-turn brush. IDs 16-25 already belong to saved guides and paving.
  internal static int LineStyle(int brush)=>brush==16?UrbanDivider:brush==17?29:brush==18?30:brush;
  internal static bool IsSidewalkDetail(int style)=>style==29||style==30;
  internal static bool IsPaintedFillEdge(DrawnLineChoice choice)=>choice.FillGroup!=0&&choice.FillMode>=1&&choice.FillMode<=3&&(choice.Style==0||choice.Style==1);
  internal static bool IsFillBoundary(int style)=>style==27||style==28;
  internal static int FillPaletteIndex(int decal,int boundaryStyle)=>decal>=1&&decal<=3?decal-1:boundaryStyle==1?1:0;
  internal static int FillColor(int style)=>IsFillBoundary(style)?style-27:style;
  internal static bool IsLine(int style)=>(style>=0&&style<ColorStart)||style==UrbanDivider;
  internal static bool IsColor(int style)=>style>=ColorStart&&style<ColorStart+ColorCount;
  internal static readonly string[] Assets={"CSKREdgeWhiteSolid6mNetLane","CSKREdgeYellowSolid6mNetLane","CSKREdgeYellowDouble6mNetLane","CSKREdgeYellowZigzag6mNetLane","CSKREdgeWhiteDotted6mNetLane","CSKREdgeYellowDotted6mNetLane","CSKREdgeYellowDoubleDotted6mNetLane","CSKRCenterYellowSolid6mNetLane","CSKRCenterYellowDouble6mNetLane","CSKRHighwayWhiteRightToLeft5mNetLane","CSKRHighwayWhiteLeftToRight5mNetLane","CSKRBusBlueSolid6mNetLane","CSKRBusBlueDashed6mNetLane","CSKRBusBlueRightToLeft6mNetLane","CSKRBusBlueLeftToRight6mNetLane","CSKRUTurnZone8mNetLane","CSKRColorGuidePinkChevronNetLane","CSKRColorGuideLightGreenChevronNetLane","CSKRColorGuideGreenChevronNetLane","CSKRColorGuidePinkJunctionNetLane","CSKRColorGuideLightGreenJunctionNetLane","CSKRColorGuideGreenJunctionNetLane","CSKRColorGuideBlueChevronNetLane","CSKRColorGuideBlueJunctionNetLane","","","CSKRUrbanWhiteLaneDivider8mNetLane","","","CSKRTactileLinear30cmNetLane","CSKRCycleRedW1p5mNetLane"};
  internal static bool SurfaceSupported(Bezier4x3 curve,System.Func<float3,bool> supported){var arc=new Geometry.Arc(curve);if(arc.Length>512)return false;int steps=math.max(2,(int)math.ceil(arc.Length/.5f));for(int i=0;i<=steps;i++)if(!supported(arc.At(arc.Length*i/steps)))return false;return true;}
  internal static bool ObjectBlocked(float3 local,float3 min,float3 max)=>math.abs(local.y)<1&&local.x>=min.x-.25f&&local.x<=max.x+.25f&&local.z>=min.z-.5f&&local.z<=max.z+.5f;
  // Keep each native decal projection short. Full texture-period boundaries
  // preserve dash spacing while avoiding a single large curved projection box.
  internal static System.Collections.Generic.IEnumerable<Bezier4x3> RenderPieces(Bezier4x3 curve,float period){
   var arc=new Geometry.Arc(curve);period=math.isfinite(period)&&period>.1f?period:6;
   float step=period*math.max(1,math.ceil(arc.Length/(period*128)));
   float length=arc.Length;
   for(float from=0;from<length-.001f;from+=step){
    float end=from+step;
    if(length-end<=.11f){yield return arc.Slice(from,length);yield break;}
    yield return arc.Slice(from,end);
   }
  }
  // Fit Y through sampled points, never alter the authored horizontal curve.
  internal static Bezier4x3 FollowSurface(Bezier4x3 c,System.Func<float3,float?> height){
   var a=height(c.a);var d=height(c.d);var p=height(Geometry.Position(c,1f/3));var q=height(Geometry.Position(c,2f/3));
   if(!a.HasValue||!d.HasValue||!p.HasValue||!q.HasValue)return c;
   return FitHeights(c,a.Value,p.Value,q.Value,d.Value);
  }
  internal static Bezier4x3 FitHeights(Bezier4x3 c,float a,float p,float q,float d){
   float x=27*p-8*a-d,y=27*q-a-8*d;
   c.a.y=a;c.d.y=d;c.b.y=(2*x-y)/18;c.c.y=(2*y-x)/18;return c;
  }
  internal static Bezier4x3 OffsetFollowing(Bezier4x3 c,float offset){
   if(math.abs(offset)<.0001f)return c;
   var a=c.a+Geometry.Left(Geometry.Tangent(c,0))*offset;var d=c.d+Geometry.Left(Geometry.Tangent(c,1))*offset;
   var u=Geometry.Tangent(c,0);var v=-Geometry.Tangent(c,1);
   var target=Geometry.Position(c,.5f)+Geometry.Left(Geometry.Tangent(c,.5f))*offset;
   var rhs=(target-(a+d)*.5f)/.375f;float uv=math.dot(u,v),det=1-uv*uv;
   if(det<.001f)return Geometry.Offset(c,offset);
   float h=(math.dot(rhs,u)-uv*math.dot(rhs,v))/det,k=(math.dot(rhs,v)-uv*math.dot(rhs,u))/det;
   float limit=math.distance(a,d);if(h<0||k<0||h>limit||k>limit)return SmoothConnect(a,d,u,-v);
   return new Bezier4x3(a,a+u*h,d+v*k,d);
  }
  internal static bool Covers(Geometry.Arc replacement,float3 point,float3 tangent,float halfWidth){
   float t=replacement.Nearest(point);var p=Geometry.Position(replacement.Curve,t);var f=Geometry.Tangent(replacement.Curve,t);
   return math.abs(point.y-p.y)<.4f&&math.abs(math.dot(f,tangent))>.94f&&math.abs(math.dot(point-p,Geometry.Left(f)))<halfWidth&&math.abs(math.dot(point-p,f))<.15f;
  }
  internal static Bezier4x3 Bend(Bezier4x3 c,float3 midpoint){var delta=(midpoint-Geometry.Position(c,.5f))*(4f/3f);return new Bezier4x3(c.a,c.b+delta,c.c+delta,c.d);}
  internal static Bezier4x3 SmoothConnect(float3 a,float3 d,float3 first,float3 last){
   var chord=d-a;float length=math.length(chord);var direction=math.normalizesafe(chord);
   first=math.normalizesafe(first,direction);last=math.normalizesafe(last,direction);
   if(math.dot(first,direction)<0)first=-first;if(math.dot(last,direction)<0)last=-last;
   if(math.dot(first,direction)<.35f)first=direction;if(math.dot(last,direction)<.35f)last=direction;
   return new Bezier4x3(a,a+first*(length/3),d-last*(length/3),d);
  }
  internal static Bezier4x3 AlignStart(Bezier4x3 curve,float3 tangent){
   var handle=curve.b-curve.a;var direction=math.normalizesafe(tangent,math.normalizesafe(handle));
   var chord=curve.d-curve.a;float length=math.length(chord);
   if(math.dot(direction,chord)<0)direction=-direction;
   if(math.abs(math.dot(direction,math.normalizesafe(chord)))<.05f)direction=math.normalizesafe(handle,math.normalizesafe(chord));
   if(math.dot(direction,chord)<0)direction=math.normalizesafe(chord);
   curve.b=curve.a+direction*math.min(math.length(handle),length*.55f);return curve;
  }
  internal static Bezier4x3 Connect(float3 a,float3 d,float3 first,float3 last){
   var chord=d-a;float handle=math.distance(a,d)/3;
   if(math.dot(first,chord)<0)first=-first;if(math.dot(last,chord)<0)last=-last;
   return new Bezier4x3(a,a+math.normalizesafe(first,math.normalizesafe(chord))*handle,d-math.normalizesafe(last,math.normalizesafe(chord))*handle,d);
  }
 }
}
