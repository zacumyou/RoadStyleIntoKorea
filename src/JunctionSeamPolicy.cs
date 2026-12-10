using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 internal static class JunctionSeamPolicy {
  internal static bool UTurnTouchesCap(Geometry.Arc road,float position,float length,bool start,float3 cap){
   float at=road.Distance(position),limit=road.Distance(road.Nearest(cap));
   float half=length*.5f+.1f;
   return start?at-half<=limit:at+half>=limit;
  }

  // Restricted lot access is not a movement between two public road arms.
  internal static bool LotAccess(bool side,bool restricted,bool uturn,bool rail,bool roadToRoad)=>
   side&&restricted&&!uturn&&!rail&&!roadToRoad;

  internal static bool PassiveBranches(List<int> roads,(int First,int Second) main,HashSet<(int,int)> routes){
   if(roads.Count<3||!routes.Contains((main.First,main.Second))||!routes.Contains((main.Second,main.First)))return false;
   foreach(var route in routes){
    if(route.Item1==route.Item2)continue;
    if((route.Item1!=main.First&&route.Item1!=main.Second)||(route.Item2!=main.First&&route.Item2!=main.Second))return false;
   }
   return true;
  }
  internal static bool GuideInterior(int arms,bool ramp,bool roundabout,bool autoCleanup)=>
   autoCleanup&&arms>=3&&!ramp&&!roundabout;

  // Endpoint tangents point away from the common tip on both curves.
  internal static bool NativeTipContinues(Bezier4x3 edge,Bezier4x3 node){
   bool Matches(float3 p,float3 away,float3 q,float3 next)=>
    math.distancesq(p,q)<=.15f*.15f&&math.dot(math.normalizesafe(away),math.normalizesafe(next))<-.95f;
   return Matches(edge.a,edge.b-edge.a,node.a,node.b-node.a)||Matches(edge.a,edge.b-edge.a,node.d,node.c-node.d)||
          Matches(edge.d,edge.c-edge.d,node.a,node.b-node.a)||Matches(edge.d,edge.c-edge.d,node.d,node.c-node.d);
  }

  // Looking out of the junction, the incoming lane's left is clockwise.
  // Its edge can bound a corner only if no third arm opens into that sector.
  internal static bool ExteriorSector(Dictionary<int,float2> outward,int from,int to,int laneSide){
   var first=outward[from];var last=outward[to];
   if(math.lengthsq(first)<.5f||math.lengthsq(last)<.5f)return false;
   float Angle(float2 v){
    float turn=math.atan2(-laneSide*(first.x*v.y-first.y*v.x),math.dot(first,v));
    return turn<0?turn+2*math.PI:turn;
   }
   float sweep=Angle(last);
   if(sweep<.001f)return false;
   foreach(var arm in outward){
    if(arm.Key==from||arm.Key==to)continue;
    if(math.lengthsq(arm.Value)<.5f||Angle(arm.Value)<=sweep+.001f)return false;
   }
   return true;
  }

  // A wide side street can have the same one-way lane graph as a motorway
  // ramp. Preserve gore treatment for a shallow fork, not for a lateral T.
  internal static bool LateralT(Dictionary<int,float2> outward){
   if(outward.Count!=3)return false;
   foreach(var side in outward){
    float2 a=default,b=default;
    foreach(var arm in outward)if(arm.Key!=side.Key){if(math.lengthsq(a)<.5f)a=arm.Value;else b=arm.Value;}
    if(math.lengthsq(side.Value)>.5f&&math.dot(a,b)<-.85f&&
       math.abs(math.dot(side.Value,a))<.75f&&math.abs(math.dot(side.Value,b))<.75f)return true;
   }
   return false;
  }

  internal static bool CurbOffset(float3 curb,float3 into,float3 walk,float3 heading,int side,out float offset){
   var delta=curb-walk;
   offset=math.dot(delta,Geometry.Left(heading));
   return math.dot(into,heading)>.85f&&math.abs(delta.y)<.8f&&math.abs(math.dot(delta,heading))<1.5f&&
          offset*side<=.10f&&math.abs(offset)<=6;
  }

  internal static bool EntireCurve(Bezier4x3 source,IEnumerable<Bezier4x3> pieces){
   using(var cuts=pieces.GetEnumerator())
    return cuts.MoveNext()&&Geometry.SameCurve(source,cuts.Current)&&!cuts.MoveNext();
  }

  internal static (int First,int Second)? HighwayPair(List<(int Road,float3 Outward)> roads,HashSet<(int,int)> routes){
   const float MinimumStraight=.85f,MinimumLead=.08f;
   float best=MinimumStraight,runnerUp=0;
   (int,int)? pair=null;
   for(int i=0;i<roads.Count;i++)for(int j=i+1;j<roads.Count;j++){
    var a=roads[i];var b=roads[j];
    if(!routes.Contains((a.Road,b.Road))||!routes.Contains((b.Road,a.Road)))continue;
    float score=-math.dot(math.normalizesafe(a.Outward.xz),math.normalizesafe(b.Outward.xz));
    if(score>best){if(pair.HasValue)runnerUp=best;best=score;pair=(a.Road,b.Road);}
    else runnerUp=math.max(runnerUp,score);
   }
   return best-runnerUp>=MinimumLead?pair:null;
  }

  internal static bool OneWayBranches(List<int> roads,(int First,int Second) main,HashSet<(int,int)> routes){
   if(roads.Count<3)return false;
   foreach(int road in roads){
    if(road==main.First||road==main.Second)continue;
    int movements=0;
    foreach(var route in routes){
     if(route.Item1==route.Item2)continue;
     if(route.Item1!=road&&route.Item2!=road)continue;
     int other=route.Item1==road?route.Item2:route.Item1;
     if((other!=main.First&&other!=main.Second)||++movements>1)return false;
    }
    if(movements!=1)return false;
   }
   return true;
  }

  // A native marking proves the location of the rendered strip between
  // separately tessellated node ribbons, only for this matched pair of ends.
  internal static float NativeCenterScore(Bezier4x3 curve,float3 start,float3 into,float3 end,float3 away){
   float Score(float3 delta,float3 forward,float3 tangent){
    float along=math.dot(delta.xz,math.normalizesafe(forward.xz));
    float lateral=math.dot(delta,Geometry.Left(forward));
    if(math.dot(math.normalizesafe(forward.xz),math.normalizesafe(tangent.xz))<.90f||
       along<-.35f||along>12||math.abs(lateral)>.65f||math.abs(delta.y)>.75f)return float.PositiveInfinity;
    return lateral*lateral*4+along*along*.05f;
   }
   var chord=math.normalizesafe(curve.d.xz-curve.a.xz);
   if(math.distancesq(curve.a.xz,curve.d.xz)<.04f||
      math.dot(chord,math.normalizesafe(into.xz))<.65f||
      math.dot(chord,math.normalizesafe(away.xz))<.65f)return float.PositiveInfinity;
   return Score(curve.a-start,into,Geometry.Tangent(curve,0))+
          Score(end-curve.d,away,Geometry.Tangent(curve,1));
  }

  internal static bool FollowsThroughDivider(Bezier4x3 marking,List<(Geometry.Arc Arc,float2 Width)> routes){
   if(routes.Count<2)return false;
   int samples=math.clamp((int)math.ceil(new Geometry.Arc(marking).Length/2),4,24);
   for(int direction=-1;direction<=1;direction+=2){
    bool matched=true;
    for(int i=0;i<=samples;i++){
     float u=i/(float)samples;var point=Geometry.Position(marking,u);
     var along=Geometry.Tangent(marking,u)*direction;var left=Geometry.Left(along);
     bool a=false,b=false;
     foreach(var lane in routes){
      if(!lane.Arc.MayBeNear(point,math.cmax(lane.Width)*.5f+.55f,.75f))continue;
      float t=lane.Arc.Nearest(point);var delta=Geometry.Position(lane.Arc.Curve,t)-point;
      if(math.abs(delta.y)>.65f||math.abs(math.dot(delta.xz,along.xz))>.85f||
         math.dot(Geometry.Tangent(lane.Arc.Curve,t),along)<.96f)continue;
      float offset=math.dot(delta,left);
      float half=math.lerp(lane.Width.x,lane.Width.y,t)*.5f;
      if(math.abs(offset)<math.max(.25f,half-.30f)||math.abs(offset)>half+.55f)continue;
      a|=offset>0;b|=offset<0;
      if(a&&b)break;
     }
     if(!a||!b){matched=false;break;}
    }
    if(matched)return true;
   }
   return false;
  }

  // Custom roads need not ship a secondary center line. For an undivided
  // through pair let only closely adjacent, opposing native lanes prove
  // support for the narrow paint strip between their asphalt envelopes.
  internal static bool BetweenThroughLanes(Bezier4x3 guide,List<(Geometry.Arc Arc,float2 Width)> inbound,
          List<(Geometry.Arc Arc,float2 Width)> outbound){
   if(inbound.Count==0||outbound.Count==0)return false;
   int Side(List<(Geometry.Arc Arc,float2 Width)> lanes,float3 point,float3 along,int direction){
    float nearest=float.MaxValue;int side=0;
    foreach(var lane in lanes){
     if(!lane.Arc.MayBeNear(point,math.cmax(lane.Width)*.5f+.50f,.75f))continue;
     float t=lane.Arc.Nearest(point);
     var tangent=Geometry.Tangent(lane.Arc.Curve,t);
     if(math.dot(tangent,along)*direction<.96f)continue;
     var delta=Geometry.Position(lane.Arc.Curve,t)-point;
     if(math.abs(delta.y)>.70f||math.abs(math.dot(delta.xz,along.xz))>.85f)continue;
     float signed=math.dot(delta,Geometry.Left(along));float distance=math.abs(signed);
     float half=math.lerp(lane.Width.x,lane.Width.y,t)*.5f;
     if(distance<math.max(.25f,half-.22f)||distance>half+.50f||distance>=nearest)continue;
     nearest=distance;side=signed<0?-1:1;
    }
    return side;
   }
   int steps=math.clamp((int)math.ceil(new Geometry.Arc(guide).Length),4,64);
   for(int i=0;i<=steps;i++){
    float t=i/(float)steps;
    var p=Geometry.Position(guide,t);var along=Geometry.Tangent(guide,t);
    int a=Side(inbound,p,along,1),b=Side(outbound,p,along,-1);
    if(a==0||a!=-b)return false;
   }
   return true;
  }

  internal static bool SameArm(int start,int end,int first,int second)=>start==end&&(start==first||start==second);

  internal static bool CanJoinEdgeStyles(int first,int second)=>first!=1&&second!=1&&(first>=2||second>=2);

  internal static float AnchorScore(float3 endpoint,float3 into,float3 expected,float3 heading){
   if(math.dot(heading,into)<.72f)return float.MaxValue;
   var delta=endpoint-expected;
   float lateral=math.abs(math.dot(delta,Geometry.Left(heading)));
   if(lateral>1.8f||math.abs(delta.y)>1.25f||math.abs(math.dot(delta,heading))>16f)return float.MaxValue;
   return lateral*lateral*4+math.lengthsq(delta)*.05f;
  }
 }
}
