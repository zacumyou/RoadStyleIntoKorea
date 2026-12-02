using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Lateral coordinates are in the composition frame, left to right.
 internal struct ParallelLaneLimits {
  internal bool HasRoad;
  bool hasWidth;
  float2 left,right;
  bool hasPaint;
  float minPaint,maxPaint;
  internal void IncludeEdgePaint(float x){
   if(!math.isfinite(x))return;
   minPaint=hasPaint?math.min(minPaint,x):x;
   maxPaint=hasPaint?math.max(maxPaint,x):x;
   hasPaint=true;
  }
  internal float NativePaintReach(bool onRight){
   if(!hasPaint)return 0;
   return math.max(0,(onRight?maxPaint-right.x:left.x-minPaint)+.08f);
  }
  internal float2 Side(bool onRight)=>onRight?right:left;
  internal void Include(float x,float y,float width,bool road){
   if(!math.isfinite(width)||width<=0||!math.isfinite(x)||!math.isfinite(y))return;
   float lo=x-width*.5f,hi=x+width*.5f;
   if(!hasWidth||lo<left.x)left=new float2(lo,y);
   if(!hasWidth||hi>right.x)right=new float2(hi,y);
   hasWidth=true;HasRoad|=road;
  }
 }
 internal static class ParallelRoadsideGeometry {
  // Return the primary curb and, on a wide shoulder, a second path just beyond the paint.
  internal static bool Paths(bool right,float outer,bool hasLane,float2 lane,bool hasCurb,float2 curb,
   float inkReach,out float2 primary,out float2 shoulder){
   primary=shoulder=curb;
   if(!hasLane)return hasCurb;
   float sign=right?1:-1;
   float room=sign*(outer-lane.x);
   if(room<=inkReach+.02f)return false;
   float clearance=math.max(.5f,inkReach+.30f);
   float offset=math.min(room,clearance);
   shoulder=new float2(lane.x+sign*offset,lane.y);
   if(hasCurb&&sign*(shoulder.x-curb.x)>=0)shoulder.y=curb.y;
   // Preserve a real, more distant sidewalk lip. Only keep two independently
   // pickable anchors when the shoulder is wide enough to distinguish them.
   primary=hasCurb&&sign*(curb.x-shoulder.x)>0?curb:shoulder;
   if(math.abs(primary.x-shoulder.x)<1.25f)shoulder=primary;
   return true;
  }
  internal static float2 FromEdge(bool right,float outer,bool edgeRight,float edgeWidth,float2 edgeLane){
   float margin=edgeWidth*.5f-(edgeRight?edgeLane.x:-edgeLane.x);
   return new float2(outer-(right?1:-1)*margin,edgeLane.y);
  }
 }
}
