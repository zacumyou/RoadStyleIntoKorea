using System.Collections.Generic;
using Colossal.Mathematics;
using Unity.Mathematics;
namespace RoadStyleIntoKorea {
 internal static class PavingUVPolicy {
  internal static void Subdivide(ref List<float3> points,ref List<int> faces,ref List<float2> uv){
   // Insert each terminal corner directly in first-occurrence order instead of
   // expanding three arrays and traversing them again to weld exact duplicates.
   var result=new List<float3>();var indices=new List<int>();var mapped=new List<float2>();
   var unique=new Dictionary<float3,int>();
   for(int i=0;i+2<faces.Count;i+=3)Split(points[faces[i]],points[faces[i+1]],points[faces[i+2]],uv[faces[i]],uv[faces[i+1]],uv[faces[i+2]],0,result,indices,mapped,unique);
   points=result;faces=indices;uv=mapped;
  }
  // Reuse only scratch. Each returned mesh keeps its own output arrays across frame yields.
  [System.ThreadStatic] static Dictionary<float3,int> nodeWeld;
  [System.ThreadStatic] static int[] nodeRemap;
  internal static void SubdivideNode(ref List<float3> points,ref List<int> faces,ref List<float2> uv){
   const int retainLimit=4096;
   if(points.Count>retainLimit){Subdivide(ref points,ref faces,ref uv);return;}
   int expected=System.Math.Min(points.Count,faces.Count);
   var result=new List<float3>(expected);var mapped=new List<float2>(expected);
   var indices=new List<int>(faces.Count);
   var unique=nodeWeld??new Dictionary<float3,int>(expected);
   var remap=nodeRemap;
   if(remap==null||remap.Length<points.Count)remap=new int[points.Count];
   else System.Array.Clear(remap,0,points.Count);
   nodeWeld=null;
   try{
    for(int i=0;i+2<faces.Count;i+=3){
     int ia=faces[i],ib=faces[i+1],ic=faces[i+2];
     var a=points[ia];var b=points[ib];var c=points[ic];
     float ab=math.distancesq(a,b),bc=math.distancesq(b,c),ca=math.distancesq(c,a);
     if(math.max(ab,math.max(bc,ca))>16){
      SplitLong(a,b,c,uv[ia],uv[ib],uv[ic],ab,bc,ca,0,result,indices,mapped,unique);
     }else{
      AddIndexed(ia,a,uv[ia],remap,result,indices,mapped,unique);
      AddIndexed(ib,b,uv[ib],remap,result,indices,mapped,unique);
      AddIndexed(ic,c,uv[ic],remap,result,indices,mapped,unique);
     }
    }
    points=result;faces=indices;uv=mapped;
   }finally{
    nodeRemap=remap;
    if(unique.Count<=retainLimit){unique.Clear();nodeWeld=unique;}
   }
  }
  static void AddIndexed(int source,float3 p,float2 tex,int[] remap,List<float3> points,List<int> faces,List<float2> uv,Dictionary<float3,int> unique){
   int known=remap[source];
   if(known!=0){faces.Add(known-1);return;}
   Add(p,tex,points,faces,uv,unique);
   if(math.all(math.isfinite(p)))remap[source]=faces[faces.Count-1]+1;
  }
  static void Split(float3 a,float3 b,float3 c,float2 ua,float2 ub,float2 uc,int depth,List<float3> points,List<int> faces,List<float2> uv,Dictionary<float3,int> unique){
   if(depth<8){
    float ab=math.distancesq(a,b),bc=math.distancesq(b,c),ca=math.distancesq(c,a);
    if(math.max(ab,math.max(bc,ca))>16){
     SplitLong(a,b,c,ua,ub,uc,ab,bc,ca,depth,points,faces,uv,unique);return;
    }
   }
   Add(a,ua,points,faces,uv,unique);Add(b,ub,points,faces,uv,unique);Add(c,uc,points,faces,uv,unique);
  }
  static void SplitLong(float3 a,float3 b,float3 c,float2 ua,float2 ub,float2 uc,float ab,float bc,float ca,int depth,List<float3> points,List<int> faces,List<float2> uv,Dictionary<float3,int> unique){
   // Rotate the corners once, preserving the original longest-edge tie break.
   if(bc>ab&&bc>=ca){var p=a;a=b;b=c;c=p;var t=ua;ua=ub;ub=uc;uc=t;}
   else if(ca>ab&&ca>bc){var p=c;c=b;b=a;a=p;var t=uc;uc=ub;ub=ua;ua=t;}
   var mid=(a+b)*.5f;var tex=(ua+ub)*.5f;
   Split(a,mid,c,ua,tex,uc,depth+1,points,faces,uv,unique);
   Split(mid,b,c,tex,ub,uc,depth+1,points,faces,uv,unique);
  }
  static void Add(float3 p,float2 mapped,List<float3> points,List<int> faces,List<float2> uv,Dictionary<float3,int> unique){
   if(!unique.TryGetValue(p,out int index)){index=points.Count;unique.Add(p,index);points.Add(p);uv.Add(mapped);}faces.Add(index);
  }
  internal static void MapCorner(List<float3> points,List<float2> uv,Bezier4x3 path,float width,float phase){
   var arc=new Geometry.Arc(path);
   for(int i=0;i<points.Count;i++){float t=arc.Nearest(points[i]);var delta=points[i]-Geometry.Position(path,t);var forward=Geometry.Tangent(path,t);
    uv[i]=new float2(width*.5f-math.dot(delta,Geometry.Left(forward)),phase+arc.Distance(t)+math.dot(delta,forward))/8;
   }
  }
  // Clipping an already bent triangle must preserve its height. Its UV, however,
  // must be measured again: interpolating source UV across that diagonal shears
  // the brick pattern at every clipped triangle on a curved road.
  internal static void Map(List<float3> points,List<float2> uv,Bezier4x3 first,Bezier4x3 second,float width) {
   var a=new Geometry.Arc(first);var b=new Geometry.Arc(second);
   for(int i=0;i<points.Count;i++) {
    var p=points[i];float ta=a.Nearest(p),tb=b.Nearest(p);
    var pa=Geometry.Position(first,ta);var pb=Geometry.Position(second,tb);
    bool start=math.distancesq(p.xz,pa.xz)<=math.distancesq(p.xz,pb.xz);
    var arc=start?a:b;float t=start?ta:tb;var origin=start?pa:pb;
    var forward=Geometry.Tangent(arc.Curve,t);var delta=p-origin;
    uv[i]=new float2(width*.5f-math.dot(delta,Geometry.Left(forward)),
     (start?0:a.Length)+arc.Distance(t)+math.dot(delta,forward))/8;
   }
  }
 }
}
