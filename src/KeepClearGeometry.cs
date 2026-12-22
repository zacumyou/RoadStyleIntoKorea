using System;
using System.Collections.Generic;
using System.Linq;


using Unity.Mathematics;
using Colossal.Mathematics;
using RoadStyleIntoKorea.ThirdParty;
namespace RoadStyleIntoKorea {
internal static partial class PolygonFillGeometry {
 static float2[] KeepInset(List<float2> p,float depth){
  var off=new ClipperOffset(8);off.AddPath(Path(p),JoinType.jtMiter,EndType.etClosedPolygon);
  var tree=new PolyTree();off.Execute(ref tree,-depth*Scale);var paths=Clipper.ClosedPathsFromPolyTree(tree);
  return paths.Count==1?Points(paths[0]).ToArray():Array.Empty<float2>();
 }
  // A mixed parking/sidewalk piece can span the entire pavement. Measure
  // the motor lanes at this end of the edge, independent of travel direction.
  static bool DriveMouth((float2 Axis,float Half) arm,float2 mouth,List<(Bezier4x3 Curve,float Width)> lanes,
                         out float2 center,out float half){
   var side=new float2(-arm.Axis.y,arm.Axis.x);
   float lo=float.MaxValue,hi=float.MinValue;
   center=mouth;half=arm.Half;
   foreach(var lane in lanes){
    var c=lane.Curve;
    var p=math.distancesq(c.a.xz,mouth)<math.distancesq(c.d.xz,mouth)?c.a:c.d;
    var delta=p.xz-mouth;
    if(!(lane.Width>=1&&lane.Width<=8)||math.abs(math.dot(delta,arm.Axis))>3)continue;
    float offset=math.dot(delta,side);
    if(math.abs(offset)>arm.Half+.5f)continue;
    lo=math.min(lo,offset-lane.Width*.5f);
    hi=math.max(hi,offset+lane.Width*.5f);
   }
   if(!(hi-lo>=2))return false;
   center=mouth+side*((lo+hi)*.5f);
   half=math.min(half,(hi-lo)*.5f);
   return true;
  }
  // A cubic is inside its control hull. Accept only if a separating edge
  // clears the entire walking strip, including the rendered crossing width.
  static bool OutsideKeep(List<float2> shape,float2 a,float2 b,float2 c,float2 d,float margin,int depth=0){
   for(int i=0;i<shape.Count;i++){
    var p=shape[i];var v=shape[(i+1)%shape.Count]-p;
    float limit=-math.length(v)*margin;
    if(Cross(v,a-p)<limit&&Cross(v,b-p)<limit&&Cross(v,c-p)<limit&&Cross(v,d-p)<limit)return true;
   }
   // A skew crossing can clear a corner without clearing either incident edge.
   var axis=math.normalizesafe(d-a);
   float lo=math.min(0,math.min(Cross(axis,b-a),Cross(axis,c-a)))-margin;
   float hi=math.max(0,math.max(Cross(axis,b-a),Cross(axis,c-a)))+margin;
   bool left=true,right=true;
   foreach(var point in shape){
    float offset=Cross(axis,point-a);
    left&=offset<lo;right&=offset>hi;
   }
   if(left||right)return true;
   if(depth>=6)return false;
   var ab=(a+b)*.5f;var bc=(b+c)*.5f;var cd=(c+d)*.5f;
   var l=(ab+bc)*.5f;var r=(bc+cd)*.5f;var m=(l+r)*.5f;
   return OutsideKeep(shape,a,ab,l,m,margin,depth+1)&&OutsideKeep(shape,m,r,cd,d,margin,depth+1);
  }
  // The back of a T belongs to the through road. A wide side street
  // must not push that edge through the opposite kerb.
  static List<float2> KeepT(List<(float2 Axis,float Half)> arms,Func<List<float2>,bool> fits,float2[] mouths,List<(Bezier4x3,float)>[] drive,float2 origin,bool expand,out bool measured){
   measured=false;
   int stem=0;float dot=1;
   for(int i=0;i<3;i++){
    float d=math.dot(arms[(i+1)%3].Axis,arms[(i+2)%3].Axis);
    if(d<dot){stem=i;dot=d;}
   }
   if(dot>-.86f)return null;
   int j=(stem+1)%3,k=(stem+2)%3;
   var main=math.normalizesafe(arms[j].Axis-arms[k].Axis);
   var branch=arms[stem].Axis;
   if(Cross(main,branch)<0)main=-main;
   float sine=Cross(main,branch);
   if(sine<.74f)return null; // A shallow merge is not a T.
   if(drive!=null&&mouths!=null){
    var centers=new float2[3];var widths=new float[3];
    measured=true;
    for(int i=0;i<3;i++){
     if(!DriveMouth(arms[i],origin+mouths[i],drive[i],out centers[i],out widths[i]))return null;
     centers[i]-=origin;
    }
    mouths=centers;
    arms=new List<(float2 Axis,float Half)>(arms);
    for(int i=0;i<3;i++)arms[i]=(arms[i].Axis,widths[i]);
    var chord=math.normalizesafe(centers[j]-centers[k]);
    if(math.dot(chord,main)<0)chord=-chord;
    if(math.dot(chord,main)>.96f&&Cross(chord,branch)>=.74f){
     main=chord;sine=Cross(main,branch);
    }
   }
   var normal=new float2(-main.y,main.x);
   float half=math.min(arms[j].Half,arms[k].Half);
   float reach=arms[stem].Half/sine;
   float center=mouths==null?0:math.clamp(math.dot((mouths[j]+mouths[k])*.5f,normal),-half*.65f,half*.65f);
   float along=mouths==null?0:math.clamp(Cross(mouths[stem]-normal*center,branch)/sine,-reach*.5f,reach*.5f);
   if(measured){
    center=math.dot((mouths[j]+mouths[k])*.5f,normal);
    along=Cross(mouths[stem]-normal*center,branch)/sine;
    // Keep corners inside the three entrances even on short approaches.
    reach=math.min(reach,math.min(math.abs(math.dot(main,mouths[j])-along),math.abs(math.dot(main,mouths[k])-along)));
    half=math.min(half,math.abs(math.dot(normal,mouths[stem])-center));
   }
   // Grow toward the stem, not the opposite kerb. Back off before
   // shrinking the original footprint when pavement or crossings constrain it.
   int attempts=measured&&expand?6:0;
   for(int step=-attempts;step<=8;step++){
    float grow=math.max(0,-step)/6f;
    float scale=1-math.max(step,0)*.05f;
    var x=main*(reach*scale-.41f/sine+grow*math.min(1.25f,reach*.22f));
    var front=branch*(grow*math.min(1.8f,half*.30f));
    var y=branch*((half*scale-.41f)/sine);
    if(math.length(x)>24||math.length(y)>24||4*Cross(x,y)<8)continue;
    for(int i=0;i<(measured?1:7);i++){
     float shift=center+(i%2==0?-1:1)*((i+1)/2)*half*.2f;
     var c=main*along+normal*shift;
     var shape=new List<float2>{c-x-y,c+x-y,c+x+y+front,c-x+y+front};
     if(!Contains(shape,float2.zero)||!fits(shape))continue;
     if(KeepPaint(shape).Count>0)return shape;
    }
   }
   return null;
  }
  internal static List<float2> KeepOutline(List<(float2 Axis,float Half)> arms,System.Func<List<float2>,bool> fits,float2[] mouths=null,List<(Bezier4x3,float)>[] drive=null,float2 origin=default,List<(Bezier4x3 Path,float Width)> walks=null){
   bool guarded=walks!=null&&walks.Count>0;
   if(guarded){
    var deck=fits;
    fits=shape=>{
     foreach(var walk in walks){
      var q=walk.Path;
      if(!OutsideKeep(shape,q.a.xz-origin,q.b.xz-origin,q.c.xz-origin,q.d.xz-origin,walk.Width*.5f+.35f))return false;
     }
     return deck(shape);
    };
   }
   if(arms.Count<3||arms.Count>6)return null;
   if(arms.Count==3&&arms.TrueForAll(a=>a.Half>=1&&a.Half<=24&&math.lengthsq(a.Axis)>=.99f)){
    var tee=KeepT(arms,fits,mouths,drive,origin,guarded,out bool measured);
    if(measured||tee!=null)return tee;
   }
   arms.Sort((a,b)=>math.atan2(a.Axis.y,a.Axis.x).CompareTo(math.atan2(b.Axis.y,b.Axis.x)));
   var points=new List<float2>();
   float depth=arms.Max(a=>a.Half);
   for(int i=0;i<arms.Count;i++){
    var a=arms[i];var b=arms[(i+1)%arms.Count];
    if(a.Half<1||a.Half>24||math.lengthsq(a.Axis)<.99f)return null;
    var left=new float2(-a.Axis.y,a.Axis.x)*a.Half;
    var right=new float2(b.Axis.y,-b.Axis.x)*b.Half;
    float det=Cross(a.Axis,b.Axis);float gap=math.atan2(det,math.dot(a.Axis,b.Axis));
    if(gap<0)gap+=2*math.PI;
    if(gap<.32f||gap>math.radians(212))return null;
    if(gap>=math.radians(155)){
     points.Add(left+a.Axis*depth);points.Add(right+b.Axis*depth);
    }else{
     float d=Cross(right-left,b.Axis)/det;
     var corner=left+d*a.Axis;
     if(math.length(corner)>24)return null;
     points.Add(corner);
    }
   }
   points.Sort((a,b)=>a.x==b.x?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
   var hull=new List<float2>();
   for(int half=0;half<2;half++){
    int start=hull.Count;
    foreach(var q in points){
     while(hull.Count>=start+2&&Cross(hull[hull.Count-1]-hull[hull.Count-2],q-hull[hull.Count-1])<=.01f)hull.RemoveAt(hull.Count-1);
     hull.Add(q);
    }
    hull.RemoveAt(hull.Count-1);points.Reverse();
   }
   if(!Valid(hull)||!Contains(hull,float2.zero))return null;
   for(int step=0;step<=(guarded?30:16);step++){
    var scaled=hull.ConvertAll(v=>v*(1-step*.025f));
    var candidate=KeepInset(scaled,.4f).ToList();
    if(!Valid(candidate)||math.abs(Area(candidate))<8||!Contains(candidate,float2.zero))break;
    if(Area(candidate)<0)candidate.Reverse();
    if(fits(candidate)&&KeepPaint(candidate).Count>0)return candidate;
   }
   return null;
  }
 internal static List<List<float2>> KeepPaint(List<float2> boundary){
  var outer=new List<float2>(boundary);
  var polygons=new List<List<float2>>();
  if(!Valid(outer))return new List<List<float2>>();
  if(Area(outer)<0)outer.Reverse();
  const float width=.20f;
  var inside=KeepInset(outer,width).ToList();
  if(inside.Count<3||!Valid(inside))return new List<List<float2>>();
  if(Area(inside)<0)inside.Reverse();
  var count=inside.Count;
  var center=inside.Aggregate(float2.zero,(s,p)=>s+p)/count;
  var radius=float.MaxValue;
  for(int i=0;i<count;i++){
    var v=math.normalize(inside[(i+1)%count]-inside[i]);
    foreach(var pt in inside)if(Cross(v,pt-inside[i])<-.002f)return new List<List<float2>>();
    radius=math.min(radius,Cross(v,center-inside[i]));
  }
  if(radius<1.2f)return new List<List<float2>>();
  float leg=math.min(1.06f,radius*.32f);

  for(int i=0;i<count;i++){
   var a=inside[i];var b=inside[(i+1)%count];var len=math.distance(a,b);
   var u=(b-a)/len;var v=new float2(-u.y,u.x);
   // Select the local 45-degree orientation closest to the main road diagonal.
   bool mirror=math.abs(math.dot(u-v,new float2(1,1)))>math.abs(math.dot(u+v,new float2(1,1)));
   float sign=mirror?-1:1;
   float low=.18f,high=len-.18f;
   for(int k=0;k<count;k++){
    if(k==i)continue;
    var tangent=math.normalize(inside[(k+1)%count]-inside[k]);
    float slope=Cross(tangent,u);
    // All four corners must stay in this edge's inward sector.
    foreach(float y in new[]{0f,leg}){
     float available=Cross(tangent,a+(v+u*sign)*y-inside[k])-y-.025f;
     if(slope>.0001f)low=math.max(low,-available/slope+.145f);
     else if(slope<-.0001f)high=math.min(high,-available/slope-.145f);
     else if(available<0)high=-1;
    }
   }
   if(high<low)continue;
   int n=1+(int)math.floor((high-low)/1.30f);
   float pitch=n>1?math.min(1.50f,(high-low)/(n-1)):1.4f;
   float origin=(low+high-pitch*(n-1))*.5f;
   float extent=leg+.3f;
   var box=new List<float2>{new float2(-extent,0),new float2((n-1)*pitch+extent,0),new float2((n-1)*pitch+extent,leg),new float2(-extent,leg)};
   foreach(var stripe in Bands(box,2,pitch*math.sqrt(.5f),mirror,0,width)){
    var intercept=stripe.Average(p=>p.x-sign*p.y);
    if(intercept<-.005f||intercept>(n-1)*pitch+.005f)continue;
    var poly=stripe.Select(p=>a+u*(p.x+origin)+v*p.y).ToList();
    if(poly.Count!=4||Triangles(poly).Count!=6)return new List<List<float2>>();
    polygons.Add(poly);
   }
  }
  if(polygons.Count==0||inside.Count!=outer.Count)return new List<List<float2>>();
  // Pair inset vertices by cyclic order. Each side becomes a solid quad.
  int offset=0;float best=float.MaxValue;
  for(int j=0;j<count;j++){
   float cost=0;
   for(int i=0;i<count;i++)cost+=math.distancesq(outer[i],inside[(i+j)%count]);
   if(cost<best){best=cost;offset=j;}
  }
  for(int i=0;i<count;i++){
   var quad=new List<float2>{outer[i],outer[(i+1)%count],inside[(i+1+offset)%count],inside[(i+offset)%count]};
   if(Area(quad)<=.001f)return new List<List<float2>>();
   polygons.Add(quad);
  }
  return polygons;
 }
}}
