using System;
using Unity.Mathematics;

namespace RoadStyleIntoKorea {
 // Immutable coordinates until the next cache lookup. Never cache prefab entities across reloads.
 internal sealed class SignPlan {
  internal struct Group {
   internal int Spec;
   internal SignBounds Face,Extra;
   internal double X,Y,Half,Bottom,Drop;
   internal void Set(int spec){
    Spec=spec;Face=SignBounds.Get(spec&255,spec);
    int aux=(spec>>8)&255;
    Extra=SignBounds.Get(aux,spec,true);
    Drop=aux==0?0:Face.Bottom+15+Extra.Top;
    Bottom=aux==0?Face.Bottom:Drop+Extra.Bottom;
    Half=Math.Max(Face.Half,Extra.Half);
   }
  }
  internal struct Part {
   internal string Name;
   internal float3 Offset;
  }
  // Post: 1 + 3*3 + up to 6 tubes. Lamp: 1 + 3*(3 + up to 4 tubes).
  internal readonly Part[] Parts=new Part[24];
  internal readonly Group[] Groups=new Group[3];
  internal int Count,Length;
  internal bool Lamp;
  internal double Clearance;
  static readonly int[] Tubes={19,13,9,6,3,1};
  static readonly string[] Names=Array.ConvertAll(Tubes,n=>"CSKRSignMountExtension"+(n*100));
  static readonly string[] Arms={"CSKRSignMountLampMulti1","CSKRSignMountLampMulti2","CSKRSignMountLampMulti3"};
  internal static void AddMounts(System.Collections.Generic.HashSet<string> names){
   names.UnionWith(Names);names.UnionWith(Arms);
   names.Add("CSKRSignMountHorizontalRail");
  }
  static readonly int[] Next=Minimum();
  static int[] Minimum(){
   var costs=new int[65];var next=new int[65];
   for(int i=1;i<costs.Length;i++){
    costs[i]=int.MaxValue;
    for(int j=0;j<Tubes.Length;j++){
     int rest=i-Tubes[j];
     if(rest>=0&&costs[rest]+1<costs[i]){costs[i]=costs[rest]+1;next[i]=j;}
    }
   }
   return next;
  }
  void Add(string name,double x,double y,double z){
   Parts[Length++]=new Part{Name=name,Offset=new float3((float)(x*.001),(float)(y*.001),(float)(z*.001))};
  }
  void Extend(double x,double y,double z,int units){
   while(units>0){
    int j=Next[units];Add(Names[j],x,y,z);y+=100*Tubes[j];units-=Tubes[j];
   }
  }
  internal double End=>2180+770*(Count-1);
  internal void Build(int first,int second,int third){
   Count=third!=0?3:second!=0?2:1;Length=0;Lamp=ModularSignSpec.Mount(first)==2;
   Clearance=double.MaxValue;
   Add(Lamp?Arms[Count-1]:"CSKRSignMountPost",0,0,0);
   for(int i=0;i<Count;i++){
    ref var g=ref Groups[i];
    g.Set(i==0?first:i==1?second:third);
    g.X=!Lamp?0:i==0?End-130:Groups[i-1].X-Groups[i-1].Half-20-g.Half;
    g.Y=Lamp?4900:i==0?Math.Max(1800,g.Bottom+300):Groups[i-1].Y+Groups[i-1].Face.Top+20+g.Bottom;
    Clearance=Math.Min(Clearance,g.Y-g.Bottom);
    double z=Lamp?79:64;
    Add(Lamp?"CSKRSignMountHorizontalRail":"CSKRSignMountRail",g.X,g.Y,z);
    Add(ModularSignSpec.Face(g.Spec),g.X,g.Y,z);
    if(g.Drop==0)continue;
    Add(ModularSignSpec.Supplement(g.Spec),g.X,g.Y-g.Drop,z);
    if(Lamp){
     double reach=g.Drop+(g.Extra.Dual?150:40);
     Extend(g.X,4900-reach,15,(int)Math.Floor((reach-40+1e-5)/100));
    }
   }
   if(!Lamp)Extend(0,1960,0,(int)Math.Ceiling((Groups[Count-1].Y-1820-1e-5)/100));
  }
  internal sealed class Cache {
   readonly SignPlan[] entries=new SignPlan[256];
   internal SignPlan Get(ManualDecalChoice c){
    int a=c.Symbol,b=c.SecondSign,d=c.ThirdSign;
    int hash=unchecked(a*397^b*31^d);
    int index=(hash^(hash>>16)^(hash>>8))&255;
    var plan=entries[index]??(entries[index]=new SignPlan());
    if(plan.Count==0||plan.Groups[0].Spec!=a||(plan.Count>1?plan.Groups[1].Spec:0)!=b||
       (plan.Count>2?plan.Groups[2].Spec:0)!=d)plan.Build(a,b,d);
    return plan;
   }
  }
 }
}
